using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Project_SICC.Data;

namespace Project_SICC.Views;

public partial class ContractsHistoryView : UserControl
{
    private readonly ContractService _service = new();
    private List<ContractRow> _contracts = new();
    private List<ContractAuditEntry> _events = new();
    private List<ContractRow> _visible = new();
    private bool _loaded, _busy, _available;

    public ContractsHistoryView() { InitializeComponent(); }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (_loaded || Design.IsDesignMode) return;
        _loaded = true;
        await RefreshAsync();
    }

    private async void OnRefreshClick(object? sender, RoutedEventArgs e) => await RefreshAsync();

    private async Task RefreshAsync()
    {
        if (_busy) return;
        _busy = true;
        FilterPanel.IsEnabled = RefreshButton.IsEnabled = ExportButton.IsEnabled = false;
        ModuleUi.Status(DbIndicator, DbStatus, "Loading...", "Warning");
        try
        {
            _contracts = await _service.GetAllAsync();
            _events = await _service.GetHistoryAsync();
            _available = true;
            ModuleUi.Status(DbIndicator, DbStatus, "Connected", "Success");
            ApplyFilters();
        }
        catch
        {
            _available = false;
            _contracts.Clear(); _events.Clear(); _visible.Clear();
            ArchiveList.ItemsSource = _contracts;
            LogList.ItemsSource = _events;
            ArchiveCount.Text = LogCount.Text = "Unavailable";
            ModuleUi.Status(DbIndicator, DbStatus, "Unavailable", "Danger");
            ModuleUi.Message(StatusBanner, StatusText, "Could not load contract history. Check PostgreSQL and retry.", "Danger");
        }
        finally
        {
            _busy = false;
            FilterPanel.IsEnabled = RefreshButton.IsEnabled = true;
            ExportButton.IsEnabled = _available && _visible.Count > 0;
        }
    }

    private void OnApplyFiltersClick(object? sender, RoutedEventArgs e) { if (!_busy && _available) ApplyFilters(); }

    private void OnClearFiltersClick(object? sender, RoutedEventArgs e)
    {
        SearchInput.Text = "";
        StatusInput.SelectedIndex = 0;
        FromInput.SelectedDate = ToInput.SelectedDate = null;
        if (!_busy && _available) ApplyFilters();
    }

    private void ApplyFilters()
    {
        var from = FromInput.SelectedDate?.Date;
        var to = ToInput.SelectedDate?.Date;
        if (from.HasValue && to.HasValue && from.Value > to.Value)
        {
            ModuleUi.Message(StatusBanner, StatusText, "From date must not be later than To date.", "Warning");
            return;
        }
        string query = SearchInput.Text?.Trim() ?? "";
        bool Contains(string? value) => ModuleUi.Contains(value, query);
        IEnumerable<ContractRow> agreements = _contracts;
        if (StatusInput.SelectedIndex == 0) agreements = agreements.Where(c => !c.IsCurrent);
        else if (StatusInput.SelectedIndex == 2) agreements = agreements.Where(c => c.IsCurrent);

        _visible = agreements.Where(c => (Contains(c.ContractNumber) || Contains(c.ContractorName) ||
            Contains(c.ID.ToString()) || Contains(c.ContractorID.ToString())) &&
            (!from.HasValue || c.EndDate.Date >= from.Value) && (!to.HasValue || c.StartDate.Date <= to.Value)).ToList();

        var events = _events.Where(e => (Contains(e.ContractNumber) || Contains(e.ContractID.ToString()) ||
            Contains(e.ContractorID.ToString()) || Contains(e.EventType)) &&
            (!from.HasValue || e.OccurredAt.Date >= from.Value) && (!to.HasValue || e.OccurredAt.Date <= to.Value)).ToList();

        ArchiveList.ItemsSource = _visible;
        LogList.ItemsSource = events;
        ArchiveEmpty.IsVisible = _visible.Count == 0;
        LogEmpty.IsVisible = events.Count == 0;
        ArchiveCount.Text = $"{_visible.Count} of {_contracts.Count} agreement(s)";
        LogCount.Text = $"{events.Count} of {_events.Count} event(s)";
        ExportButton.IsEnabled = !_busy && _visible.Count > 0;
        StatusBanner.IsVisible = false;
    }

    private async void OnExportClick(object? sender, RoutedEventArgs e)
    {
        if (_busy || !_available || _visible.Count == 0) return;
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null || !storage.CanSave) return;
        var snapshot = _visible.ToList();
        try
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export filtered agreements",
                SuggestedFileName = "sicc-contracts.csv",
                DefaultExtension = "csv",
                FileTypeChoices = new[] { new FilePickerFileType("CSV") { Patterns = new[] { "*.csv" } } }
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            await using var writer = new StreamWriter(stream, new UTF8Encoding(true));
            await writer.WriteLineAsync("Contract number,Contractor,Start date,End date,Value,Status");
            foreach (var row in snapshot)
                await writer.WriteLineAsync(string.Join(",", new[] { Csv(row.ContractNumber), Csv(row.ContractorName),
                    Csv(row.StartText), Csv(row.EndText), row.Value.ToString("0.00", CultureInfo.InvariantCulture), Csv(row.Status) }));
            ModuleUi.Message(StatusBanner, StatusText, $"Exported {snapshot.Count} agreement(s).", "Success");
        }
        catch { ModuleUi.Message(StatusBanner, StatusText, "Could not export the CSV file.", "Danger"); }
    }

    private static string Csv(string value)
    {
        // Avoid interpreting user-entered contract/company names as spreadsheet formulas.
        var trimmed = value.TrimStart();
        if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    private void OnDismissStatusClick(object? sender, RoutedEventArgs e) => StatusBanner.IsVisible = false;
    private void OnBackClick(object? sender, RoutedEventArgs e) => ModuleUi.Back(this);
}
