using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Project_SICC.Data;

namespace Project_SICC.Views;

public partial class ProductsView : UserControl
{
    private readonly ProductService _service = new();
    private List<Product> _records = new();
    private int? _selectedId;
    private bool _ready, _busy, _loaded, _available, _updatingDirectory;


    public ProductsView()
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


    private void ApplyFilter()
    {
        string query = FilterInput.Text?.Trim() ?? "";
        bool Contains(string? value) => ModuleUi.Contains(value, query);
        IEnumerable<Product> source = _records;

        var filtered = source.Where(x => Contains(x.ID.ToString()) || Contains(x.Company) || Contains(x.ProductName) || Contains(x.Comment)).ToList();
        _updatingDirectory = true;
        try
        {
            DirectoryList.ItemsSource = filtered;
            DirectoryList.SelectedItem = filtered.FirstOrDefault(x => x.ID == _selectedId);
            DirectoryList.IsVisible = filtered.Count > 0;
            EmptyState.IsVisible = filtered.Count == 0;
            EmptyText.Text = !_available ? "Directory unavailable. Use Refresh to try again."
                : _records.Count == 0 ? "No products yet. Add your first product."
                : "No products match the current filter.";
            DirectoryCount.Text = _available ? $"{filtered.Count} of {_records.Count} product(s)" : "Unavailable";
        }
        finally { _updatingDirectory = false; }
    }

    private void OnDirectorySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _updatingDirectory || DirectoryList.SelectedItem is not Product item) return;
        _selectedId = item.ID;
        FormTitle.Text = "Edit Product";
        FormHint.Text = $"ID #{item.ID}";
        CompanyInput.Text = item.Company;
        NameInput.Text = item.ProductName;
        PriceInput.Text = item.SuggestedPrice.ToString("0.00", CultureInfo.InvariantCulture);
        CommentInput.Text = item.Comment ?? "";
        SaveButton.Content = "Save Changes";
        DeleteButton.IsVisible = true;
        DeleteConfirmBar.IsVisible = false;
        StatusBanner.IsVisible = false;
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e) => await RunBusyAsync(async () =>
    {
        bool editing = _selectedId.HasValue;
        var input = new Product { Company = CompanyInput.Text ?? "", ProductName = NameInput.Text ?? "",
            SuggestedPrice = CatalogRules.ParseMoney(PriceInput.Text, "Suggested price"), Comment = CommentInput.Text };
        int id = await _service.SaveAsync(input, _selectedId);
        ClearForm();
        await RefreshAfterMutationAsync(editing ? $"Updated product #{id}." : $"Added product #{id}.");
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
            await RefreshAfterMutationAsync($"Deleted product #{id}.");
        });
    }

    private void OnNewClick(object? sender, RoutedEventArgs e) { ClearForm(); StatusBanner.IsVisible = false; }

    private void ClearForm()
    {
        _selectedId = null;
        DirectoryList.SelectedItem = null;
        FormTitle.Text = "Add Product";
        FormHint.Text = "ID is generated automatically.";
        CompanyInput.Text = NameInput.Text = PriceInput.Text = CommentInput.Text = "";
        SaveButton.Content = "Save Product";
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
