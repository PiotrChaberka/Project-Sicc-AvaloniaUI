using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Project_SICC.Data;
using Project_SICC.ViewModels;

namespace Project_SICC.Views;

public partial class ContractorDetailsView : UserControl
{
    private readonly ContractorService _service;
    private List<Contractor> _contractors = new();
    private int? _selectedId;
    private bool _busy;
    private bool _updatingDirectory;
    private bool _loaded;
    private bool _directoryAvailable;

    public ContractorDetailsView() : this(new ContractorService()) { }

    internal ContractorDetailsView(ContractorService service)
    {
        _service = service;
        InitializeComponent();
        IssuerLimitYear.Text = DateTime.Today.Year.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (_loaded || Design.IsDesignMode) return;
        _loaded = true;
        await RunBusyAsync(RefreshDirectoryAsync);
    }

    private async void OnRefreshClick(object? sender, RoutedEventArgs e)
        => await RunBusyAsync(RefreshDirectoryAsync);

    private async Task RefreshDirectoryAsync()
    {
        DbStatus.Text = "Loading...";
        DbIndicator.Fill = FindBrush("WarningBrush");
        try
        {
            _contractors = await _service.GetAllAsync();
            _directoryAvailable = true;
            DbStatus.Text = "Connected";
            DbIndicator.Fill = FindBrush("SuccessBrush");
        }
        catch
        {
            _directoryAvailable = false;
            _contractors.Clear();
            DbStatus.Text = "Unavailable";
            DbIndicator.Fill = FindBrush("DangerBrush");
            throw;
        }
        finally
        {
            ApplyFilter();
        }
    }

    private void OnFilterChanged(object? sender, TextChangedEventArgs e)
    {
        if (DirectoryList is not null) ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = FilterInput.Text?.Trim() ?? "";
        bool Contains(string? value) => (value ?? "").Contains(query, StringComparison.OrdinalIgnoreCase);

        var matches = string.IsNullOrEmpty(query)
            ? _contractors
            : _contractors.Where(c => Contains(c.ID.ToString()) || Contains(c.Name) ||
                  Contains(c.Company) || Contains(c.Email) || Contains(c.PhoneNumber) ||
                  Contains(c.TaxIdentifier) || (c.IsIssuer && Contains("own issuer seller"))).ToList();

        _updatingDirectory = true;
        try
        {
            DirectoryList.ItemsSource = matches;
            DirectoryList.SelectedItem = matches.FirstOrDefault(c => c.ID == _selectedId);
            DirectoryList.IsVisible = matches.Count > 0;
            EmptyState.IsVisible = matches.Count == 0;
            EmptyText.Text = !_directoryAvailable ? "Directory unavailable. Use Refresh to try again."
                : _contractors.Count == 0 ? "No contractors yet. Add your first contractor."
                : "No contractors match this filter.";
            DirectoryCount.Text = !_directoryAvailable ? "Unavailable"
                : $"{matches.Count} of {_contractors.Count} contractor(s)";
        }
        finally { _updatingDirectory = false; }
    }

