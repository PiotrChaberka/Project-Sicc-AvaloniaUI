using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
    private Dataset _dataset = Samples[0];
    private readonly Dictionary<int, CheckBox> _fields = new();
    private bool _ready, _updating, _descending, _compact;

    public SpreadsheetExportView()
    {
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
        if (index < 0 || index >= Samples.Count) return;
        _updating = true;
        _dataset = Samples[index];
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
        RebuildPreview();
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
        FormatHint.Text = csv ? "Lightweight text file, compatible with spreadsheet tools."
            : "Recommended for Excel: typed dates, numbers and clean column headers.";
    }

    private void OnOptionsChanged(object? sender, EventArgs e)
    {
        if (_ready && !_updating) RebuildPreview();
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
        RebuildPreview();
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
        RebuildPreview();
    }

    private void OnDeselectClick(object? sender, RoutedEventArgs e)
    {
        _updating = true;
        foreach (var checkbox in _fields.Values) checkbox.IsChecked = false;
        _updating = false;
        RebuildPreview();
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

    private void RebuildPreview()
    {
        var selected = _fields.Where(pair => pair.Value.IsChecked == true &&
            (!_dataset.Fields[pair.Key].Sensitive || SensitiveInput.IsChecked == true))
            .Select(pair => pair.Key).ToArray();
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
        var filtered = _dataset.Rows.Where(row =>
            (term.Length == 0 || row.Values.Where((_, i) => !_dataset.Fields[i].Sensitive || selected.Contains(i))
                .Any(value => value.Contains(term, StringComparison.OrdinalIgnoreCase))) &&
            (status is null || row.Status == status) &&
            (!from.HasValue || row.Date.HasValue && row.Date.Value.Date >= from.Value) &&
            (!to.HasValue || row.Date.HasValue && row.Date.Value.Date <= to.Value));
        int sortIndex = Array.FindIndex(_dataset.Fields, f => f.Label == SortInput.SelectedItem as string);
        if (sortIndex >= 0)
        {
            filtered = _descending
                ? filtered.OrderByDescending(row => SortValue(row.Values[sortIndex]), StringComparer.OrdinalIgnoreCase)
                : filtered.OrderBy(row => SortValue(row.Values[sortIndex]), StringComparer.OrdinalIgnoreCase);
        }
        var rows = badDates ? Array.Empty<Example>() : filtered.ToArray();
        PreviewCount.Text = $"{rows.Length} of {_dataset.Rows.Length} sample rows";
        PreviewTable.Children.Clear();
        if (badDates) ShowEmpty("Choose a valid date range to preview records.");
        else if (selected.Length == 0) ShowEmpty("Select at least one column to preview the export.");
        else if (rows.Length == 0)
        {
            AddRow(selected, null, true);
            ShowEmpty("No example records match these filters.");
        }
        else
        {
            AddRow(selected, null, true);
            foreach (var row in rows.Take(5)) AddRow(selected, row, false);
        }

        string filename = FileNameInput.Text?.Trim() ?? "";
        bool invalidName = string.IsNullOrWhiteSpace(filename) || filename.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || filename.EndsWith(".", StringComparison.Ordinal) || filename.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)
            || filename.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
        FileNameError.Text = "Enter a valid file name without an extension.";
        FileNameError.IsVisible = invalidName;
        FooterFile.Text = invalidName ? "Choose a valid file name" : filename + ExtensionText.Text;
        PreviewSummary.Text = selected.Length == 0 ? "No columns selected."
            : $"{selected.Length} columns • {rows.Length} matching example records" + (containsSensitive ? " • includes sensitive fields" : " • no flagged private fields");
        string format = FormatInput.SelectedIndex == 1
            ? (DelimiterInput.SelectedIndex == 1 ? "CSV, comma" : "CSV, semicolon") : "Excel workbook";
        FooterSummary.Text = $"{format}  |  {rows.Length} sample rows · {selected.Length} columns  |  Export disabled in design preview";
    }

    // Sort only fictional preview values; real export will sort typed database data.
    private static string SortValue(string value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("000000000000000.0000", CultureInfo.InvariantCulture) : value;

    private void ShowEmpty(string text)
    {
        PreviewTable.Children.Add(new TextBlock
        {
            Text = text, Foreground = ModuleUi.Brush("TextSecondaryBrush"), FontSize = 12,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 22)
        });
    }

    private void AddRow(int[] selected, Example? row, bool header)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", selected.Select(i => _dataset.Fields[i].Width))) };
        for (int c = 0; c < selected.Length; c++)
        {
            int index = selected[c];
            var text = new TextBlock
            {
                Text = header ? _dataset.Fields[index].Label : row!.Values[index],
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
