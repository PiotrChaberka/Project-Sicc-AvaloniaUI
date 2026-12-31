using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Project_SICC.Data;

namespace Project_SICC.Views;

public partial class ContractsView : UserControl
{
    private readonly ContractService _service = new();
    private List<ContractRow> _records = new();
    private int? _selectedId;
    private bool _ready, _busy, _loaded, _available, _updatingDirectory;
    private List<ContractorOption> _contractors = new();

    public ContractsView()
    {
        InitializeComponent();
        _ready = true;
        ClearForm();
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (_loaded || Design.IsDesignMode) return;
        _loaded = true;
        await RunBusyAsync(RefreshAsync);
    }

    private async void OnRefreshClick(object? sender, RoutedEventArgs e) => await RunBusyAsync(RefreshAsync);

    private async Task RefreshAsync()
    {
        ModuleUi.Status(DbIndicator, DbStatus, "Loading...", "Warning");
        try
        {
            int? selectedContractor = (ContractorInput.SelectedItem as ContractorOption)?.ID;
            _contractors = await _service.GetContractorsAsync();
            ContractorInput.ItemsSource = _contractors;
            ContractorInput.SelectedItem = _contractors.FirstOrDefault(x => x.ID == selectedContractor);
            ContractorHint.IsVisible = _contractors.Count == 0;
            _records = await _service.GetAllAsync();
            _available = true;
            ModuleUi.Status(DbIndicator, DbStatus, "Connected", "Success");
        }
        catch
        {
            _records.Clear();
            _available = false;
            ModuleUi.Status(DbIndicator, DbStatus, "Unavailable", "Danger");
            throw;
        }
        finally { ApplyFilter(); }
    }

    private void OnFilterChanged(object? sender, TextChangedEventArgs e) { if (_ready) ApplyFilter(); }
    private void OnListFilterChanged(object? sender, SelectionChangedEventArgs e) { if (_ready) ApplyFilter(); }

    private void ApplyFilter()
    {
        string query = FilterInput.Text?.Trim() ?? "";
        bool Contains(string? value) => ModuleUi.Contains(value, query);
        IEnumerable<ContractRow> source = _records;
        source = ListFilter.SelectedIndex switch { 0 => source.Where(x => x.IsCurrent), 2 => source.Where(x => !x.IsCurrent), _ => source };
        var filtered = source.Where(x => Contains(x.ID.ToString()) || Contains(x.ContractNumber) || Contains(x.ContractorName) || Contains(x.Status)).ToList();
        _updatingDirectory = true;
        try
        {
            DirectoryList.ItemsSource = filtered;
            DirectoryList.SelectedItem = filtered.FirstOrDefault(x => x.ID == _selectedId);
            DirectoryList.IsVisible = filtered.Count > 0;
            EmptyState.IsVisible = filtered.Count == 0;
            EmptyText.Text = !_available ? "Directory unavailable. Use Refresh to try again."
                : _records.Count == 0 ? "No contracts yet. Add your first contract."
                : "No contracts match the current filter.";
            DirectoryCount.Text = _available ? $"{filtered.Count} of {_records.Count} contract(s)" : "Unavailable";
        }
        finally { _updatingDirectory = false; }
    }

    private void OnDirectorySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _updatingDirectory || DirectoryList.SelectedItem is not ContractRow item) return;
        _selectedId = item.ID;
        FormTitle.Text = "Edit Contract";
        FormHint.Text = $"ID #{item.ID}";
        ContractorInput.SelectedItem = _contractors.FirstOrDefault(x => x.ID == item.ContractorID);
        NumberInput.Text = item.ContractNumber;
        StartInput.SelectedDate = new DateTimeOffset(item.StartDate);
        EndInput.SelectedDate = new DateTimeOffset(item.EndDate);
        ValueInput.Text = item.Value.ToString("0.00", CultureInfo.InvariantCulture);
        ActiveInput.IsChecked = item.IsActive;
        SaveButton.Content = "Save Changes";
        DeleteButton.IsVisible = true;
        DeleteConfirmBar.IsVisible = false;
        StatusBanner.IsVisible = false;
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e) => await RunBusyAsync(async () =>
    {
        bool editing = _selectedId.HasValue;
        if (ContractorInput.SelectedItem is not ContractorOption contractor)
            throw new CatalogValidationException("Select a contractor.");
        if (StartInput.SelectedDate is not DateTimeOffset start || EndInput.SelectedDate is not DateTimeOffset end)
            throw new CatalogValidationException("Select both contract dates.");
        var input = new Contract { ContractorID = contractor.ID, ContractNumber = NumberInput.Text ?? "", StartDate = start.Date,
            EndDate = end.Date, Value = CatalogRules.ParseMoney(ValueInput.Text, "Contract value"), IsActive = ActiveInput.IsChecked == true };
        int id = await _service.SaveAsync(input, _selectedId);
        ClearForm();
        await RefreshAfterMutationAsync(editing ? $"Updated contract #{id}." : $"Added contract #{id}.");
    });

    private void OnDeleteClick(object? sender, RoutedEventArgs e) { if (_selectedId.HasValue) DeleteConfirmBar.IsVisible = true; }
    private void OnCancelDeleteClick(object? sender, RoutedEventArgs e) => DeleteConfirmBar.IsVisible = false;

    private async void OnConfirmDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (!_selectedId.HasValue || !DeleteConfirmBar.IsVisible) return;
        int id = _selectedId.Value;
        await RunBusyAsync(async () =>
        {
            await _service.DeleteAsync(id);
            ClearForm();
            await RefreshAfterMutationAsync($"Deleted contract #{id}.");
        });
    }

    private void OnNewClick(object? sender, RoutedEventArgs e) { ClearForm(); StatusBanner.IsVisible = false; }

    private void ClearForm()
    {
        _selectedId = null;
        DirectoryList.SelectedItem = null;
        FormTitle.Text = "New Contract";
        FormHint.Text = "ID is generated automatically.";
        ContractorInput.SelectedItem = null;
        NumberInput.Text = ValueInput.Text = "";
        StartInput.SelectedDate = new DateTimeOffset(DateTime.Today);
        EndInput.SelectedDate = null;
        ActiveInput.IsChecked = true;
        SaveButton.Content = "Save Contract";
        DeleteButton.IsVisible = false;
        DeleteConfirmBar.IsVisible = false;
    }

    private async Task RefreshAfterMutationAsync(string message)
    {
        try { await RefreshAsync(); ModuleUi.Message(StatusBanner, StatusText, message, "Success"); }
        catch { ModuleUi.Message(StatusBanner, StatusText, message + " Directory refresh failed; use Refresh.", "Warning"); }
    }

    private async Task RunBusyAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        FormPanel.IsEnabled = DirectoryPanel.IsEnabled = false;
        try { await action(); }
        catch (CatalogValidationException ex) { ModuleUi.Message(StatusBanner, StatusText, ex.Message, "Warning"); }
        catch { ModuleUi.Message(StatusBanner, StatusText, "Database operation failed. Check PostgreSQL and retry.", "Danger"); }
        finally { _busy = false; FormPanel.IsEnabled = DirectoryPanel.IsEnabled = true; }
    }

    private void OnDismissStatusClick(object? sender, RoutedEventArgs e) => StatusBanner.IsVisible = false;
    private void OnBackClick(object? sender, RoutedEventArgs e) => ModuleUi.Back(this);
}
