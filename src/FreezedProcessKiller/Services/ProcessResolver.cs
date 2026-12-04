using System.Diagnostics;
using FreezedProcessKiller.Models;

namespace FreezedProcessKiller.Services;

public sealed class ProcessNotFoundException : Exception
{
    public ProcessNotFoundException(string message) : base(message)
    {
    }
}

internal static class ProcessResolver
{
    public static Process Resolve(string target, out string? note)
    {
        note = null;
        var value = NormalizeTarget(target);

        if (string.IsNullOrWhiteSpace(value))
            throw new ProcessNotFoundException("Enter a process name or PID.");

        if (int.TryParse(value, out var processId))
            return ResolveById(processId);

        var process = FindByName(value, out var instanceCount);
        if (process is null)
            throw new ProcessNotFoundException($"No running process matches \"{value}\".");

        if (instanceCount > 1)
            note = $"{instanceCount} instances are running; attached to PID {process.Id}.";

        return process;
    }

    /// <summary>
    /// Finds a running process by name without throwing. Returns null when the
    /// process is not running, which is the normal state while waiting for it.
    /// </summary>
    public static Process? FindByName(string target, out int instanceCount)
    {
        instanceCount = 0;
        var name = NormalizeName(target);
        if (string.IsNullOrWhiteSpace(name))
            return null;

        var matches = Process.GetProcessesByName(name);
        instanceCount = matches.Length;
        if (matches.Length == 0)
            return null;

        Process? chosen = null;
        try
        {
            chosen = matches.FirstOrDefault(HasVisibleWindow)
                     ?? matches.OrderBy(SafeStartTime).First();

            return chosen;
        }
        finally
        {
            foreach (var process in matches)
            {
                if (!ReferenceEquals(process, chosen))
                    process.Dispose();
            }
        }
    }

    public static string NormalizeName(string target)
    {
        var value = NormalizeTarget(target);
        if (int.TryParse(value, out _))
            return string.Empty;

        return value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? value[..^4]
            : value;
    }

    private static string NormalizeTarget(string target)
        => (target ?? string.Empty).Trim().Trim('"');

    private static Process ResolveById(int processId)
    {
        try
        {
            var process = Process.GetProcessById(processId);
            if (process.HasExited)
            {
                process.Dispose();
                throw new ProcessNotFoundException($"PID {processId} is not running.");
            }

            return process;
        }
        catch (ArgumentException)
        {
            throw new ProcessNotFoundException($"No running process has PID {processId}.");
        }
    }

    private static bool HasVisibleWindow(Process process)
    {
        try
        {
            return process.MainWindowHandle != 0;
        }
        catch
        {
            return false;
        }
    }

    private static DateTime SafeStartTime(Process process)
    {
        try
        {
            return process.StartTime;
        }
        catch
        {
            return DateTime.MaxValue;
        }
    }
}
