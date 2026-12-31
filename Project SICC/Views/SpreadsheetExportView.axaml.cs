using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Platform.Storage;
using Project_SICC.Data;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Project_SICC.ViewModels;
using static Project_SICC.ViewModels.SpreadsheetExportViewModel;

namespace Project_SICC.Views;

public partial class SpreadsheetExportView : UserControl
{
    private Dataset _dataset = Datasets[0];
    private readonly Dictionary<int, CheckBox> _fields = new();
    private bool _ready, _updating, _descending, _compact, _attached, _loading, _available, _exporting;
    private readonly SpreadsheetExportService _service;
    private Row[] _sourceRows = Array.Empty<Row>(), _visible = Array.Empty<Row>();
    private HashSet<int> _requestedSensitive = new();
    private CancellationTokenSource? _loadCts, _exportCts;
    private bool _canExport;

    public SpreadsheetExportView() : this(new SpreadsheetExportService()) { }

    internal SpreadsheetExportView(SpreadsheetExportService service)
    {
        _service = service;
        InitializeComponent();
        _ready = true;
        Reset();
    }

    private void Reset()
    {
        _updating = true;
        FormatInput.SelectedIndex = 0;
        DelimiterInput.SelectedIndex = 0;
        DatasetInput.SelectedIndex = 0;
        _updating = false;
        LoadDataset(0);
        UpdateFormat();
        RebuildPreview();
    }

    private void LoadDataset(int index)
    {
        if (index < 0 || index >= Datasets.Count) return;
        _updating = true;
        _dataset = Datasets[index];
        DatasetHint.Text = _dataset.Description;
        FileNameInput.Text = $"sicc_{_dataset.Slug}_{DateTime.Today:yyyy-MM-dd}";
        SearchInput.Text = "";
        FromInput.SelectedDate = ToInput.SelectedDate = null;
        DatesPanel.IsVisible = _dataset.DateLabel is not null;
        DateLabel.Text = _dataset.DateLabel ?? "";
        StatusPanel.IsVisible = _dataset.Statuses is not null;
        StatusLabel.Text = _dataset.StatusLabel ?? "Status";
        StatusInput.ItemsSource = _dataset.Statuses ?? Array.Empty<string>();
        StatusInput.SelectedIndex = _dataset.Statuses is null ? -1 : 0;
        SortInput.ItemsSource = _dataset.Fields.Where(f => !f.Sensitive).Select(f => f.Label).ToArray();
        SortInput.SelectedIndex = 0;
        _descending = false;
        SortDirectionButton.Content = "ASC";

        ColumnPanel.Children.Clear();
        _fields.Clear();
        SensitiveInput.IsChecked = false;
        PrivacyPanel.IsVisible = _dataset.Fields.Any(f => f.Sensitive);
        for (int i = 0; i < _dataset.Fields.Length; i++)
        {
            var field = _dataset.Fields[i];
            var checkbox = new CheckBox
            {
                Content = new TextBlock { Text = field.Label, FontSize = 12.5, TextWrapping = TextWrapping.Wrap },
                IsChecked = field.Default && !field.Sensitive,
                IsEnabled = !field.Sensitive,
                Width = 152,
                MinHeight = 32,
                Margin = new Thickness(0, 0, 5, 3)
            };
            AutomationProperties.SetName(checkbox, field.Sensitive ? $"{field.Label} (sensitive)" : field.Label);
            if (field.Sensitive) ToolTip.SetTip(checkbox, "Sensitive field: enable private columns before selecting.");
            checkbox.IsCheckedChanged += OnOptionsChanged;
            _fields.Add(i, checkbox);
            ColumnPanel.Children.Add(checkbox);
        }
        _updating = false;
        if (_attached) BeginLoad(); else RebuildPreview();
    }

