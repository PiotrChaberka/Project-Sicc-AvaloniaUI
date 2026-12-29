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
}
