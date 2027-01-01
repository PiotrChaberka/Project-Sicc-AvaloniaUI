using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Microsoft.EntityFrameworkCore;
using Project_SICC.Data;
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;

namespace Project_SICC.Views
{
    public partial class ClientsPageView : UserControl
    {
        private enum MessageKind
        {
            Info,
            Success,
            Warning,
            Error
        }

        private int? _currentSelectedId = null;
        private Client? _selectedClient;
        private readonly Func<AppDbContext> _createContext;

        public ClientsPageView() : this(() => new AppDbContext()) { }

        internal ClientsPageView(Func<AppDbContext> createContext)
        {
            _createContext = createContext;
            InitializeComponent();

            EditPanel.IsVisible = false;
            DeleteConfirmBar.IsVisible = false;
            Add_Revenue.TextChanged += (_, _) => UpdateTaxControls(true);
            Add_TaxRate.TextChanged += (_, _) => UpdateTaxControls(true);
            Add_TaxAmount.TextChanged += (_, _) => UpdateTaxControls(true);
            Add_TaxMode.SelectionChanged += (_, _) => UpdateTaxControls(true);
            Edit_Revenue.TextChanged += (_, _) => UpdateTaxControls(false);
            Edit_TaxRate.TextChanged += (_, _) => UpdateTaxControls(false);
            Edit_TaxAmount.TextChanged += (_, _) => UpdateTaxControls(false);
            Edit_TaxMode.SelectionChanged += (_, _) => UpdateTaxControls(false);
            Add_IsBusiness.IsCheckedChanged += (_, _) => UpdateIdentityControls(true);
            Edit_IsBusiness.IsCheckedChanged += (_, _) => UpdateIdentityControls(false);
            UpdateIdentityControls(true);
            UpdateIdentityControls(false);
        }

        private static string GetInitials(string name, string surname)
        {
            var a = string.IsNullOrWhiteSpace(name) ? "" : char.ToUpperInvariant(name.Trim()[0]).ToString();
            var b = string.IsNullOrWhiteSpace(surname) ? "" : char.ToUpperInvariant(surname.Trim()[0]).ToString();
            var initials = a + b;
            return string.IsNullOrEmpty(initials) ? "CL" : initials;
        }

