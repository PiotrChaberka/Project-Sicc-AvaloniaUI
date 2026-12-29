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

        public ClientsPageView()
        {
            InitializeComponent();

            EditPanel.IsVisible = false;
            DeleteConfirmBar.IsVisible = false;
            Add_Revenue.TextChanged += Add_Revenue_TextChanged;
            Edit_Revenue.TextChanged += Edit_Revenue_TextChanged;
        }

        private static bool TryParseDecimalFlexible(string? input, out decimal value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(input)) return false;

            var trimmed = input.Trim();
            if (decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
                return true;

            if (decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.GetCultureInfo("pl-PL"), out value))
                return true;

            return decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.CurrentCulture, out value);
        }

        private static string GetInitials(string name, string surname)
        {
            var a = string.IsNullOrWhiteSpace(name) ? "" : char.ToUpperInvariant(name.Trim()[0]).ToString();
            var b = string.IsNullOrWhiteSpace(surname) ? "" : char.ToUpperInvariant(surname.Trim()[0]).ToString();
            var initials = a + b;
            return string.IsNullOrEmpty(initials) ? "CL" : initials;
        }

        private void Add_Revenue_TextChanged(object? sender, TextChangedEventArgs e)
        {
            var raw = Add_Revenue.Text;
            if (string.IsNullOrWhiteSpace(raw))
            {
                Add_TaxPreview.Text = "$0.00";
                Add_TaxPreview.Foreground = FindBrush("TextSecondaryBrush");
                return;
            }

            if (TryParseDecimalFlexible(raw, out var revenue) && revenue >= 0)
            {
                var tax = Math.Round(revenue * 0.19m, 2);
                Add_TaxPreview.Text = $"${tax:F2}";
                Add_TaxPreview.Foreground = FindBrush("SuccessBrush");
            }
            else
            {
                Add_TaxPreview.Text = "Invalid";
                Add_TaxPreview.Foreground = FindBrush("DangerBrush");
            }
        }

        private void Edit_Revenue_TextChanged(object? sender, TextChangedEventArgs e)
        {
            UpdateEditTax();
        }

        private void UpdateEditTax()
        {
            if (TryParseDecimalFlexible(Edit_Revenue.Text, out var revenue) && revenue >= 0)
            {
                var tax = Math.Round(revenue * 0.19m, 2);
                Edit_Tax.Text = $"${tax:F2}";
                Edit_Tax.Foreground = FindBrush("SuccessBrush");
            }
            else
            {
                Edit_Tax.Text = "Invalid";
                Edit_Tax.Foreground = FindBrush("DangerBrush");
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
                string revenueStr = Add_Revenue.Text?.Trim() ?? "";

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(surname) ||
                    string.IsNullOrWhiteSpace(pesel) || string.IsNullOrWhiteSpace(address) ||
                    string.IsNullOrWhiteSpace(companyType))
                {
                    ShowMessage("Fill in all required fields.", MessageKind.Warning);
                    return;
                }

                if (!TryParseDecimalFlexible(revenueStr, out var revenue))
                {
                    ShowMessage("Revenue must be a valid number.", MessageKind.Warning);
                    return;
                }

                if (revenue < 0)
                {
                    ShowMessage("Revenue cannot be negative.", MessageKind.Warning);
                    return;
                }

                decimal tax = Math.Round(revenue * 0.19m, 2);

                using var db = new AppDbContext();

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

                    using var db = new AppDbContext();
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

                    using var db = new AppDbContext();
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
            Edit_Revenue.Text = Display_Revenue.Text?.TrimStart('$') ?? "";
            UpdateEditTax();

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

                using var db = new AppDbContext();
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
                string revenueStr = Edit_Revenue.Text?.Trim() ?? "";

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(surname) ||
                    string.IsNullOrWhiteSpace(pesel) || string.IsNullOrWhiteSpace(address) ||
                    string.IsNullOrWhiteSpace(companyType))
                {
                    ShowMessage("Fill in all required fields.", MessageKind.Warning);
                    return;
                }

                if (!TryParseDecimalFlexible(revenueStr, out var revenue) || revenue < 0)
                {
                    ShowMessage("Revenue must be a valid non-negative number.", MessageKind.Warning);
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
                client.Tax = Math.Round(revenue * 0.19m, 2);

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

                using var db = new AppDbContext();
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
            Add_TaxPreview.Text = "$0.00";
            Add_TaxPreview.Foreground = FindBrush("TextSecondaryBrush");
        }
    }
}
