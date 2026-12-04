using System.Diagnostics;
using System.Globalization;
using System.Windows;
using FreezedProcessKiller.Models;

namespace FreezedProcessKiller.ViewModels;

public sealed partial class MainViewModel
{
    private void AddActivity(ActivityEntry entry)
    {
        Activity.Insert(0, entry);

        while (Activity.Count > _settings.HistoryLimit)
            Activity.RemoveAt(Activity.Count - 1);

        _historyStore.Save(Activity);
        OnPropertyChanged(nameof(HasActivity));
        OnPropertyChanged(nameof(ActivityCountText));
        ClearActivityCommand.RaiseCanExecuteChanged();
    }

    private void ClearActivity()
    {
        Activity.Clear();
        _historyStore.Save(Activity);
        OnPropertyChanged(nameof(HasActivity));
        OnPropertyChanged(nameof(ActivityCountText));
        ClearActivityCommand.RaiseCanExecuteChanged();
    }

    private void ToggleTheme()
    {
        _theme.Toggle();
        IsDarkTheme = _theme.IsDark;
        OnPropertyChanged(nameof(ThemeTooltip));
        _settings.Theme = _theme.Preference;
        PersistSettings();
    }

    private void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(DataFolderPath);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{DataFolderPath}\"")
            {
                UseShellExecute = true
            });
        }
        catch
        {
            // Opening a folder is a convenience; ignore shell failures.
        }
    }

    public void PersistSettings()
    {
        var target = TargetProcess.Trim();

        // Never persist a raw PID: after a reboot it could point at an unrelated
        // process. Store the resolved name instead when possible.
        if (int.TryParse(target, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
        {
            target = _monitor.IsActive && !string.IsNullOrWhiteSpace(_monitor.ProcessName)
                ? _monitor.ProcessName
                : string.Empty;
        }

        _settings.Target = target;

        if (int.TryParse(TimeoutText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var timeout))
            _settings.HangTimeoutSeconds = Math.Clamp(timeout, 1, 300);

        _settings.WaitForProcessStart = WaitForProcessStart;
        _settings.RestartAfterKill = RestartAfterKill;
        _settings.ShowNotifications = ShowNotifications;
        _settings.CloseToTray = CloseToTray;
        _settings.Theme = _theme.Preference;
        _settingsStore.Save(_settings);
    }

    public async Task ShutdownAsync()
    {
        _isShuttingDown = true;
        PersistSettings();
        try
        {
            await _monitor.StopAsync();
        }
        catch
        {
        }

        _monitor.Dispose();
        _historyStore.Save(Activity);
    }

    private static string DisplayProcessName(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
            return "Unknown process";

        return processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName
            : $"{processName}.exe";
    }

    private static void Dispatch(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.HasShutdownStarted)
            return;

        if (dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }
}
