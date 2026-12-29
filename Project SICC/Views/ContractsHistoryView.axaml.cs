using Avalonia.Controls;
using Avalonia.Interactivity;
using Project_SICC.ViewModels;

namespace Project_SICC.Views;

public partial class ContractsHistoryView : UserControl
{
    public ContractsHistoryView()
    {
        InitializeComponent();
    }

    private void OnBackClick(object? sender, RoutedEventArgs e)
    {
        if ((TopLevel.GetTopLevel(this) as Window)?.DataContext is MainWindowViewModel vm)
        {
            vm.NavigateToContractors();
        }
    }
}
