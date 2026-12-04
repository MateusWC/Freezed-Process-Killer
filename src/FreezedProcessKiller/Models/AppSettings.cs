namespace FreezedProcessKiller.Models;

public enum AppTheme
{
    System,
    Light,
    Dark
}

public sealed class AppSettings
{
    public string Target { get; set; } = string.Empty;
    public int HangTimeoutSeconds { get; set; } = 10;
    public bool WaitForProcessStart { get; set; }
    public bool RestartAfterKill { get; set; }
    public bool ShowNotifications { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public AppTheme Theme { get; set; } = AppTheme.System;
    public int HistoryLimit { get; set; } = 200;
}
