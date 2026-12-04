using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using FreezedProcessKiller.Models;

namespace FreezedProcessKiller.Services;

public sealed partial class ProcessMonitor
{
    private async Task RunAsync(Process? process, MonitorOptions options, CancellationToken cancellationToken)
    {
        DateTime? unresponsiveSince = null;
        var startedAt = DateTime.Now;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (process is null)
                {
                    var found = ProcessResolver.FindByName(options.Target, out var instanceCount);
                    if (found is null || ProcessAccess.SafeHasExited(found))
                    {
                        found?.Dispose();
                        await Task.Delay(WaitPollIntervalMs, cancellationToken).ConfigureAwait(false);
                        continue;
                    }

                    process = found;
                    _processName = ProcessAccess.SafeProcessName(found);
                    unresponsiveSince = null;
                    _metrics.Reset(found);
                    startedAt = DateTime.Now;
                    SetState(MonitorState.Watching);

                    var note = instanceCount > 1
                        ? $"\n{instanceCount} instances found; attached to PID {found.Id}."
                        : string.Empty;
                    Signal?.Invoke(this, new MonitorSignal(
                        ActivityTone.Success,
                        "Process detected",
                        $"{ProcessAccess.SafeProcessName(found)} · PID {found.Id} is running. Monitoring started.{note}"));
                }

                var processGone = false;
                var shouldStop = false;

                try
                {
                    if (process.HasExited)
                    {
                        processGone = true;
                    }
                    else
                    {
                        process.Refresh();
                        var probeStarted = DateTime.UtcNow;
                        var probe = ResponsivenessProbe.Evaluate(process.Id);

                        if (!probe.HasVisibleWindows)
                        {
                            if (unresponsiveSince is not null)
                            {
                                Signal?.Invoke(this, new MonitorSignal(
                                    ActivityTone.Success,
                                    "Process stopped reporting a window",
                                    "No visible windows remain, so responsiveness cannot be evaluated."));
                            }

                            unresponsiveSince = null;
                            SetState(MonitorState.Watching);
                        }
                        else if (probe.IsHung)
                        {
                            if (unresponsiveSince is null)
                            {
                                unresponsiveSince = probeStarted;
                                SetState(MonitorState.Unresponsive);
                                Signal?.Invoke(this, new MonitorSignal(
                                    ActivityTone.Warning,
                                    "Process is not responding",
                                    $"{ProcessAccess.SafeProcessName(process)} · closing if it stays unresponsive for {options.TimeoutSeconds}s."));
                            }
                        }
                        else
                        {
                            if (unresponsiveSince is not null)
                            {
                                var recoveredSeconds = SecondsSince(unresponsiveSince.Value);
                                Signal?.Invoke(this, new MonitorSignal(
                                    ActivityTone.Success,
                                    "Process responded again",
                                    $"Recovered after {recoveredSeconds}s without responding."));
                            }

                            unresponsiveSince = null;
                            SetState(MonitorState.Watching);
                        }

                        var unresponsiveSeconds = unresponsiveSince is null
                            ? 0
                            : SecondsSince(unresponsiveSince.Value);

                        SnapshotUpdated?.Invoke(this, _metrics.Capture(
                            process,
                            probe,
                            unresponsiveSeconds,
                            options,
                            startedAt,
                            State));

                        if (unresponsiveSince is not null
                            && (DateTime.UtcNow - unresponsiveSince.Value).TotalSeconds >= options.TimeoutSeconds)
                        {
                            var outcome = await ProcessTerminator
                                .TerminateAsync(process, options, signal => Signal?.Invoke(this, signal), cancellationToken)
                                .ConfigureAwait(false);
                            unresponsiveSince = null;

                            if (outcome.Replacement is not null)
                            {
                                DisposeProcess(ref process);
                                process = outcome.Replacement;
                                _processName = ProcessAccess.SafeProcessName(process);
                                _metrics.Reset(process);
                                startedAt = DateTime.Now;
                                SetState(MonitorState.Watching);
                            }
                            else if (options.WaitForProcessStart
                                     && (outcome.State == MonitorState.Killed || outcome.State == MonitorState.Exited))
                            {
                                DisposeProcess(ref process);
                                _processName = ProcessResolver.NormalizeName(options.Target);
                                SetState(MonitorState.Waiting);
                                Signal?.Invoke(this, new MonitorSignal(
                                    ActivityTone.Neutral,
                                    "Waiting for process",
                                    $"{ProcessAccess.DisplayName(options.Target)} will be reattached when it starts again."));
                                await Task.Delay(500, cancellationToken).ConfigureAwait(false);
                                continue;
                            }
                            else
                            {
                                SetState(outcome.State);
                                shouldStop = true;
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException or SecurityException)
                {
                    if (process is not null && ProcessAccess.SafeHasExited(process))
                    {
                        processGone = true;
                    }
                    else
                    {
                        Signal?.Invoke(this, new MonitorSignal(
                            ActivityTone.Danger,
                            "Monitoring error",
                            ex.Message,
                            Notify: true));
                        SetState(MonitorState.Error);
                        shouldStop = true;
                    }
                }

                if (processGone && process is not null)
                {
                    var name = ProcessAccess.SafeProcessName(process);
                    var processId = ProcessAccess.SafeProcessId(process);

                    Signal?.Invoke(this, new MonitorSignal(
                        ActivityTone.Neutral,
                        "Process exited",
                        $"{name} · PID {processId} is no longer running."));

                    DisposeProcess(ref process);
                    unresponsiveSince = null;

                    if (options.WaitForProcessStart)
                    {
                        _processName = ProcessResolver.NormalizeName(options.Target);
                        SetState(MonitorState.Waiting);
                        Signal?.Invoke(this, new MonitorSignal(
                            ActivityTone.Neutral,
                            "Waiting for process",
                            $"{ProcessAccess.DisplayName(options.Target)} will be reattached when it starts again."));
                        continue;
                    }

                    SetState(MonitorState.Exited);
                    break;
                }

                if (shouldStop)
                    break;

                await Task.Delay(PollIntervalMs, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when the user stops monitoring.
        }
        catch (Exception ex)
        {
            Signal?.Invoke(this, new MonitorSignal(
                ActivityTone.Danger,
                "Monitoring stopped unexpectedly",
                ex.Message,
                Notify: true));
            SetState(MonitorState.Error);
        }
        finally
        {
            DisposeProcess(ref process);
        }
    }

    private static int SecondsSince(DateTime timestamp)
        => Math.Max(1, (int)Math.Ceiling((DateTime.UtcNow - timestamp).TotalSeconds));
}
