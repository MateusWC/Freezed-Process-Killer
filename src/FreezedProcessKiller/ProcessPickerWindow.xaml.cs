using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using FreezedProcessKiller.Infrastructure;
using FreezedProcessKiller.Services;
using FreezedProcessKiller.ViewModels;

namespace FreezedProcessKiller;

public partial class ProcessPickerWindow : Window
{
    private readonly ProcessPickerViewModel _viewModel;

    public ProcessPickerWindow(ProcessPickerViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.CloseRequested += OnCloseRequested;
        Loaded += async (_, _) =>
        {
            await viewModel.LoadAsync();
            SearchBox.Focus();
        };
    }

    public ProcessEntry? SelectedProcess => _viewModel.SelectedProcess;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        try
        {
            var handle = new WindowInteropHelper(this).Handle;
            var preference = NativeMethods.DWMWCP_ROUND;
            NativeMethods.DwmSetWindowAttribute(
                handle,
                NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
                ref preference,
                sizeof(int));
        }
        catch
        {
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.CloseRequested -= OnCloseRequested;
        base.OnClosed(e);
    }

    private void OnCloseRequested(object? sender, bool confirmed)
    {
        if (confirmed && _viewModel.SelectedProcess is null)
            return;

        DialogResult = confirmed;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
        => DialogResult = false;

    private void ProcessList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.SelectedProcess is not null)
            DialogResult = true;
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        if (_viewModel.SelectedProcess is null)
        {
            _viewModel.SelectedProcess = _viewModel.ProcessesView
                .Cast<object>()
                .OfType<ProcessEntry>()
                .FirstOrDefault();
        }

        if (_viewModel.SelectedProcess is not null)
        {
            e.Handled = true;
            DialogResult = true;
        }
    }
}
