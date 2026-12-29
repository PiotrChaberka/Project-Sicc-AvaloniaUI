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

        private void OnProductsClick(object? sender, RoutedEventArgs e)
        {
            NavigateTo(typeof(ProductsViewModel));
        }
    }
}
