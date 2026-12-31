using Avalonia.Controls;
using Avalonia.Interactivity;
using Project_SICC.ViewModels;

namespace Project_SICC.Views;

public partial class HomePageView : UserControl
{
    public HomePageView()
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

    private MainWindowViewModel? GetMainViewModel()
    {
        return (TopLevel.GetTopLevel(this) as Window)?.DataContext as MainWindowViewModel;
    }

    private void OnOpenClientsClick(object? sender, RoutedEventArgs e)
    {
        GetMainViewModel()?.NavigateToClients();
    }

    private void OnOpenContractorsClick(object? sender, RoutedEventArgs e)
    {
        GetMainViewModel()?.NavigateToContractors();
    }
    private void OnOpenSpreadsheetClick(object? sender, RoutedEventArgs e)
    {
        GetMainViewModel()?.NavigateToSpreadsheetExport();
    }
    private void OnOpenSimplifiedRecordsClick(object? sender, RoutedEventArgs e)
    {
        GetMainViewModel()?.NavigateToSimplifiedRecords();
    }
}
