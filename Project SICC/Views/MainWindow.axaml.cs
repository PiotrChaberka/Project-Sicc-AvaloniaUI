using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Project_SICC.ViewModels;

namespace Project_SICC.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        NavList.AddHandler(InputElement.PointerPressedEvent, OnNavListPointerPressed, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void OnNavListPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;

        var source = e.Source as Control;
        if (source?.DataContext is ListItemTemplate item &&
            vm.SelectedListItem == item &&
            vm.CurrentPage.GetType() != item.ModelType)
        {
            vm.NavigateTo(item.ModelType, syncSidebar: false);
        }
    }
}