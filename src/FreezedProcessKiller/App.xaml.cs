using System.IO;
using System.Threading;
using System.Windows;
using FreezedProcessKiller.Services;
using FreezedProcessKiller.ViewModels;

namespace FreezedProcessKiller;

public partial class App : Application
{
    private const string InstanceMutexName = @"Local\FreezedProcessKiller.SingleInstance";
    private const string ShowWindowEventName = @"Local\FreezedProcessKiller.ShowWindow";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showWindowEvent;
    private Thread? _showWindowListener;
    private volatile bool _stopShowWindowListener;
    private TrayService? _tray;
    private MainViewModel? _viewModel;
    private MainWindow? _mainWindow;
    private bool _isExiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        _instanceMutex = new Mutex(true, InstanceMutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            BringExistingInstanceForward();
            Shutdown();
            return;
        }

        base.OnStartup(e);

        _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
        _showWindowListener = new Thread(ListenForShowRequests)
        {
            IsBackground = true,
            Name = "Single instance listener"
        };
        _showWindowListener.Start();

        DispatcherUnhandledException += (_, args) =>
        {
            WriteCrashLog(args.Exception);
            MessageBox.Show(
                $"An unexpected error occurred.\n\n{args.Exception.Message}",
                "Freezed Process Killer",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        var settingsStore = new SettingsStore();
        var settings = settingsStore.Load();
        var historyStore = new HistoryStore(settings.HistoryLimit);
        var theme = new ThemeService(this, settings.Theme);
        var monitor = new ProcessMonitor();

        _viewModel = new MainViewModel(settings, settingsStore, historyStore, monitor, theme);

        _tray = new TrayService(ShowMainWindow, () => _ = RequestExitAsync());
        _mainWindow = new MainWindow(_viewModel, _tray);
        MainWindow = _mainWindow;
        _mainWindow.Show();
    }

    public async Task RequestExitAsync()
    {
        if (_isExiting)
            return;

        _isExiting = true;

        try
        {
            if (_viewModel is not null)
                await _viewModel.ShutdownAsync();
        }
        catch
        {
        }

        _mainWindow?.AllowClose();
        try
        {
            _mainWindow?.Close();
        }
        catch (InvalidOperationException)
        {
        }

        _tray?.Dispose();
        Shutdown();
    }

    public void ShowMainWindow()
    {
        if (_mainWindow is null || _isExiting)
            return;

        if (!_mainWindow.IsVisible)
            _mainWindow.Show();

        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;

        _mainWindow.Activate();
        _mainWindow.Topmost = true;
        _mainWindow.Topmost = false;
        _mainWindow.Focus();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        _viewModel?.PersistSettings();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _stopShowWindowListener = true;
        _showWindowEvent?.Set();
        _showWindowListener?.Join(300);
        _showWindowEvent?.Dispose();
        _tray?.Dispose();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private void ListenForShowRequests()
    {
        while (!_stopShowWindowListener)
        {
            try
            {
                if (_showWindowEvent?.WaitOne(500) != true)
                    continue;

                if (Dispatcher.HasShutdownStarted)
                    return;

                try
                {
                    Dispatcher.BeginInvoke(ShowMainWindow);
                }
                catch (InvalidOperationException)
                {
                    return;
                }
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (ThreadStateException)
            {
                return;
            }
        }
    }

    private static void BringExistingInstanceForward()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ShowWindowEventName, out var showEvent))
            {
                showEvent.Set();
                showEvent.Dispose();
            }
        }
        catch
        {
        }
    }

    private static void WriteCrashLog(Exception exception)
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "FreezedProcessKiller");
            Directory.CreateDirectory(folder);
            File.AppendAllText(
                Path.Combine(folder, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {exception}\n\n");
        }
        catch
        {
        }
    }
}
