using System.ComponentModel;
using System.Diagnostics;
using FreezedProcessKiller.Models;

namespace FreezedProcessKiller.Services;

/// <summary>
/// Ends an unresponsive process and optionally starts it again.
/// </summary>
internal static class ProcessTerminator
{
    public static async Task<(MonitorState State, Process? Replacement)> TerminateAsync(
        Process process,
        MonitorOptions options,
        Action<MonitorSignal> signal,
        CancellationToken cancellationToken)
    {
        var name = ProcessAccess.SafeProcessName(process);
        var processId = ProcessAccess.SafeProcessId(process);
        var executablePath = ProcessAccess.SafeExecutablePath(process);

        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Win32Exception ex)
        {
            signal(new MonitorSignal(
                ActivityTone.Danger,
                "Could not stop process",
                $"{name} · {ex.Message}. Administrator rights may be required.",
                Notify: true));
            return (MonitorState.Error, null);
        }
        catch (InvalidOperationException)
        {
            signal(new MonitorSignal(
                ActivityTone.Neutral,
                "Process already exited",
                $"{name} · PID {processId} ended before it could be terminated."));
            return (MonitorState.Exited, null);
        }

        var exited = await WaitForExitAsync(process);
        if (!exited)
        {
            signal(new MonitorSignal(
                ActivityTone.Warning,
                "Process did not exit",
                $"{name} · PID {processId} was asked to stop but is still running.",
                Notify: true));
            return (MonitorState.Error, null);
        }

        signal(new MonitorSignal(
            ActivityTone.Danger,
            "Process terminated",
            $"{name} · PID {processId} stopped responding and was ended.",
            Notify: true));

        if (!options.RestartAfterKill)
            return (MonitorState.Killed, null);

        if (string.IsNullOrWhiteSpace(executablePath) || !File.Exists(executablePath))
        {
            signal(new MonitorSignal(
                ActivityTone.Warning,
                "Restart skipped",
                "The executable path could not be read. Try running as administrator.",
                Notify: true));
            return (MonitorState.Killed, null);
        }

        Process? replacement = null;
        try
        {
            replacement = Process.Start(new ProcessStartInfo(executablePath)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(executablePath) ?? string.Empty
            });

            if (replacement is null)
                throw new InvalidOperationException("The process could not be started.");

            cancellationToken.ThrowIfCancellationRequested();

            signal(new MonitorSignal(
                ActivityTone.Success,
                "Process restarted",
                $"{name} started again · PID {replacement.Id}.",
                Notify: true));

            return (MonitorState.Watching, replacement);
        }
        catch (OperationCanceledException)
        {
            TryKill(replacement);
            throw;
        }
        catch (Exception ex)
        {
            signal(new MonitorSignal(
                ActivityTone.Warning,
                "Restart failed",
                ex.Message,
                Notify: true));
            return (MonitorState.Killed, null);
        }
    }

    private static void TryKill(Process? process)
    {
        try
        {
            process?.Kill();
        }
        catch
        {
            // The process may have exited on its own already.
        }
    }

    private static async Task<bool> WaitForExitAsync(Process process)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return ProcessAccess.SafeHasExited(process);
        }
        catch (InvalidOperationException)
        {
            return true;
        }
    }
}
