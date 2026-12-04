using System.Globalization;
using FreezedProcessKiller.Models;
using FreezedProcessKiller.Services;

namespace FreezedProcessKiller.ViewModels;

public sealed partial class MainViewModel
{
    private void StartMonitoring()
    {
        if (!TryValidateInputs(out var timeoutSeconds))
            return;

        ResetForNewSession();

        try
        {
            _monitor.Start(new MonitorOptions(
                TargetProcess.Trim(),
                timeoutSeconds,
                WaitForProcessStart,
                RestartAfterKill));

            PersistSettings();
        }
        catch (ProcessNotFoundException ex)
        {
            SetValidationError(ex.Message);
            ResetIdleDisplay();
        }
        catch (Exception ex)
        {
            SetValidationError($"Could not start monitoring: {ex.Message}");
            ResetIdleDisplay();
        }
    }

    private async Task StopMonitoringAsync()
    {
        try
        {
            await _monitor.StopAsync();
        }
        catch (Exception ex)
        {
            AddActivity(new ActivityEntry
            {
                Timestamp = DateTime.Now,
                Tone = ActivityTone.Danger,
                Title = "Could not stop monitoring",
                Detail = ex.Message
            });
        }
    }

    private void BrowseForProcess()
    {
        if (!IsMonitoring)
            BrowseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void BrowseForExecutable()
    {
        if (!IsMonitoring)
            ExecutableBrowseRequested?.Invoke(this, EventArgs.Empty);
    }

    public void ApplyPickedProcess(ProcessEntry entry)
    {
        TargetProcess = entry.Name;
        ClearValidation();
    }

    public void ApplyPickedExecutable(string executablePath)
    {
        var name = Path.GetFileNameWithoutExtension(executablePath);
        if (string.IsNullOrWhiteSpace(name))
            return;

        TargetProcess = name;
        ClearValidation();
    }

    private bool TryValidateInputs(out int timeoutSeconds)
    {
        timeoutSeconds = 0;

        if (string.IsNullOrWhiteSpace(TargetProcess))
        {
            SetValidationError("Enter a process name or PID.");
            return false;
        }

        if (!int.TryParse(TimeoutText, NumberStyles.Integer, CultureInfo.InvariantCulture, out timeoutSeconds)
            || timeoutSeconds is < 1 or > 300)
        {
            SetValidationError("The unresponsive timeout must be between 1 and 300 seconds.");
            return false;
        }

        if (WaitForProcessStart && int.TryParse(TargetProcess.Trim(), out _))
        {
            SetValidationError("Waiting for a process requires a process name, not a PID.");
            return false;
        }

        ClearValidation();
        return true;
    }

    private void ResetForNewSession()
    {
        ProcessTitle = "Connecting…";
        ProcessSubtitle = "Reading process information.";
        UptimeText = "—";
        CpuText = "—";
        MemoryText = "—";
        ThreadsText = "—";
        HandlesText = "—";
        LastCheckText = "Waiting for the first check";
        ChecksText = "Starting monitor";
        WindowHint = string.Empty;
        HasWindowWarning = false;
        ResetHangProgress();
    }

    private void ResetIdleDisplay()
    {
        ProcessTitle = "No process selected";
        ProcessSubtitle = "Pick a running app or enter a process name to begin.";
        UptimeText = "—";
        CpuText = "—";
        MemoryText = "—";
        ThreadsText = "—";
        HandlesText = "—";
        LastCheckText = "No checks yet";
        ChecksText = "Awaiting monitoring";
        WindowHint = string.Empty;
        HasWindowWarning = false;
        StatusText = "Idle";
        StatusTone = StatusTone.Neutral;
        ResetHangProgress();
    }

    private void ShowWaitingDisplay()
    {
        var name = DisplayProcessName(TargetProcess);
        ProcessTitle = name;
        ProcessSubtitle = "Not running yet. Launch it and monitoring starts automatically.";
        UptimeText = "—";
        CpuText = "—";
        MemoryText = "—";
        ThreadsText = "—";
        HandlesText = "—";
        LastCheckText = "No checks yet";
        ChecksText = "Waiting for process to start";
        WindowHint = string.Empty;
        HasWindowWarning = false;
        ResetHangProgress();
    }

    private void OnSnapshotUpdated(object? sender, ProcessSnapshot snapshot)
    {
        Dispatch(() =>
        {
            ProcessTitle = DisplayProcessName(snapshot.ProcessName);
            ProcessSubtitle = string.IsNullOrWhiteSpace(snapshot.WindowTitle)
                ? $"PID {snapshot.ProcessId}"
                : $"PID {snapshot.ProcessId} · {snapshot.WindowTitle}";
            UptimeText = Formatting.Duration(DateTime.Now - snapshot.StartedAt);
            CpuText = $"{snapshot.CpuPercent.ToString("0.0", CultureInfo.InvariantCulture)}%";
            MemoryText = Formatting.Bytes(snapshot.WorkingSetBytes);
            ThreadsText = Formatting.Count(snapshot.ThreadCount);
            HandlesText = Formatting.Count(snapshot.HandleCount);
            LastCheckText = $"Last check {snapshot.CheckedAt:HH:mm:ss}";
            ChecksText = snapshot.UnresponsiveSeconds > 0
                ? $"Unresponsive for {snapshot.UnresponsiveSeconds}s · closes at {snapshot.TimeoutSeconds}s"
                : $"Closes after {snapshot.TimeoutSeconds}s without responding";
            HasWindowWarning = !snapshot.HasVisibleWindows;
            WindowHint = snapshot.HasVisibleWindows
                ? string.Empty
                : "This process has no visible window, so responsive checks are skipped.";

            ShowHangProgress = snapshot.State == MonitorState.Unresponsive;
            HangProgress = snapshot.TimeoutSeconds <= 0
                ? 0
                : Math.Clamp(snapshot.UnresponsiveSeconds * 100d / snapshot.TimeoutSeconds, 0, 100);
        });
    }

    private void OnSignal(object? sender, MonitorSignal signal)
    {
        Dispatch(() =>
        {
            AddActivity(new ActivityEntry
            {
                Timestamp = DateTime.Now,
                Tone = signal.Tone,
                Title = signal.Title,
                Detail = signal.Detail
            });

            if (signal.Notify && ShowNotifications && !_isShuttingDown)
                ToastRequested?.Invoke(this, new ToastMessage(signal.Title, signal.Detail, signal.Tone));
        });
    }

    private void OnStateChanged(object? sender, MonitorState state)
    {
        Dispatch(() => ApplyState(state));
    }

    private void ApplyState(MonitorState state)
    {
        (StatusText, StatusTone) = state switch
        {
            MonitorState.Waiting => ("Waiting", StatusTone.Info),
            MonitorState.Watching => ("Monitoring", StatusTone.Active),
            MonitorState.Unresponsive => ("Not responding", StatusTone.Warning),
            MonitorState.Stopped => ("Stopped", StatusTone.Neutral),
            MonitorState.Killed => ("Process terminated", StatusTone.Danger),
            MonitorState.Exited => ("Process exited", StatusTone.Neutral),
            MonitorState.Error => ("Needs attention", StatusTone.Danger),
            _ => ("Idle", StatusTone.Neutral)
        };

        IsMonitoring = state is MonitorState.Waiting or MonitorState.Watching or MonitorState.Unresponsive;

        if (state is MonitorState.Watching)
            ResetHangProgress();

        if (state is MonitorState.Waiting)
        {
            ShowWaitingDisplay();
            return;
        }

        if (!IsMonitoring)
        {
            ResetHangProgress();

            if (state is MonitorState.Stopped)
                ChecksText = "Monitoring stopped";
            else if (state is MonitorState.Killed)
                ChecksText = "Unresponsive process terminated";
            else if (state is MonitorState.Exited)
                ChecksText = "Process is no longer running";
        }
    }

    private void ResetHangProgress()
    {
        HangProgress = 0;
        ShowHangProgress = false;
    }

    private void SetValidationError(string message)
    {
        ValidationError = message;
    }

    private void ClearValidation()
    {
        if (!string.IsNullOrWhiteSpace(ValidationError))
            ValidationError = null;
    }
}
