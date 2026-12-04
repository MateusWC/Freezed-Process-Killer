using System.Reflection;

namespace FreezedProcessKiller.ViewModels;

public sealed partial class MainViewModel
{
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public StatusTone StatusTone
    {
        get => _statusTone;
        private set => SetProperty(ref _statusTone, value);
    }

    public string ProcessTitle
    {
        get => _processTitle;
        private set => SetProperty(ref _processTitle, value);
    }

    public string ProcessSubtitle
    {
        get => _processSubtitle;
        private set => SetProperty(ref _processSubtitle, value);
    }

    public string UptimeText
    {
        get => _uptimeText;
        private set => SetProperty(ref _uptimeText, value);
    }

    public string CpuText
    {
        get => _cpuText;
        private set => SetProperty(ref _cpuText, value);
    }

    public string MemoryText
    {
        get => _memoryText;
        private set => SetProperty(ref _memoryText, value);
    }

    public string ThreadsText
    {
        get => _threadsText;
        private set => SetProperty(ref _threadsText, value);
    }

    public string HandlesText
    {
        get => _handlesText;
        private set => SetProperty(ref _handlesText, value);
    }

    public string LastCheckText
    {
        get => _lastCheckText;
        private set => SetProperty(ref _lastCheckText, value);
    }

    public string ChecksText
    {
        get => _checksText;
        private set => SetProperty(ref _checksText, value);
    }

    public double HangProgress
    {
        get => _hangProgress;
        private set => SetProperty(ref _hangProgress, value);
    }

    public bool ShowHangProgress
    {
        get => _showHangProgress;
        private set => SetProperty(ref _showHangProgress, value);
    }

    public string WindowHint
    {
        get => _windowHint;
        private set => SetProperty(ref _windowHint, value);
    }

    public bool HasWindowWarning
    {
        get => _hasWindowWarning;
        private set => SetProperty(ref _hasWindowWarning, value);
    }

    public string? ValidationError
    {
        get => _validationError;
        private set
        {
            if (SetProperty(ref _validationError, value))
                OnPropertyChanged(nameof(HasValidationError));
        }
    }

    public bool HasValidationError => !string.IsNullOrWhiteSpace(ValidationError);

    public bool HasActivity => Activity.Count > 0;

    public string ActivityCountText => Activity.Count switch
    {
        0 => "No events",
        1 => "1 event",
        _ => $"{Activity.Count} events"
    };

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        private set => SetProperty(ref _isDarkTheme, value);
    }

    public string ThemeTooltip => IsDarkTheme ? "Switch to light theme" : "Switch to dark theme";

    public string VersionText
    {
        get
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            return version is null ? "v2.0.0" : $"v{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    public string DataFolderPath => Path.GetDirectoryName(_settingsStore.FilePath) ?? string.Empty;
}
