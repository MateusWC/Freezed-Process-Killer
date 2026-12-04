using System.Diagnostics;
using FreezedProcessKiller.Models;

namespace FreezedProcessKiller.Services;

/// <summary>
/// Builds monitoring snapshots and keeps the CPU sampling baseline between polls.
/// </summary>
internal sealed class ProcessMetrics
{
    private TimeSpan _lastCpuTime;
    private DateTime _lastCpuStamp;

    public void Reset(Process? process)
    {
        _lastCpuTime = process is null ? TimeSpan.Zero : ProcessAccess.TryGetCpuTime(process);
        _lastCpuStamp = DateTime.UtcNow;
    }

    public ProcessSnapshot Capture(
        Process process,
        ResponsivenessResult probe,
        int unresponsiveSeconds,
        MonitorOptions options,
        DateTime startedAt,
        MonitorState state)
    {
        return new ProcessSnapshot(
            ProcessAccess.SafeProcessName(process),
            ProcessAccess.SafeProcessId(process),
            probe.HasVisibleWindows,
            !probe.IsHung,
            unresponsiveSeconds,
            options.TimeoutSeconds,
            NextCpuPercent(process),
            ProcessAccess.SafeWorkingSet(process),
            ProcessAccess.SafeThreadCount(process),
            ProcessAccess.SafeHandleCount(process),
            string.IsNullOrWhiteSpace(probe.WindowTitle)
                ? ProcessAccess.SafeMainWindowTitle(process)
                : probe.WindowTitle,
            startedAt,
            DateTime.Now,
            state);
    }

    private double NextCpuPercent(Process process)
    {
        try
        {
            var cpuTime = process.TotalProcessorTime;
            var now = DateTime.UtcNow;
            var cpuDelta = (cpuTime - _lastCpuTime).TotalMilliseconds;
            var timeDelta = (now - _lastCpuStamp).TotalMilliseconds;

            _lastCpuTime = cpuTime;
            _lastCpuStamp = now;

            if (timeDelta <= 0)
                return 0;

            return Math.Clamp(cpuDelta / (timeDelta * Environment.ProcessorCount) * 100, 0, 100);
        }
        catch
        {
            return 0;
        }
    }
}
