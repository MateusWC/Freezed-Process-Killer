namespace FreezedProcessKiller.Models;

public enum MonitorState
{
    Idle,
    Waiting,
    Watching,
    Unresponsive,
    Stopped,
    Killed,
    Exited,
    Error
}

public sealed record MonitorOptions(
    string Target,
    int TimeoutSeconds,
    bool WaitForProcessStart,
    bool RestartAfterKill);

public sealed record ProcessSnapshot(
    string ProcessName,
    int ProcessId,
    bool HasVisibleWindows,
    bool IsResponsive,
    int UnresponsiveSeconds,
    int TimeoutSeconds,
    double CpuPercent,
    long WorkingSetBytes,
    int ThreadCount,
    int HandleCount,
    string? WindowTitle,
    DateTime StartedAt,
    DateTime CheckedAt,
    MonitorState State);

public enum ActivityTone
{
    Neutral,
    Success,
    Warning,
    Danger
}

public sealed record MonitorSignal(ActivityTone Tone, string Title, string? Detail = null, bool Notify = false);

public sealed class ActivityEntry
{
    public DateTime Timestamp { get; set; }
    public ActivityTone Tone { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Detail { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public string TimeText => Timestamp.ToString("HH:mm:ss");
}