        private bool TryGetTax(bool adding, out decimal revenue, out decimal tax, out string error)
        {
            revenue = tax = 0;
            error = "";
            try
            {
                bool business = (adding ? Add_IsBusiness : Edit_IsBusiness).IsChecked == true;
                string? revenueText = (adding ? Add_Revenue : Edit_Revenue).Text;
                revenue = CatalogRules.ParseMoney(business && string.IsNullOrWhiteSpace(revenueText) ? "0" : revenueText, "Revenue");
                var calculate = (adding ? Add_TaxMode : Edit_TaxMode).SelectedIndex == 0;
                string? amountText = (adding ? Add_TaxAmount : Edit_TaxAmount).Text;
                tax = ClientTaxRules.Resolve(revenue, calculate,
                    (adding ? Add_TaxRate : Edit_TaxRate).Text,
                    business && string.IsNullOrWhiteSpace(amountText) ? "0" : amountText);
                return true;
            }
            catch (CatalogValidationException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private void UpdateTaxControls(bool adding)
        {
            var revenueBox = adding ? Add_Revenue : Edit_Revenue;
            var mode = adding ? Add_TaxMode : Edit_TaxMode;
            var ratePanel = adding ? Add_RatePanel : Edit_RatePanel;
            var amount = adding ? Add_TaxAmount : Edit_TaxAmount;
            var hint = adding ? Add_TaxHint : Edit_TaxHint;
            bool calculate = mode.SelectedIndex == 0;
            ratePanel.IsVisible = calculate;
            amount.IsReadOnly = calculate;

            bool valid = TryGetTax(adding, out _, out var tax, out var error);
            if (calculate)
            {
                string output = valid ? tax.ToString("0.00", CultureInfo.InvariantCulture) : "";
                if (amount.Text != output) amount.Text = output;
            }
            if (valid)
            {
                hint.Text = calculate ? "Estimated amount from your rate. This is not a statutory tax calculation."
                    : "Custom amount will be saved as entered. Changing revenue does not replace it.";
                hint.Foreground = FindBrush("TextSecondaryBrush");
            }
            else if (string.IsNullOrWhiteSpace(revenueBox.Text) || !calculate && string.IsNullOrWhiteSpace(amount.Text))
            {
                hint.Text = calculate ? "Enter revenue and your tax rate to calculate an estimate."
                    : "Enter revenue and the exact tax amount (zero is allowed).";
                hint.Foreground = FindBrush("TextSecondaryBrush");
            }
            else
            {
                hint.Text = error;
                hint.Foreground = FindBrush("WarningBrush");
            }
        }


        private bool TryReadClient(bool adding, out Client? client, out string error)
        {
            client = null;
            if (!TryGetTax(adding, out var revenue, out var tax, out error)) return false;
            var input = new Client
            {
                IsBusiness = (adding ? Add_IsBusiness : Edit_IsBusiness).IsChecked == true,
                Name = (adding ? Add_Name : Edit_Name).Text ?? "",
                Surname = (adding ? Add_Surname : Edit_Surname).Text ?? "",
                PESEL = (adding ? Add_PESEL : Edit_PESEL).Text ?? "",
                CompanyName = (adding ? Add_CompanyName : Edit_CompanyName).Text,
                TaxIdentifier = (adding ? Add_TaxIdentifier : Edit_TaxIdentifier).Text,
                Address = (adding ? Add_Address : Edit_Address).Text ?? "",
                BillingAddress = (adding ? Add_BillingAddress : Edit_BillingAddress).Text,
                Email = (adding ? Add_Email : Edit_Email).Text,
                PhoneNumber = (adding ? Add_Phone : Edit_Phone).Text,
                CompanyType = (adding ? Add_CompanyType : Edit_CompanyType).Text ?? "",
                Revenue = revenue, Tax = tax
            };
            try
            {
                ClientIdentityRules.NormalizeAndValidate(input);
                client = input;
                return true;
            }
            catch (CatalogValidationException ex) { error = ex.Message; return false; }
        }

        private void UpdateIdentityControls(bool adding)
        {
            bool business = (adding ? Add_IsBusiness : Edit_IsBusiness).IsChecked == true;
            (adding ? (Control)Add_PersonFields : Edit_PersonFields).IsVisible = true;
            (adding ? Add_PeselPanel : Edit_PeselPanel).IsVisible = !business;
            (adding ? Add_NameLabel : Edit_NameLabel).Text = business ? "Contact first name (optional)" : "First Name *";
            (adding ? Add_SurnameLabel : Edit_SurnameLabel).Text = business ? "Contact last name (optional)" : "Last Name *";
            (adding ? Add_AddressLabel : Edit_AddressLabel).Text = business ? "Company address *" : "Address *";
            (adding ? (Control)Add_BusinessFields : Edit_BusinessFields).IsVisible = business;
            (adding ? Add_CompanyTypeLabel : Edit_CompanyTypeLabel).Text = business ? "Company Type (optional)" : "Company Type *";
            (adding ? Add_RevenueLabel : Edit_RevenueLabel).Text = business ? "Yearly Revenue (USD, optional)" : "Yearly Revenue (USD) *";
            (adding ? Add_TaxLabel : Edit_TaxLabel).Text = business ? "Tax amount (USD, optional)" : "Tax amount (USD) *";
            UpdateTaxControls(adding);
        }

        private async void OnAddClientClick(object? sender, RoutedEventArgs e)
        {
            AddClientButton.IsEnabled = false;
            AddClientButtonText.Text = "Saving...";
            try
            {
                if (!TryReadClient(true, out var client, out var error) || client is null)
                {
                    ShowMessage(error, MessageKind.Warning);
                    return;
                }
                using var db = _createContext();
                await ClientIdentityRules.EnsureUniqueAsync(db, client);
                db.Clients.Add(client);
                await db.SaveChangesAsync();
                ShowMessage($"Added {client.DisplayName} (ID #{client.Id}).", MessageKind.Success);
                ClearAddForm();
            }
            catch (CatalogValidationException ex) { ShowMessage(ex.Message, MessageKind.Warning); }
            catch { ShowMessage("Could not add client. Check the PostgreSQL connection and retry.", MessageKind.Error); }
            finally
            {
                AddClientButton.IsEnabled = true;
                AddClientButtonText.Text = "Add Client";
            }
        }

        private void OnClearAddFormClick(object? sender, RoutedEventArgs e)
        {
            ClearAddForm();
            StatusBanner.IsVisible = false;
        }

        private void OnSearchModeChanged(object? sender, RoutedEventArgs e)
        {
            if (Search_Id is null || SearchMode_Id is null || SearchMode_Business is null) return;
            bool byId = SearchMode_Id.IsChecked == true;
            bool byBusiness = SearchMode_Business.IsChecked == true;
            Search_Id.Watermark = byId ? "Enter numeric Client ID" : byBusiness ? "Enter NIP or company name" : "Enter 11-digit PESEL";
            Search_Id.MaxLength = byId ? 10 : byBusiness ? 200 : 11;
            Search_Id.Text = "";
            if (Search_AmbiguousPanel is not null) ClearSearchResults();
        }

        private void OnSearchKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                OnSearchClientClick(sender, e);
            }
        }

