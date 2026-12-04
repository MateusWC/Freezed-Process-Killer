using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using FreezedProcessKiller.Infrastructure;
using FreezedProcessKiller.Models;
using FreezedProcessKiller.Services;
using FreezedProcessKiller.ViewModels;
using Microsoft.Win32;

namespace FreezedProcessKiller;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly TrayService _tray;
    private readonly DispatcherTimer _toastTimer;
    private bool _forceClose;
    private bool _trayHintShown;
    private int _toastVersion;

    public MainWindow(MainViewModel viewModel, TrayService tray)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _tray = tray;
        DataContext = viewModel;

        _viewModel.BrowseRequested += OnBrowseRequested;
        _viewModel.ExecutableBrowseRequested += OnExecutableBrowseRequested;
        _viewModel.ToastRequested += OnToastRequested;

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _toastTimer.Tick += (_, _) => HideToast();

        Loaded += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_viewModel.TargetProcess))
                Sidebar.FocusTarget();
        };
    }

    public void AllowClose() => _forceClose = true;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        try
        {
            var handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)?.AddHook(WindowProc);

            var preference = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(
                handle,
                NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
                ref preference,
                sizeof(int));
        }
        catch
        {
            // Rounded corners are a Windows 11 nicety; Windows 10 ignores them.
        }
    }

    /// <summary>
    /// WindowStyle=None otherwise maximizes against the full monitor and hides part
    /// of the window behind the taskbar. Constrain it to the monitor work area.
    /// </summary>
    private static IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != NativeMethods.WM_GETMINMAXINFO)
            return IntPtr.Zero;

        var info = Marshal.PtrToStructure<NativeMethods.MinMaxInfo>(lParam);
        var monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero)
            return IntPtr.Zero;

        var monitorInfo = new NativeMethods.MonitorInfo
        {
            Size = Marshal.SizeOf<NativeMethods.MonitorInfo>()
        };

        if (!NativeMethods.GetMonitorInfo(monitor, ref monitorInfo))
            return IntPtr.Zero;

        var work = monitorInfo.WorkArea;

        info.MaxPosition.X = work.Left - monitorInfo.Monitor.Left;
        info.MaxPosition.Y = work.Top - monitorInfo.Monitor.Top;
        info.MaxSize.X = work.Right - work.Left;
        info.MaxSize.Y = work.Bottom - work.Top;
        info.MaxTrackSize.X = info.MaxSize.X;
        info.MaxTrackSize.Y = info.MaxSize.Y;

        Marshal.StructureToPtr(info, lParam, true);
        handled = true;
        return IntPtr.Zero;
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.BrowseRequested -= OnBrowseRequested;
        _viewModel.ExecutableBrowseRequested -= OnExecutableBrowseRequested;
        _viewModel.ToastRequested -= OnToastRequested;
        _toastTimer.Stop();
        base.OnClosed(e);
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_forceClose)
            return;

        if (_viewModel.CloseToTray)
        {
            e.Cancel = true;
            Hide();

            if (!_trayHintShown)
            {
                _tray.ShowBalloon(
                    "Still running",
                    "Freezed Process Killer keeps monitoring in the background. Use the tray icon to reopen it.",
                    warning: false);
                _trayHintShown = true;
            }

            return;
        }

        e.Cancel = true;
        if (Application.Current is App app)
            Dispatcher.BeginInvoke(new Action(() => _ = app.RequestExitAsync()));
    }

    private void OnBrowseRequested(object? sender, EventArgs e)
    {
        var pickerViewModel = new ProcessPickerViewModel();
        var picker = new ProcessPickerWindow(pickerViewModel) { Owner = this };

        if (picker.ShowDialog() == true && picker.SelectedProcess is not null)
            _viewModel.ApplyPickedProcess(picker.SelectedProcess);
    }

    private void OnExecutableBrowseRequested(object? sender, EventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose an executable",
            Filter = "Executable files (*.exe)|*.exe|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) == true)
            _viewModel.ApplyPickedExecutable(dialog.FileName);
    }

    private void OnToastRequested(object? sender, ToastMessage message)
    {
        if (!IsVisible || WindowState == WindowState.Minimized)
        {
            _tray.ShowBalloon(
                message.Title,
                message.Message ?? string.Empty,
                message.Tone is ActivityTone.Warning or ActivityTone.Danger);
            return;
        }

        ShowToast(message);
    }

    private void ShowToast(ToastMessage message)
    {
        var (brushKey, softKey, glyph) = message.Tone switch
        {
            ActivityTone.Danger => ("DangerBrush", "DangerSoftBrush", "IconWarning"),
            ActivityTone.Warning => ("WarningBrush", "WarningSoftBrush", "IconWarning"),
            ActivityTone.Success => ("SuccessBrush", "SuccessSoftBrush", "IconCheck"),
            _ => ("AccentBrush", "AccentSoftBrush", "IconInfo")
        };

        ToastIconHost.Background = (Brush)FindResource(softKey);
        ToastIcon.Stroke = (Brush)FindResource(brushKey);
        ToastIcon.Data = (Geometry)FindResource(glyph);
        ToastTitle.Text = message.Title;
        ToastMessage.Text = message.Message ?? string.Empty;
        ToastMessage.Visibility = string.IsNullOrWhiteSpace(message.Message)
            ? Visibility.Collapsed
            : Visibility.Visible;

        ToastHost.Visibility = Visibility.Visible;
        _toastVersion++;
        ToastHost.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });

        ToastTransform.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(170))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });

        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HideToast()
    {
        _toastTimer.Stop();
        var version = _toastVersion;

        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(140))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };

        fade.Completed += (_, _) =>
        {
            if (version != _toastVersion)
                return;

            ToastHost.Visibility = Visibility.Collapsed;
            ToastHost.Opacity = 0;
        };

        ToastHost.BeginAnimation(OpacityProperty, fade);
    }

    private void ToastClose_Click(object sender, RoutedEventArgs e) => HideToast();
}
