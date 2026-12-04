using System.Diagnostics;
using FreezedProcessKiller.Models;

namespace FreezedProcessKiller.Services;

/// <summary>
/// Watches one process at a time. While waiting it can attach to a process when
/// it starts, and it measures how long a visible window stays unresponsive.
/// </summary>
public sealed partial class ProcessMonitor : IDisposable
{
    private const int PollIntervalMs = 1000;
    private const int WaitPollIntervalMs = 750;

    private readonly object _sync = new();
    private readonly ProcessMetrics _metrics = new();
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private bool _disposed;
    private volatile string _processName = string.Empty;

    public MonitorState State { get; private set; } = MonitorState.Idle;

    public bool IsActive => State is MonitorState.Waiting or MonitorState.Watching or MonitorState.Unresponsive;

    /// <summary>Resolved process name, or the normalized target while waiting.</summary>
    public string ProcessName => _processName;

    public event EventHandler<ProcessSnapshot>? SnapshotUpdated;
    public event EventHandler<MonitorSignal>? Signal;
    public event EventHandler<MonitorState>? StateChanged;

    public void Start(MonitorOptions options)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_sync)
        {
            if (IsActive)
                throw new InvalidOperationException("Monitoring is already running.");

            if (options.WaitForProcessStart && int.TryParse(options.Target.Trim(), out _))
                throw new InvalidOperationException("Waiting for a process to start requires a process name, not a PID.");

            Process? process;
            string? note = null;

            if (options.WaitForProcessStart)
            {
                process = ProcessResolver.FindByName(options.Target, out var instanceCount);
                _processName = process?.ProcessName ?? ProcessResolver.NormalizeName(options.Target);

                if (process is not null && instanceCount > 1)
                    note = $"{instanceCount} instances are running; attached to PID {process.Id}.";
            }
            else
            {
                process = ProcessResolver.Resolve(options.Target, out note);
                _processName = ProcessAccess.SafeProcessName(process);
            }

            _cts = new CancellationTokenSource();
            _metrics.Reset(process);

            if (process is null)
            {
                SetState(MonitorState.Waiting);
                Signal?.Invoke(this, new MonitorSignal(
                    ActivityTone.Neutral,
                    "Waiting for process",
                    $"{ProcessAccess.DisplayName(options.Target)} is not running. It will be attached automatically when it starts."));
            }
            else
            {
                SetState(MonitorState.Watching);
                Signal?.Invoke(this, new MonitorSignal(
                    ActivityTone.Neutral,
                    "Monitoring started",
                    $"{ProcessAccess.SafeProcessName(process)} · PID {process.Id}" + (note is null ? string.Empty : $"\n{note}")));
            }

            _loop = Task.Run(() => RunAsync(process, options, _cts.Token));
        }
    }

    public async Task StopAsync()
    {
        Task? loop;
        CancellationTokenSource? cts;

        lock (_sync)
        {
            cts = _cts;
            loop = _loop;
            _cts = null;
        }

        cts?.Cancel();

        if (loop is not null)
        {
            try
            {
                await loop.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        cts?.Dispose();

        if (State is MonitorState.Waiting or MonitorState.Watching or MonitorState.Unresponsive)
        {
            SetState(MonitorState.Stopped);
            Signal?.Invoke(this, new MonitorSignal(ActivityTone.Neutral, "Monitoring stopped"));
        }
    }

    private void SetState(MonitorState state)
    {
        if (State == state)
            return;

        State = state;
        StateChanged?.Invoke(this, state);
    }

    private static void DisposeProcess(ref Process? process)
    {
        try
        {
            process?.Dispose();
        }
        catch
        {
        }

        process = null;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }
}