    private void OnDirectorySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_updatingDirectory || DirectoryList.SelectedItem is not Contractor contractor) return;
        _selectedId = contractor.ID;
        FormTitle.Text = "Edit Contractor";
        FormHint.Text = $"ID #{contractor.ID}";
        IssuerInput.IsChecked = contractor.IsIssuer;
        NameInput.Text = contractor.Name;
        CompanyInput.Text = contractor.Company;
        EmailInput.Text = contractor.Email;
        PhoneInput.Text = contractor.PhoneNumber;
        TaxInput.Text = contractor.TaxIdentifier ?? "";
        AddressInput.Text = contractor.BillingAddress ?? "";
        PostalInput.Text = contractor.PostalCode ?? "";
        CityInput.Text = contractor.City ?? "";
        CountryInput.Text = contractor.Country ?? "";
        SaveButton.Content = "Save Changes";
        DeleteButton.IsVisible = true;
        DeleteConfirmBar.IsVisible = false;
        StatusBanner.IsVisible = false;
        RefreshIssuerLimit();
    }

    private void OnIssuerChecked(object? sender, RoutedEventArgs e)
    {
        if(IssuerLimitPanel is not null)RefreshIssuerLimit();
    }
    private void OnLimitYearChanged(object? sender,TextChangedEventArgs e)
    {
        if(IssuerLimitPanel is not null&&IssuerLimitPanel.IsVisible)RefreshIssuerLimit();
    }
    private bool TryLimitYear(out int year)=>int.TryParse(IssuerLimitYear.Text,System.Globalization.NumberStyles.None,
        System.Globalization.CultureInfo.InvariantCulture,out year)&&LedgerRules.ValidYear(year);
    private void RefreshIssuerLimit()
    {
        var contractor=_contractors.FirstOrDefault(c=>c.ID==_selectedId);
        IssuerLimitPanel.IsVisible=contractor?.IsIssuer==true&&IssuerInput.IsChecked==true;
        if(!IssuerLimitPanel.IsVisible)return;
        if(!TryLimitYear(out int year))
        {
            IssuerLimitHint.Text="Enter a year between 2000 and 2100.";IssuerLimitAmount.Text=IssuerLimitSource.Text="";
            SaveIssuerLimitButton.IsEnabled=ResetIssuerLimitButton.IsEnabled=false;return;
        }
        var limit=IssuerLimitRules.Get(contractor!.IssuerLimitsJson,year);
        IssuerLimitAmount.Text=limit.Amount?.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)??"";
        IssuerLimitSource.Text=limit.Amount.HasValue?limit.Source:"";
        IssuerLimitHint.Text=limit.IsInvalid?limit.Source:limit.IsCustom?"Saved custom reference for this issuer/year.":limit.Source;
        SaveIssuerLimitButton.IsEnabled=!limit.IsInvalid;ResetIssuerLimitButton.IsEnabled=limit.IsCustom&&!limit.IsInvalid;
    }
    private async void OnSaveIssuerLimitClick(object? sender,RoutedEventArgs e)
    {
        if(!_selectedId.HasValue||!TryLimitYear(out int year))return;int id=_selectedId.Value;
        try
        {
            decimal amount=CatalogRules.ParseMoney(IssuerLimitAmount.Text,"Quarterly reference limit");string? source=IssuerLimitSource.Text;
            await RunBusyAsync(async()=>
            {
                var json=await _service.SaveIssuerLimitAsync(id,year,amount,source);
                var local=_contractors.FirstOrDefault(c=>c.ID==id);if(local is not null)local.IssuerLimitsJson=json;
                RefreshIssuerLimit();ShowMessage($"Saved issuer #{id} reference limit for {year}.","Success","CheckIcon");
            });
        }
        catch(CatalogValidationException ex){ShowMessage(ex.Message,"Warning","AlertIcon");}
    }
    private async void OnResetIssuerLimitClick(object? sender,RoutedEventArgs e)
    {
        if(!_selectedId.HasValue||!TryLimitYear(out int year))return;int id=_selectedId.Value;
        await RunBusyAsync(async()=>
        {
            var json=await _service.SaveIssuerLimitAsync(id,year,null,null);
            var local=_contractors.FirstOrDefault(c=>c.ID==id);if(local is not null)local.IssuerLimitsJson=json;
            RefreshIssuerLimit();ShowMessage($"Reset issuer #{id} reference for {year}.","Success","CheckIcon");
        });
    }


    private async void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        await RunBusyAsync(async () =>
        {
            bool editing = _selectedId.HasValue;
            var input = new Contractor
            {
                IsIssuer = IssuerInput.IsChecked == true,
                Name = NameInput.Text ?? "",
                Company = CompanyInput.Text ?? "",
                Email = EmailInput.Text ?? "",
                PhoneNumber = PhoneInput.Text ?? "",
                TaxIdentifier = TaxInput.Text,
                BillingAddress = AddressInput.Text,
                PostalCode = PostalInput.Text,
                City = CityInput.Text,
                Country = CountryInput.Text
            };

            var id = await _service.SaveAsync(input, _selectedId);
            ClearForm();
            await RefreshAfterMutationAsync(editing ? $"Updated contractor #{id}." : $"Added contractor #{id}.");
        });
    }

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (_selectedId.HasValue) DeleteConfirmBar.IsVisible = true;
    }

    private void OnCancelDeleteClick(object? sender, RoutedEventArgs e)
        => DeleteConfirmBar.IsVisible = false;

    private async void OnConfirmDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (!_selectedId.HasValue || !DeleteConfirmBar.IsVisible) return;
        int id = _selectedId.Value;
        await RunBusyAsync(async () =>
        {
            await _service.DeleteAsync(id);
            ClearForm();
            await RefreshAfterMutationAsync($"Deleted contractor #{id}.");
        });
    }

    private async Task RefreshAfterMutationAsync(string success)
    {
        try
        {
            await RefreshDirectoryAsync();
            ShowMessage(success, "Success", "CheckIcon");
        }
        catch
        {
            ShowMessage(success + " The directory could not be refreshed; use Refresh to retry.", "Warning", "AlertIcon");
        }
    }

    private async Task RunBusyAsync(Func<Task> action)
    {
        if (_busy) return;
        _busy = true;
        FormPanel.IsEnabled = false;
        DirectoryPanel.IsEnabled = false;
        try
        {
            await action();
        }
        catch (ContractorOperationException ex)
        {
            ShowMessage(ex.Message, "Warning", "AlertIcon");
        }
        catch
        {
            ShowMessage("The database operation failed. Check the PostgreSQL connection and retry.", "Danger", "AlertIcon");
        }
        finally
        {
            _busy = false;
            FormPanel.IsEnabled = true;
            DirectoryPanel.IsEnabled = true;
        }
    }

    private void OnNewClick(object? sender, RoutedEventArgs e)
    {
        ClearForm();
        StatusBanner.IsVisible = false;
    }

    private void ClearForm()
    {
        _selectedId = null;
        DirectoryList.SelectedItem = null;
        FormTitle.Text = "Add Contractor";
        FormHint.Text = "ID is generated automatically.";
        IssuerInput.IsChecked = false;
        IssuerLimitPanel.IsVisible = false;
        NameInput.Text = CompanyInput.Text = EmailInput.Text = PhoneInput.Text = "";
        TaxInput.Text = AddressInput.Text = PostalInput.Text = CityInput.Text = CountryInput.Text = "";
        SaveButton.Content = "Save Contractor";
        DeleteButton.IsVisible = false;
        DeleteConfirmBar.IsVisible = false;
    }

    private void ShowMessage(string message, string kind, string iconKey)
    {
        StatusText.Text = message;
        StatusBanner.Background = FindBrush(kind + "SoftBrush");
        StatusBanner.BorderBrush = FindBrush(kind + "BorderBrush");
        StatusIcon.Foreground = FindBrush(kind + "Brush");

        if (Application.Current?.TryFindResource(iconKey, out var icon) == true && icon is StreamGeometry geometry)
            StatusIcon.Data = geometry;

        StatusBanner.IsVisible = true;
    }

    private static IBrush? FindBrush(string key) =>
        Application.Current?.TryFindResource(key, out var resource) == true && resource is IBrush brush ? brush : null;

    private void OnDismissStatusClick(object? sender, RoutedEventArgs e) => StatusBanner.IsVisible = false;

    private void OnBackClick(object? sender, RoutedEventArgs e)
    {
        if ((TopLevel.GetTopLevel(this) as Window)?.DataContext is MainWindowViewModel vm)
            vm.NavigateToContractors();
    }
}
