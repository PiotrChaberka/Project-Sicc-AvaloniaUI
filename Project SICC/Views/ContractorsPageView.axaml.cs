using Avalonia.Controls;
using Avalonia.Interactivity;
using Project_SICC.ViewModels;
using System;

namespace Project_SICC.Views
{
    public partial class ContractorsPageView : UserControl
    {
        public ContractorsPageView()
        {
            InitializeComponent();
        }
        private async void OnLoaded(object? sender, RoutedEventArgs e)
        {
            if (Design.IsDesignMode) return;
            ModuleUi.Status(ContractorsDbIndicator, ContractorsDbStatus, "Checking...", "Warning");
            int count = await Project_SICC.Data.ContractorModuleStatus.CountConnectedAsync();
            int total = Project_SICC.Data.ContractorModuleStatus.Total;
            ModuleUi.Status(ContractorsDbIndicator, ContractorsDbStatus, $"{count}/{total} connected",
                count == total ? "Success" : count == 0 ? "Danger" : "Warning");
        }

        private void NavigateTo(Type viewModelType)
        {
            if ((TopLevel.GetTopLevel(this) as Window)?.DataContext is MainWindowViewModel vm)
            {
                vm.NavigateTo(viewModelType);
            }
        }

        private void OnContractorDetailsClick(object? sender, RoutedEventArgs e)
        {
            NavigateTo(typeof(ContractorDetailsViewModel));
        }

        private void OnContractsClick(object? sender, RoutedEventArgs e)
        {
            NavigateTo(typeof(ContractsViewModel));
        }

        private void OnContractsHistoryClick(object? sender, RoutedEventArgs e)
        {
            NavigateTo(typeof(ContractsHistoryViewModel));
        }

        private void OnInvoicesClick(object? sender, RoutedEventArgs e)
        {
            NavigateTo(typeof(InvoicesViewModel));
        }

        private void OnProductsClick(object? sender, RoutedEventArgs e)
        {
            NavigateTo(typeof(ProductsViewModel));
        }
    }
}
