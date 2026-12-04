using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using FreezedProcessKiller.Infrastructure;
using FreezedProcessKiller.Services;

namespace FreezedProcessKiller.ViewModels;

public sealed class ProcessPickerViewModel : ObservableObject
{
    private readonly ICollectionView _view;
    private string _searchText = string.Empty;
    private bool _onlyWindowed = true;
    private bool _isLoading;
    private ProcessEntry? _selectedProcess;
    private int _resultCount;

    public ProcessPickerViewModel()
    {
        _view = CollectionViewSource.GetDefaultView(Processes);
        _view.Filter = FilterProcess;

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsLoading);
        ConfirmCommand = new RelayCommand(
            () => CloseRequested?.Invoke(this, true),
            () => SelectedProcess is not null);
    }

    public ObservableCollection<ProcessEntry> Processes { get; } = new();
    public ICollectionView ProcessesView => _view;

    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand ConfirmCommand { get; }

    public event EventHandler<bool>? CloseRequested;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
                ApplyFilter();
        }
    }

    public bool OnlyWindowed
    {
        get => _onlyWindowed;
        set
        {
            if (SetProperty(ref _onlyWindowed, value))
                ApplyFilter();
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (!SetProperty(ref _isLoading, value))
                return;

            RefreshCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }

    public ProcessEntry? SelectedProcess
    {
        get => _selectedProcess;
        set
        {
            if (!SetProperty(ref _selectedProcess, value))
                return;

            ConfirmCommand.RaiseCanExecuteChanged();
        }
    }

    public int ResultCount
    {
        get => _resultCount;
        private set
        {
            if (!SetProperty(ref _resultCount, value))
                return;

            OnPropertyChanged(nameof(ResultCountText));
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }

    public string ResultCountText => ResultCount == 1 ? "1 process" : $"{ResultCount} processes";
    public bool ShowEmptyState => !IsLoading && ResultCount == 0;

    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var entries = await ProcessCatalog.GetProcessesAsync(onlyWindowed: false);

            Processes.Clear();
            foreach (var entry in entries)
                Processes.Add(entry);

            ApplyFilter();
        }
        catch
        {
            Processes.Clear();
            ApplyFilter();
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void RequestClose(bool confirmed) => CloseRequested?.Invoke(this, confirmed);

    private void ApplyFilter()
    {
        _view.Refresh();
        ResultCount = _view.Cast<object>().Count();

        if (SelectedProcess is not null && !_view.Cast<object>().Contains(SelectedProcess))
            SelectedProcess = null;
    }

    private bool FilterProcess(object item)
    {
        if (item is not ProcessEntry entry)
            return false;

        if (OnlyWindowed && !entry.HasWindow)
            return false;

        if (string.IsNullOrWhiteSpace(SearchText))
            return true;

        var search = SearchText.Trim();
        return entry.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
               || entry.ProcessId.ToString().Contains(search, StringComparison.OrdinalIgnoreCase);
    }
}
