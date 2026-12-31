using CommunityToolkit.Mvvm.ComponentModel;
using Project_SICC.Services;

namespace Project_SICC.ViewModels;

public partial class HomePageViewModel : ViewModelBase
{
    [ObservableProperty]
    private bool _showUnregisteredActivityTools = NavigationPreferencesStore.DefaultVisibility;
}