    private void OnDatasetChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_ready && !_updating) LoadDataset(DatasetInput.SelectedIndex);
    }

    private void OnFormatChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _updating) return;
        UpdateFormat();
        RebuildPreview();
    }

    private void UpdateFormat()
    {
        bool csv = FormatInput.SelectedIndex == 1;
        CsvPanel.IsVisible = csv;
        ExtensionText.Text = csv ? ".csv" : ".xlsx";
        FormatHint.Text = csv ? "UTF-8 text file. Spreadsheet apps may auto-format identifiers; use Excel for exact text types."
            : "Recommended for Excel: typed dates, numbers and clean column headers.";
    }

    private void OnOptionsChanged(object? sender, EventArgs e)
    {
        if (_ready && !_updating) UpdateSelection();
    }

    private void OnSelectionOptionsChanged(object? sender, SelectionChangedEventArgs e) => OnOptionsChanged(sender, e);
    private void OnTextOptionsChanged(object? sender, TextChangedEventArgs e) => OnOptionsChanged(sender, e);
    private void OnDateOptionsChanged(object? sender, DatePickerSelectedValueChangedEventArgs e) => OnOptionsChanged(sender, EventArgs.Empty);

    private void OnPrivacyChanged(object? sender, RoutedEventArgs e)
    {
        if (!_ready || _updating) return;
        _updating = true;
        bool allow = SensitiveInput.IsChecked == true;
        foreach (var (index, checkbox) in _fields)
        {
            if (!_dataset.Fields[index].Sensitive) continue;
            checkbox.IsEnabled = allow;
            if (!allow) checkbox.IsChecked = false;
        }
        _updating = false;
        UpdateSelection();
    }

    private void OnSelectSafeClick(object? sender, RoutedEventArgs e)
    {
        _updating = true;
        foreach (var (index, checkbox) in _fields)
            checkbox.IsChecked = !_dataset.Fields[index].Sensitive;
        SensitiveInput.IsChecked = false;
        foreach (var (index, checkbox) in _fields)
            checkbox.IsEnabled = !_dataset.Fields[index].Sensitive;
        _updating = false;
        UpdateSelection();
    }

    private void OnDeselectClick(object? sender, RoutedEventArgs e)
    {
        _updating = true;
        foreach (var checkbox in _fields.Values) checkbox.IsChecked = false;
        _updating = false;
        UpdateSelection();
    }

    private void OnResetClick(object? sender, RoutedEventArgs e) => Reset();

    private void OnClearFiltersClick(object? sender, RoutedEventArgs e)
    {
        _updating = true;
        SearchInput.Text = "";
        FromInput.SelectedDate = ToInput.SelectedDate = null;
        if (StatusPanel.IsVisible) StatusInput.SelectedIndex = 0;
        SortInput.SelectedIndex = 0;
        _descending = false;
        SortDirectionButton.Content = "ASC";
        _updating = false;
        RebuildPreview();
    }

    private void OnSortDirectionClick(object? sender, RoutedEventArgs e)
    {
        _descending = !_descending;
        SortDirectionButton.Content = _descending ? "DESC" : "ASC";
        RebuildPreview();
    }

    private void OnPageSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (!_ready) return;
        bool compact = e.NewSize.Width < 850;
        if (_compact == compact) return;
        _compact = compact;
        WorkspaceGrid.ColumnDefinitions = new ColumnDefinitions(compact ? "*" : "330,*");
        Grid.SetColumn(ReviewPanel, compact ? 0 : 1);
        Grid.SetRow(ReviewPanel, compact ? 1 : 0);
    }

    private int[] SelectedColumns() => _fields.Where(pair => pair.Value.IsChecked == true &&
        (!_dataset.Fields[pair.Key].Sensitive || SensitiveInput.IsChecked == true)).Select(pair => pair.Key).OrderBy(i=>i).ToArray();

    private void RebuildPreview()
    {
        var selected = SelectedColumns();
        bool containsSensitive = selected.Any(i => _dataset.Fields[i].Sensitive);
        PrivacyWarning.IsVisible = containsSensitive;
        ColumnCount.Text = $"{selected.Length} of {_dataset.Fields.Length} selected";

        var from = DatesPanel.IsVisible ? FromInput.SelectedDate?.Date : null;
        var to = DatesPanel.IsVisible ? ToInput.SelectedDate?.Date : null;
        bool badDates = from.HasValue && to.HasValue && from.Value > to.Value;
        DateError.Text = "End date must be on or after the start date.";
        DateError.IsVisible = badDates;

        string term = SearchInput.Text?.Trim() ?? "";
        string? status = StatusPanel.IsVisible && StatusInput.SelectedIndex > 0
            ? StatusInput.SelectedItem as string : null;
        var filtered = _sourceRows.Where(row =>
            (term.Length == 0 || row.Values.Where((_, i) => !_dataset.Fields[i].Sensitive || selected.Contains(i))
                .Any(value => DisplayValue(value).Contains(term, StringComparison.OrdinalIgnoreCase))) &&
            (status is null || row.Status == status) &&
            (!from.HasValue || row.Date.HasValue && row.Date.Value.Date >= from.Value) &&
            (!to.HasValue || row.Date.HasValue && row.Date.Value.Date <= to.Value));
        int sortIndex = Array.FindIndex(_dataset.Fields, f => f.Label == SortInput.SelectedItem as string);
        if (sortIndex >= 0)
        {
            filtered = _descending
                ? filtered.OrderByDescending(row => row.Values[sortIndex], ValueComparer.Instance)
                : filtered.OrderBy(row => row.Values[sortIndex], ValueComparer.Instance);
        }
        var rows = badDates || !_available ? Array.Empty<Row>() : filtered.ToArray();
        _visible = rows;
        PreviewCount.Text = _loading ? "Loading..." : !_available ? "Unavailable" : $"{rows.Length} of {_sourceRows.Length} rows";
        PreviewTable.Children.Clear();
        if (_loading) ShowEmpty("Loading records from PostgreSQL...");
        else if (!_available) ShowEmpty("No data loaded. Select Refresh to try again.");
        else if (badDates) ShowEmpty("Choose a valid date range to preview records.");
        else if (selected.Length == 0) ShowEmpty("Select at least one column to preview the export.");
        else if (rows.Length == 0)
        {
            AddRow(selected, null, true);
            ShowEmpty("No records match these filters.");
        }
        else
        {
            AddRow(selected, null, true);
            foreach (var row in rows.Take(8)) AddRow(selected, row, false);
        }

        string filename = FileNameInput.Text?.Trim() ?? "";
        bool invalidName = string.IsNullOrWhiteSpace(filename) || filename.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || filename.EndsWith(".", StringComparison.Ordinal) || IsReservedName(filename) || filename.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)
            || filename.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
        FileNameError.Text = "Enter a valid file name without an extension.";
        FileNameError.IsVisible = invalidName;
        FooterFile.Text = invalidName ? "Choose a valid file name" : filename + ExtensionText.Text;
        PreviewSummary.Text = selected.Length == 0 ? "No columns selected."
            : $"{selected.Length} columns • {rows.Length} matching records" + (containsSensitive ? " • includes sensitive fields" : " • no flagged private fields") + (rows.Length > 8 ? " • first 8 shown" : "");
        string format = FormatInput.SelectedIndex == 1
            ? (DelimiterInput.SelectedIndex == 1 ? "CSV, comma" : "CSV, semicolon") : "Excel workbook";
        FooterSummary.Text = $"{format}  |  {rows.Length} rows · {selected.Length} columns" + (_loading ? "  |  Refreshing data..." : _exporting ? "  |  Exporting..." : "");
        _canExport = _available && !_loading && !_exporting && !badDates && !invalidName && rows.Length > 0 && selected.Length > 0;
        ExportButton.IsEnabled = _canExport;
        CancelButton.IsVisible = _loading || _exporting;
        RefreshButton.IsEnabled = !_exporting && !_loading;
        ConfigPanel.IsEnabled = ReviewPanel.IsEnabled = !_exporting;
        DbStatus.Text = _loading ? "Loading" : _available ? "Connected" : "Not connected";
        DbIndicator.Fill = ModuleUi.Brush(_available && !_loading ? "SuccessBrush" : "WarningBrush");
    }

    private static string DisplayValue(object? value) => value switch
    {
        null => "",
        decimal amount => amount.ToString("N2", CultureInfo.CurrentCulture),
        DateTime date => date.TimeOfDay == TimeSpan.Zero ? date.ToString("yyyy-MM-dd") : date.ToString("yyyy-MM-dd HH:mm:ss"),
        _ => Convert.ToString(value, CultureInfo.CurrentCulture) ?? ""
    };

    private sealed class ValueComparer : IComparer<object?>
    {
        public static ValueComparer Instance { get; } = new();
        public int Compare(object? a, object? b)
        {
            if (ReferenceEquals(a,b)) return 0;
            if (a is null) return -1;
            if (b is null) return 1;
            if (a is IComparable comparable && a.GetType()==b.GetType() && a is not string) return comparable.CompareTo(b);
            return StringComparer.CurrentCultureIgnoreCase.Compare(DisplayValue(a), DisplayValue(b));
        }
    }

    private static bool IsReservedName(string name)
    {
        string stem = name.Split('.')[0].ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" || stem.Length==4 &&
               (stem.StartsWith("COM",StringComparison.Ordinal) || stem.StartsWith("LPT",StringComparison.Ordinal)) &&
               stem[3] is >= '1' and <= '9';
    }


    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (Design.IsDesignMode || _attached) return;
        _attached = true;
        BeginLoad();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _attached = false;
        _loadCts?.Cancel();
        _exportCts?.Cancel();
        _sourceRows = _visible = Array.Empty<Row>();
        _available = false;
    }

    private void UpdateSelection()
    {
        var sensitive = SelectedColumns().Where(i=>_dataset.Fields[i].Sensitive).ToHashSet();
        if (_attached && !_requestedSensitive.SetEquals(sensitive)) BeginLoad();
        else RebuildPreview();
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e) => BeginLoad();

    private async void BeginLoad()
    {
        if (!_attached || _exporting) return;
        _loadCts?.Cancel();
        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        _loadCts = cts;
        var dataset = _dataset;
        var sensitive = SelectedColumns().Where(i=>dataset.Fields[i].Sensitive).ToHashSet();
        _requestedSensitive = sensitive;
        _sourceRows = _visible = Array.Empty<Row>();
        _available = false;
        _loading = true;
        StatusBanner.IsVisible = false;
        RebuildPreview();
        try
        {
            var rows = await _service.LoadAsync(dataset,sensitive,cts.Token);
            if (_loadCts != cts || !_attached) return;
            _sourceRows = rows;
            _available = true;
            PreviewNote.Text = "Live database snapshot — refresh to reload";
        }
        catch (OperationCanceledException)
        {
            if (_loadCts == cts && _attached) ModuleUi.Message(StatusBanner,StatusText,"Loading cancelled or timed out. Refresh to try again.","Warning");
        }
        catch (Exception)
        {
            if (_loadCts == cts && _attached) ModuleUi.Message(StatusBanner,StatusText,"Could not load this dataset. Check the PostgreSQL connection and retry.","Danger");
        }
        finally
        {
            if (_loadCts==cts)
            {
                _loadCts=null; _loading=false;
                if (_attached) RebuildPreview();
            }
            cts.Dispose();
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        _loadCts?.Cancel();
        _exportCts?.Cancel();
    }

    private void OnDismissStatusClick(object? sender, RoutedEventArgs e) => StatusBanner.IsVisible=false;

    private async void OnExportClick(object? sender, RoutedEventArgs e)
    {
        if (!_canExport || _exporting) return;
        var storage=TopLevel.GetTopLevel(this)?.StorageProvider;
        if(storage is null || !storage.CanSave)
        {
            ModuleUi.Message(StatusBanner,StatusText,"A local save dialog is not available.","Danger");return;
        }

        // Snapshot exactly the rows, columns and format currently previewed.
        var dataset=_dataset; var columns=SelectedColumns(); var rows=_visible.ToArray();
        bool csv=FormatInput.SelectedIndex==1;
        char delimiter=DelimiterInput.SelectedIndex==1?',':';';
        string ext=csv?"csv":"xlsx";
        var cts=new CancellationTokenSource();
        _exportCts=cts; _exporting=true; StatusBanner.IsVisible=false; RebuildPreview();
        try
        {
            var file=await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title="Export spreadsheet",
                SuggestedFileName=(FileNameInput.Text?.Trim() ?? "sicc_export")+"."+ext,
                DefaultExtension=ext, ShowOverwritePrompt=true,
                FileTypeChoices=new[]{new FilePickerFileType(csv?"CSV document":"Excel workbook"){Patterns=new[]{"*."+ext}}}
            });
            if (file is null)
            {
                if(_attached) ModuleUi.Message(StatusBanner,StatusText,"Export cancelled. No file was written.","Warning");
                return;
            }
            cts.Token.ThrowIfCancellationRequested();
            string? path=file.TryGetLocalPath();
            if(string.IsNullOrWhiteSpace(path)) { ModuleUi.Message(StatusBanner,StatusText,"Choose a local file destination for an atomic export.","Warning");return; }
            if(!string.Equals(Path.GetExtension(path),"."+ext,StringComparison.OrdinalIgnoreCase))
            { ModuleUi.Message(StatusBanner,StatusText,$"Choose a file ending in .{ext}.","Warning");return; }
            // The native save dialog confirms existing-file overwrites. An
            // unexpected new file appearing after this check is never overwritten.
            bool overwrite=File.Exists(path);
            await SpreadsheetFileWriter.WriteAsync(path,dataset,columns,rows,csv,delimiter,overwrite,cts.Token);
            if(_attached) ModuleUi.Message(StatusBanner,StatusText,$"Exported {rows.Length} records to {Path.GetFileName(path)}.","Success");
        }
        catch(OperationCanceledException)
        { if(_attached) ModuleUi.Message(StatusBanner,StatusText,"Export cancelled. No partial file was published.","Warning"); }
        catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.Xml.XmlException)
        { if(_attached) ModuleUi.Message(StatusBanner,StatusText,"Export could not be completed. Check the file format, destination, disk space and permissions.","Danger"); }
        catch(Exception)
        { if(_attached) ModuleUi.Message(StatusBanner,StatusText,"Export failed. No incomplete export was published.","Danger"); }
        finally
        {
            _exportCts=null; _exporting=false; cts.Dispose();
            if(_attached) RebuildPreview();
        }
    }

    private void ShowEmpty(string text)
    {
        PreviewTable.Children.Add(new TextBlock
        {
            Text = text, Foreground = ModuleUi.Brush("TextSecondaryBrush"), FontSize = 12,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 22)
        });
    }

    private void AddRow(int[] selected, Row? row, bool header)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", selected.Select(i => _dataset.Fields[i].Width))) };
        for (int c = 0; c < selected.Length; c++)
        {
            int index = selected[c];
            var text = new TextBlock
            {
                Text = header ? _dataset.Fields[index].Label : DisplayValue(row!.Values[index]),
                FontSize = header ? 11.5 : 12.5,
                FontWeight = header ? FontWeight.SemiBold : FontWeight.Normal,
                Foreground = ModuleUi.Brush(header ? "TextSecondaryBrush" : "TextPrimaryBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            var cell = new Border
            {
                Child = text, Padding = new Thickness(10, 7),
                Background = ModuleUi.Brush(header ? "BgElevatedBrush" : "BgInputBrush"),
                BorderBrush = ModuleUi.Brush("BorderSubtleBrush"), BorderThickness = new Thickness(0, 0, 1, 1)
            };
            Grid.SetColumn(cell, c);
            grid.Children.Add(cell);
        }
        PreviewTable.Children.Add(grid);
    }
}
