using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Microsoft.EntityFrameworkCore;
using Project_SICC.Data;
using System;
using System.Globalization;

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
        private decimal _selectedRevenue, _selectedTax;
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
            UpdateTaxControls(true);
            UpdateTaxControls(false);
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
                revenue = CatalogRules.ParseMoney((adding ? Add_Revenue : Edit_Revenue).Text, "Revenue");
                var calculate = (adding ? Add_TaxMode : Edit_TaxMode).SelectedIndex == 0;
                tax = ClientTaxRules.Resolve(revenue, calculate,
                    (adding ? Add_TaxRate : Edit_TaxRate).Text,
                    (adding ? Add_TaxAmount : Edit_TaxAmount).Text);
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


        private async void OnAddClientClick(object? sender, RoutedEventArgs e)
        {
            AddClientButton.IsEnabled = false;
            AddClientButtonText.Text = "Saving...";
            try
            {
                string name = Add_Name.Text?.Trim() ?? "";
                string surname = Add_Surname.Text?.Trim() ?? "";
                string pesel = Add_PESEL.Text?.Trim() ?? "";
                string address = Add_Address.Text?.Trim() ?? "";
                string companyType = Add_CompanyType.Text?.Trim() ?? "";


                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(surname) ||
                    string.IsNullOrWhiteSpace(pesel) || string.IsNullOrWhiteSpace(address) ||
                    string.IsNullOrWhiteSpace(companyType))
                {
                    ShowMessage("Fill in all required fields.", MessageKind.Warning);
                    return;
                }

                if (!TryGetTax(true, out var revenue, out var tax, out var error))
                {
                    ShowMessage(error, MessageKind.Warning);
                    return;
                }

                using var db = _createContext();

                var existingClient = await db.Clients.FirstOrDefaultAsync(c => c.PESEL == pesel);
                if (existingClient != null)
                {
                    ShowMessage($"PESEL '{pesel}' already exists (ID #{existingClient.Id}).", MessageKind.Warning);
                    return;
                }

                var client = new Client
                {
                    Name = name,
                    Surname = surname,
                    PESEL = pesel,
                    Address = address,
                    CompanyType = companyType,
                    Revenue = revenue,
                    Tax = tax
                };

                db.Clients.Add(client);
                await db.SaveChangesAsync();

                ShowMessage($"Added {name} {surname} (ID #{client.Id}).", MessageKind.Success);
                ClearAddForm();
            }
            catch (Exception ex)
            {
                ShowMessage($"Could not add client: {ex.Message}", MessageKind.Error);
            }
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
            if (Search_Id is null || SearchMode_Id is null) return;

            bool byId = SearchMode_Id.IsChecked == true;
            Search_Id.Watermark = byId ? "Enter numeric Client ID" : "Enter 11-digit PESEL";
            Search_Id.MaxLength = byId ? 10 : 11;
            Search_Id.Text = "";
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
            SearchButton.IsEnabled = false;
            try
            {
                string searchInput = Search_Id.Text?.Trim() ?? "";
                bool searchById = SearchMode_Id.IsChecked == true;

                if (string.IsNullOrWhiteSpace(searchInput))
                {
                    ShowMessage(
                        searchById ? "Enter a Client ID to search." : "Enter a PESEL number to search.",
                        MessageKind.Warning);
                    return;
                }

                Client? client;
                string notFoundMessage;

                if (searchById)
                {
                    if (!int.TryParse(searchInput, NumberStyles.Integer, CultureInfo.InvariantCulture, out int searchId) || searchId <= 0)
                    {
                        ShowMessage("Client ID must be a positive whole number.", MessageKind.Warning);
                        return;
                    }

                    using var db = _createContext();
                    client = await db.Clients.FindAsync(searchId);
                    notFoundMessage = $"No client found with ID #{searchId}.";
                }
                else
                {
                    if (!System.Linq.Enumerable.All(searchInput, char.IsDigit))
                    {
                        ShowMessage("PESEL must contain digits only.", MessageKind.Warning);
                        return;
                    }

                    using var db = _createContext();
                    client = await db.Clients.FirstOrDefaultAsync(c => c.PESEL == searchInput);
                    notFoundMessage = $"No client found with PESEL '{searchInput}'.";
                }

                if (client != null)
                {
                    PopulateClientDisplay(client);
                    Search_EmptyState.IsVisible = false;
                    Search_ResultPanel.IsVisible = true;
                    EditPanel.IsVisible = false;
                    DeleteConfirmBar.IsVisible = false;
                    StatusBanner.IsVisible = false;
                }
                else
                {
                    Search_ResultPanel.IsVisible = false;
                    Search_EmptyState.IsVisible = true;
                    EditPanel.IsVisible = false;
                    DeleteConfirmBar.IsVisible = false;
                    _currentSelectedId = null;
                    ShowMessage(notFoundMessage, MessageKind.Warning);
                }
            }
            catch (Exception ex)
            {
                ShowMessage($"Search failed: {ex.Message}", MessageKind.Error);
                Search_ResultPanel.IsVisible = false;
                Search_EmptyState.IsVisible = true;
                EditPanel.IsVisible = false;
                DeleteConfirmBar.IsVisible = false;
                _currentSelectedId = null;
            }
            finally
            {
                SearchButton.IsEnabled = true;
            }
        }

        private void PopulateClientDisplay(Client client)
        {
            _currentSelectedId = client.Id;
            _selectedRevenue = client.Revenue;
            _selectedTax = client.Tax;

            Display_Initials.Text = GetInitials(client.Name, client.Surname);
            Display_FullName.Text = $"{client.Name} {client.Surname}";
            Display_CompanyTypeHeader.Text = client.CompanyType;
            Display_IdBadge.Text = $"#{client.Id}";

            Display_Id.Text = client.Id.ToString();
            Display_Name.Text = client.Name;
            Display_Surname.Text = client.Surname;
            Display_PESEL.Text = client.PESEL;
            Display_Address.Text = client.Address;
            Display_CompanyType.Text = client.CompanyType;
            Display_Revenue.Text = $"${client.Revenue:F2}";
            Display_Tax.Text = $"${client.Tax:F2}";
        }

        private void OnClearSearchClick(object? sender, RoutedEventArgs e)
        {
            _currentSelectedId = null;
            Search_Id.Text = "";
            Search_ResultPanel.IsVisible = false;
            Search_EmptyState.IsVisible = true;
            EditPanel.IsVisible = false;
            DeleteConfirmBar.IsVisible = false;
        }

        private void OnEditButtonClick(object? sender, RoutedEventArgs e)
        {
            if (!_currentSelectedId.HasValue) return;

            Edit_Id.Text = Display_Id.Text;
            Edit_Name.Text = Display_Name.Text;
            Edit_Surname.Text = Display_Surname.Text;
            Edit_PESEL.Text = Display_PESEL.Text;
            Edit_Address.Text = Display_Address.Text;
            Edit_CompanyType.Text = Display_CompanyType.Text;
            // Reopen in manual mode to preserve the stored tax amount, not the historic default.
            Edit_TaxMode.SelectedIndex = 1;
            Edit_TaxRate.Text = ClientTaxRules.DefaultRate.ToString(CultureInfo.InvariantCulture);
            Edit_Revenue.Text = _selectedRevenue.ToString(CultureInfo.InvariantCulture);
            Edit_TaxAmount.Text = _selectedTax.ToString(CultureInfo.InvariantCulture);
            UpdateTaxControls(false);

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

                using var db = _createContext();
                var client = await db.Clients.FindAsync(_currentSelectedId.Value);

                if (client == null)
                {
                    ShowMessage("Client not found.", MessageKind.Error);
                    return;
                }

                string name = Edit_Name.Text?.Trim() ?? "";
                string surname = Edit_Surname.Text?.Trim() ?? "";
                string pesel = Edit_PESEL.Text?.Trim() ?? "";
                string address = Edit_Address.Text?.Trim() ?? "";
                string companyType = Edit_CompanyType.Text?.Trim() ?? "";


                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(surname) ||
                    string.IsNullOrWhiteSpace(pesel) || string.IsNullOrWhiteSpace(address) ||
                    string.IsNullOrWhiteSpace(companyType))
                {
                    ShowMessage("Fill in all required fields.", MessageKind.Warning);
                    return;
                }

                if (!TryGetTax(false, out var revenue, out var tax, out var error))
                {
                    ShowMessage(error, MessageKind.Warning);
                    return;
                }

                if (client.PESEL != pesel)
                {
                    var existingClient = await db.Clients.FirstOrDefaultAsync(c => c.PESEL == pesel && c.Id != _currentSelectedId.Value);
                    if (existingClient != null)
                    {
                        ShowMessage($"PESEL '{pesel}' already belongs to ID #{existingClient.Id}.", MessageKind.Warning);
                        return;
                    }
                }

                client.Name = name;
                client.Surname = surname;
                client.PESEL = pesel;
                client.Address = address;
                client.CompanyType = companyType;
                client.Revenue = revenue;
                client.Tax = tax;

                await db.SaveChangesAsync();

                PopulateClientDisplay(client);
                EditPanel.IsVisible = false;
                DeleteConfirmBar.IsVisible = false;
                ShowMessage($"Updated {client.Name} {client.Surname} (ID #{client.Id}).", MessageKind.Success);
            }
            catch (Exception ex)
            {
                ShowMessage($"Update failed: {ex.Message}", MessageKind.Error);
            }
            finally
            {
                SaveClientButton.IsEnabled = true;
            }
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
                    db.Clients.Remove(client);
                    await db.SaveChangesAsync();

                    ShowMessage($"Deleted {client.Name} {client.Surname} (ID #{client.Id}).", MessageKind.Success);

                    _currentSelectedId = null;
                    Search_ResultPanel.IsVisible = false;
                    Search_EmptyState.IsVisible = true;
                    EditPanel.IsVisible = false;
                    DeleteConfirmBar.IsVisible = false;
                    Search_Id.Text = "";
                }
                else
                {
                    ShowMessage("Client not found.", MessageKind.Error);
                }
            }
            catch (Exception ex)
            {
                ShowMessage($"Delete failed: {ex.Message}", MessageKind.Error);
            }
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
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{kind}] {message}");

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
            Add_Name.Text = "";
            Add_Surname.Text = "";
            Add_PESEL.Text = "";
            Add_Address.Text = "";
            Add_CompanyType.Text = "";
            Add_Revenue.Text = "";
            Add_TaxMode.SelectedIndex = 0;
            Add_TaxRate.Text = ClientTaxRules.DefaultRate.ToString(CultureInfo.InvariantCulture);
            Add_TaxAmount.Text = "";
            UpdateTaxControls(true);
        }
    }
}
