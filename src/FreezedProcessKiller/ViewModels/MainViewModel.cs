using System.Collections.ObjectModel;
using System.Globalization;
using FreezedProcessKiller.Infrastructure;
using FreezedProcessKiller.Models;
using FreezedProcessKiller.Services;

namespace FreezedProcessKiller.ViewModels;

public enum StatusTone
{
    Neutral,
    Info,
    Active,
    Warning,
    Danger
}

public sealed record ToastMessage(string Title, string? Message, ActivityTone Tone);

public sealed partial class MainViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _settingsStore;
    private readonly HistoryStore _historyStore;
    private readonly ProcessMonitor _monitor;
    private readonly ThemeService _theme;

    private string _targetProcess;
    private string _timeoutText;
    private bool _waitForProcessStart;
    private bool _restartAfterKill;
    private bool _showNotifications;
    private bool _closeToTray;
    private bool _isMonitoring;
    private string _statusText = "Idle";
    private StatusTone _statusTone = StatusTone.Neutral;
    private string _processTitle = "No process selected";
    private string _processSubtitle = "Pick a running app or enter a process name to begin.";
    private string _uptimeText = "—";
    private string _cpuText = "—";
    private string _memoryText = "—";
    private string _threadsText = "—";
    private string _handlesText = "—";
    private string _lastCheckText = "No checks yet";
    private string _checksText = "Awaiting monitoring";
    private string _windowHint = string.Empty;
    private bool _hasWindowWarning;
    private string? _validationError;
    private bool _isDarkTheme;
    private double _hangProgress;
    private bool _showHangProgress;
    private bool _isShuttingDown;

    public MainViewModel(
        AppSettings settings,
        SettingsStore settingsStore,
        HistoryStore historyStore,
        ProcessMonitor monitor,
        ThemeService theme)
    {
        _settings = settings;
        _settingsStore = settingsStore;
        _historyStore = historyStore;
        _monitor = monitor;
        _theme = theme;

        _targetProcess = settings.Target;
        _timeoutText = settings.HangTimeoutSeconds.ToString(CultureInfo.InvariantCulture);
        _waitForProcessStart = settings.WaitForProcessStart;
        _restartAfterKill = settings.RestartAfterKill;
        _showNotifications = settings.ShowNotifications;
        _closeToTray = settings.CloseToTray;
        _isDarkTheme = theme.IsDark;

        foreach (var entry in historyStore.Load())
            Activity.Add(entry);

        StartCommand = new RelayCommand(StartMonitoring, () => !IsMonitoring);
        StopCommand = new AsyncRelayCommand(StopMonitoringAsync, () => IsMonitoring);
        BrowseCommand = new RelayCommand(BrowseForProcess, () => !IsMonitoring);
        BrowseExecutableCommand = new RelayCommand(BrowseForExecutable, () => !IsMonitoring);
        ClearActivityCommand = new RelayCommand(ClearActivity, () => Activity.Count > 0);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);

        _monitor.SnapshotUpdated += OnSnapshotUpdated;
        _monitor.Signal += OnSignal;
        _monitor.StateChanged += OnStateChanged;
    }

    public ObservableCollection<ActivityEntry> Activity { get; } = new();

    public RelayCommand StartCommand { get; }
    public AsyncRelayCommand StopCommand { get; }
    public RelayCommand BrowseCommand { get; }
    public RelayCommand BrowseExecutableCommand { get; }
    public RelayCommand ClearActivityCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }

    public event EventHandler? BrowseRequested;
    public event EventHandler? ExecutableBrowseRequested;
    public event EventHandler<ToastMessage>? ToastRequested;

    public string TargetProcess
    {
        get => _targetProcess;
        set
        {
            if (SetProperty(ref _targetProcess, value))
                ClearValidation();
        }
    }

    public string TimeoutText
    {
        get => _timeoutText;
        set
        {
            if (SetProperty(ref _timeoutText, value))
                ClearValidation();
        }
    }

    public bool WaitForProcessStart
    {
        get => _waitForProcessStart;
        set
        {
            if (SetProperty(ref _waitForProcessStart, value))
            {
                ClearValidation();
                PersistSettings();
            }
        }
    }

    public bool RestartAfterKill
    {
        get => _restartAfterKill;
        set
        {
            if (SetProperty(ref _restartAfterKill, value))
                PersistSettings();
        }
    }

    public bool ShowNotifications
    {
        get => _showNotifications;
        set
        {
            if (SetProperty(ref _showNotifications, value))
                PersistSettings();
        }
    }

    public bool CloseToTray
    {
        get => _closeToTray;
        set
        {
            if (SetProperty(ref _closeToTray, value))
                PersistSettings();
        }
    }

    public bool IsMonitoring
    {
        get => _isMonitoring;
        private set
        {
            if (!SetProperty(ref _isMonitoring, value))
                return;

            OnPropertyChanged(nameof(CanEditInputs));
            StartCommand.RaiseCanExecuteChanged();
            StopCommand.RaiseCanExecuteChanged();
            BrowseCommand.RaiseCanExecuteChanged();
            BrowseExecutableCommand.RaiseCanExecuteChanged();
        }
    }

    public bool CanEditInputs => !IsMonitoring;
}