        private async void OnSearchClientClick(object? sender, RoutedEventArgs e)
        {
            SearchButton.IsEnabled = Search_Id.IsEnabled = false;
            SearchMode_Id.IsEnabled = SearchMode_Pesel.IsEnabled = SearchMode_Business.IsEnabled = false;
            try
            {
                string query = Search_Id.Text?.Trim() ?? "";
                bool byId = SearchMode_Id.IsChecked == true;
                bool byBusiness = SearchMode_Business.IsChecked == true;
                ClearSearchResults();
                if (query.Length == 0)
                {
                    ShowMessage(byId ? "Enter a Client ID to search." : byBusiness ? "Enter a NIP or company name." : "Enter a PESEL number to search.", MessageKind.Warning);
                    return;
                }
                using var db = _createContext();
                List<Client> matches;
                if (byId)
                {
                    if (!int.TryParse(query, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || id <= 0)
                    {
                        ShowMessage("Client ID must be a positive whole number.", MessageKind.Warning);
                        return;
                    }
                    var result = await db.Clients.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
                    matches = result is null ? new List<Client>() : new List<Client> { result };
                }
                else if (byBusiness) matches = await ClientIdentityRules.SearchBusinessAsync(db, query);
                else
                {
                    if (!query.All(char.IsDigit))
                    {
                        ShowMessage("PESEL must contain digits only.", MessageKind.Warning);
                        return;
                    }
                    matches = await db.Clients.AsNoTracking().Where(c => !c.IsBusiness && c.PESEL == query)
                        .OrderBy(c => c.Id).Take(ClientIdentityRules.MaximumBusinessMatches + 1).ToListAsync();
                }
                if (matches.Count == 1) SelectSearchResult(matches[0]);
                else if (matches.Count > 1)
                {
                    Search_Matches.ItemsSource = matches.Take(ClientIdentityRules.MaximumBusinessMatches).ToList();
                    Search_AmbiguousText.Text = matches.Count > ClientIdentityRules.MaximumBusinessMatches
                        ? "More than 50 matches. Refine the name, enter NIP or choose a displayed Client ID."
                        : "Multiple clients match. Select the correct name and Client ID.";
                    Search_AmbiguousPanel.IsVisible = true;
                    Search_EmptyState.IsVisible = false;
                    StatusBanner.IsVisible = false;
                }
                else ShowMessage("No client matches this search.", MessageKind.Warning);
            }
            catch
            {
                ClearSearchResults();
                ShowMessage("Search failed. Check the PostgreSQL connection and retry.", MessageKind.Error);
            }
            finally
            {
                SearchButton.IsEnabled = Search_Id.IsEnabled = true;
                SearchMode_Id.IsEnabled = SearchMode_Pesel.IsEnabled = SearchMode_Business.IsEnabled = true;
            }
        }

        private void OnSearchMatchSelected(object? sender, SelectionChangedEventArgs e)
        {
            if (Search_Matches.SelectedItem is Client client) SelectSearchResult(client);
        }

        private void SelectSearchResult(Client client)
        {
            PopulateClientDisplay(client);
            Search_AmbiguousPanel.IsVisible = false;
            Search_EmptyState.IsVisible = false;
            Search_ResultPanel.IsVisible = true;
            EditPanel.IsVisible = false;
            DeleteConfirmBar.IsVisible = false;
            StatusBanner.IsVisible = false;
        }

        private void ClearSearchResults()
        {
            _currentSelectedId = null;
            _selectedClient = null;
            Search_Matches.ItemsSource = null;
            Search_AmbiguousPanel.IsVisible = false;
            Search_ResultPanel.IsVisible = false;
            Search_EmptyState.IsVisible = true;
            EditPanel.IsVisible = false;
            DeleteConfirmBar.IsVisible = false;
        }

        private void PopulateClientDisplay(Client client)
        {
            _currentSelectedId = client.Id;
            _selectedClient = client;

            Display_Initials.Text = client.IsBusiness ? GetInitials(client.CompanyName ?? "", "") : GetInitials(client.Name, client.Surname);
            Display_FullName.Text = client.DisplayName;
            Display_CompanyTypeHeader.Text = (client.IsBusiness ? "Business client" : "Individual client") +
                (string.IsNullOrWhiteSpace(client.CompanyType) ? "" : $" · {client.CompanyType}");
            Display_IdBadge.Text = $"#{client.Id}";
            Display_Id.Text = client.Id.ToString();
            Display_NameLabel.Text = client.IsBusiness ? "Company name" : "First Name";
            Display_Name.Text = client.IsBusiness ? client.CompanyName ?? "" : client.Name;
            Display_SurnameLabel.IsVisible = Display_Surname.IsVisible = !client.IsBusiness;
            Display_Surname.Text = client.Surname;
            Display_IdentifierLabel.Text = client.IsBusiness ? "NIP / Tax ID" : "PESEL";
            Display_PESEL.Text = client.IsBusiness ? client.TaxIdentifier ?? "Not provided" : client.PESEL;
            Display_Address.Text = client.Address;
            Display_ContactLabel.IsVisible = Display_ContactName.IsVisible = client.IsBusiness;
            Display_ContactName.Text = string.IsNullOrWhiteSpace(client.ContactName) ? "Not provided" : client.ContactName;
            Display_Email.Text = client.Email ?? "Not provided";
            Display_Phone.Text = client.PhoneNumber ?? "Not provided";
            Display_BillingAddress.Text = client.BillingAddress ?? "Same as address";
            Display_CompanyType.Text = string.IsNullOrWhiteSpace(client.CompanyType) ? "Not provided" : client.CompanyType;
            Display_Revenue.Text = "$" + client.Revenue.ToString("F2");
            Display_Tax.Text = "$" + client.Tax.ToString("F2");
        }

        private void OnClearSearchClick(object? sender, RoutedEventArgs e)
        {
            Search_Id.Text = "";
            ClearSearchResults();
            StatusBanner.IsVisible = false;
        }

        private void OnEditButtonClick(object? sender, RoutedEventArgs e)
        {
            if (_selectedClient is not Client client) return;
            Edit_Id.Text = client.Id.ToString();
            Edit_IsBusiness.IsChecked = client.IsBusiness;
            Edit_Name.Text = client.Name;
            Edit_Surname.Text = client.Surname;
            Edit_PESEL.Text = client.PESEL;
            Edit_CompanyName.Text = client.CompanyName ?? "";
            Edit_TaxIdentifier.Text = client.TaxIdentifier ?? "";
            Edit_Address.Text = client.Address;
            Edit_BillingAddress.Text = client.BillingAddress ?? "";
            Edit_Email.Text = client.Email ?? "";
            Edit_Phone.Text = client.PhoneNumber ?? "";
            Edit_CompanyType.Text = client.CompanyType;
            Edit_TaxMode.SelectedIndex = 1;
            Edit_TaxRate.Text = ClientTaxRules.DefaultRate.ToString(CultureInfo.InvariantCulture);
            Edit_Revenue.Text = client.Revenue.ToString(CultureInfo.InvariantCulture);
            Edit_TaxAmount.Text = client.Tax.ToString(CultureInfo.InvariantCulture);
            UpdateIdentityControls(false);
            DeleteConfirmBar.IsVisible = false;
            EditPanel.IsVisible = true;
        }

        private async void OnSaveClientClick(object? sender, RoutedEventArgs e)
        {
            SaveClientButton.IsEnabled = false;
            try
            {
                if (!_currentSelectedId.HasValue)
                {
                    ShowMessage("No client selected.", MessageKind.Warning);
                    return;
                }
                if (!TryReadClient(false, out var input, out var error) || input is null)
                {
                    ShowMessage(error, MessageKind.Warning);
                    return;
                }
                using var db = _createContext();
                var client = await db.Clients.FindAsync(_currentSelectedId.Value);
                if (client is null)
                {
                    ShowMessage("Client not found.", MessageKind.Error);
                    return;
                }
                await ClientIdentityRules.EnsureUniqueAsync(db, input, client.Id);
                client.IsBusiness = input.IsBusiness;
                client.CompanyName = input.CompanyName;
                client.TaxIdentifier = input.TaxIdentifier;
                client.Name = input.Name;
                client.Surname = input.Surname;
                client.PESEL = input.PESEL;
                client.Address = input.Address;
                client.BillingAddress = input.BillingAddress;
                client.Email = input.Email;
                client.PhoneNumber = input.PhoneNumber;
                client.CompanyType = input.CompanyType;
                client.Revenue = input.Revenue;
                client.Tax = input.Tax;
                await db.SaveChangesAsync();
                PopulateClientDisplay(client);
                EditPanel.IsVisible = false;
                DeleteConfirmBar.IsVisible = false;
                ShowMessage($"Updated {client.DisplayName} (ID #{client.Id}).", MessageKind.Success);
            }
            catch (CatalogValidationException ex) { ShowMessage(ex.Message, MessageKind.Warning); }
            catch { ShowMessage("Update failed. Check the PostgreSQL connection and retry.", MessageKind.Error); }
            finally { SaveClientButton.IsEnabled = true; }
        }

        private void OnDeleteClientClick(object? sender, RoutedEventArgs e)
        {
            if (!_currentSelectedId.HasValue)
            {
                ShowMessage("No client selected.", MessageKind.Warning);
                return;
            }

            DeleteConfirmBar.IsVisible = true;
        }

        private void OnCancelDeleteClick(object? sender, RoutedEventArgs e)
        {
            DeleteConfirmBar.IsVisible = false;
        }

        private async void OnConfirmDeleteClientClick(object? sender, RoutedEventArgs e)
        {
            ConfirmDeleteButton.IsEnabled = false;
            try
            {
                if (!_currentSelectedId.HasValue)
                {
                    ShowMessage("No client selected.", MessageKind.Warning);
                    return;
                }

                using var db = _createContext();
                var client = await db.Clients.FindAsync(_currentSelectedId.Value);

                if (client != null)
                {
                    if (await db.SimplifiedSales.AnyAsync(s => s.BuyerClientId == client.Id))
                    {
                        ShowMessage("This client has linked sales records and cannot be deleted.", MessageKind.Warning);
                        return;
                    }
                    if (await db.Invoices.AnyAsync(x => x.BuyerClientId == client.Id))
                    {
                        ShowMessage("This client has linked invoices and cannot be deleted.", MessageKind.Warning);
                        return;
                    }
                    db.Clients.Remove(client);
                    await db.SaveChangesAsync();

                    ShowMessage($"Deleted {client.DisplayName} (ID #{client.Id}).", MessageKind.Success);

                    ClearSearchResults();
                    Search_Id.Text = "";
                }
                else
                {
                    ShowMessage("Client not found.", MessageKind.Error);
                }
            }
            catch { ShowMessage("Delete failed. The client may be linked to other records.", MessageKind.Error); }
            finally
            {
                ConfirmDeleteButton.IsEnabled = true;
            }
        }

        private void OnCancelEditClick(object? sender, RoutedEventArgs e)
        {
            DeleteConfirmBar.IsVisible = false;
            EditPanel.IsVisible = false;
        }

        private void OnDismissStatusClick(object? sender, RoutedEventArgs e)
        {
            StatusBanner.IsVisible = false;
        }

        private void ShowMessage(string message, MessageKind kind)
        {

            StatusText.Text = message;
            StatusTime.Text = DateTime.Now.ToString("HH:mm:ss");

            var (bgKey, borderKey, fgKey, iconKey) = kind switch
            {
                MessageKind.Success => ("SuccessSoftBrush", "SuccessBorderBrush", "SuccessBrush", "CheckIcon"),
                MessageKind.Warning => ("WarningSoftBrush", "WarningBorderBrush", "WarningBrush", "AlertIcon"),
                MessageKind.Error => ("DangerSoftBrush", "DangerBorderBrush", "DangerBrush", "AlertIcon"),
                _ => ("BgElevatedBrush", "BorderStrongBrush", "TextSecondaryBrush", "InfoIcon")
            };

            StatusBanner.Background = FindBrush(bgKey);
            StatusBanner.BorderBrush = FindBrush(borderKey);
            StatusIcon.Foreground = FindBrush(fgKey);

            if (Application.Current?.TryFindResource(iconKey, out var iconRes) == true &&
                iconRes is StreamGeometry geometry)
            {
                StatusIcon.Data = geometry;
            }

            StatusBanner.IsVisible = true;
        }

        private static IBrush? FindBrush(string key)
        {
            if (Application.Current?.TryFindResource(key, out var res) == true && res is IBrush brush)
            {
                return brush;
            }
            return null;
        }

        private void ClearAddForm()
        {
            Add_IsBusiness.IsChecked = false;
            Add_CompanyName.Text = Add_TaxIdentifier.Text = "";
            Add_Name.Text = "";
            Add_Surname.Text = "";
            Add_PESEL.Text = "";
            Add_Address.Text = "";
            Add_BillingAddress.Text = Add_Email.Text = Add_Phone.Text = "";
            Add_CompanyType.Text = "";
            Add_Revenue.Text = "";
            Add_TaxMode.SelectedIndex = 0;
            Add_TaxRate.Text = ClientTaxRules.DefaultRate.ToString(CultureInfo.InvariantCulture);
            Add_TaxAmount.Text = "";
            UpdateIdentityControls(true);
        }
    }
}
