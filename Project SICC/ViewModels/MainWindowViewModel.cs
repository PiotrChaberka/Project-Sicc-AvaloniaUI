using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Project_SICC.Services;

namespace Project_SICC.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    [ObservableProperty]
    private bool _isPaneOpen = true;

    [ObservableProperty]
    private ViewModelBase _currentPage = new HomePageViewModel();

    [ObservableProperty]
    private ListItemTemplate? _selectedListItem;

    private bool _isSyncingSelection;
    private readonly NavigationPreferencesStore _preferences;
    private bool _showUnregisteredActivityTools;
    private string? _preferencesWarning;

    public ObservableCollection<ListItemTemplate> Items { get; } = new()
    {
        new ListItemTemplate(typeof(HomePageViewModel), "Home", "HomeRegular"),
        new ListItemTemplate(typeof(ClientsPageViewModel), "Clients", "ClientsRegular"),
        new ListItemTemplate(typeof(ContractorsPageViewModel), "Contractors", "ContractorsIcon"),
        new ListItemTemplate(typeof(SpreadsheetExportViewModel), "Spreadsheet export", "SpreadsheetIcon"),
        new ListItemTemplate(typeof(SettingsPageViewModel), "Settings", "SettingsIcon"),
    };

    public bool ShowUnregisteredActivityTools => _showUnregisteredActivityTools;

    public MainWindowViewModel() : this(new NavigationPreferencesStore()) { }

    internal MainWindowViewModel(NavigationPreferencesStore preferences)
    {
        _preferences = preferences;
        (_showUnregisteredActivityTools, _preferencesWarning) = _preferences.Load();
        UpdateOptionalModuleNavigation();
        SelectedListItem = Items[0];
    }

    partial void OnSelectedListItemChanged(ListItemTemplate? value)
    {
        if (_isSyncingSelection || value is null) return;
        NavigateTo(value.ModelType, syncSidebar: false);
    }

    internal string? TrySetUnregisteredActivityToolsVisibility(bool visibility)
    {
        if (!_preferences.TrySave(visibility, out var error))
            return error;

        // Only change the live UI after the preference has been safely persisted.
        _preferencesWarning = null;
        _showUnregisteredActivityTools = visibility;
        OnPropertyChanged(nameof(ShowUnregisteredActivityTools));

        if (!visibility && CurrentPage is SimplifiedRecordsPageViewModel)
            NavigateToHome();
        else if (CurrentPage is HomePageViewModel home)
            home.ShowUnregisteredActivityTools = visibility;

        UpdateOptionalModuleNavigation();
        return null;
    }

    private void UpdateOptionalModuleNavigation()
    {
        var item = Items.FirstOrDefault(x => x.ModelType == typeof(SimplifiedRecordsPageViewModel));
        if (ShowUnregisteredActivityTools && item is null)
        {
            var settings = Items.First(x => x.ModelType == typeof(SettingsPageViewModel));
            Items.Insert(Items.IndexOf(settings),
                new ListItemTemplate(typeof(SimplifiedRecordsPageViewModel), "Simplified records", "DocumentIcon"));
        }
        else if (!ShowUnregisteredActivityTools && item is not null)
        {
            Items.Remove(item);
        }
    }

    public void NavigateTo(Type viewModelType, bool syncSidebar = true)
    {
        // Reject direct/stale navigation to a hidden optional module as well as hiding its link.
        if (viewModelType == typeof(SimplifiedRecordsPageViewModel) && !ShowUnregisteredActivityTools)
        {
            viewModelType = typeof(HomePageViewModel);
            syncSidebar = true;
        }

        object? instance = viewModelType == typeof(SettingsPageViewModel)
            ? new SettingsPageViewModel(ShowUnregisteredActivityTools, _preferencesWarning, TrySetUnregisteredActivityToolsVisibility)
            : viewModelType == typeof(HomePageViewModel)
                ? new HomePageViewModel { ShowUnregisteredActivityTools = ShowUnregisteredActivityTools }
                : Activator.CreateInstance(viewModelType);

        if (instance is not ViewModelBase vm) return;

        CurrentPage = vm;

        if (syncSidebar)
        {
            var match = Items.FirstOrDefault(i => i.ModelType == viewModelType);
            if (match is null && (
                viewModelType == typeof(ContractorDetailsViewModel) ||
                viewModelType == typeof(ContractsViewModel) ||
                viewModelType == typeof(ContractsHistoryViewModel) ||
                viewModelType == typeof(ProductsViewModel) ||
                viewModelType == typeof(InvoicesViewModel)))
            {
                match = Items.FirstOrDefault(i => i.ModelType == typeof(ContractorsPageViewModel));
            }

            if (match is not null)
            {
                _isSyncingSelection = true;
                try
                {
                    SelectedListItem = match;
                }
                finally
                {
                    _isSyncingSelection = false;
                }
            }
        }
    }

    [RelayCommand]
    public void TriggerPane()
    {
        IsPaneOpen = !IsPaneOpen;
    }

    [RelayCommand]
    public void NavigateToHome() => NavigateTo(typeof(HomePageViewModel));

    [RelayCommand]
    public void NavigateToClients() => NavigateTo(typeof(ClientsPageViewModel));

    [RelayCommand]
    public void NavigateToContractors() => NavigateTo(typeof(ContractorsPageViewModel));

    [RelayCommand]
    public void NavigateToSpreadsheetExport() => NavigateTo(typeof(SpreadsheetExportViewModel));

    [RelayCommand]
    public void NavigateToSimplifiedRecords() => NavigateTo(typeof(SimplifiedRecordsPageViewModel));

    [RelayCommand]
    public void NavigateToSettings() => NavigateTo(typeof(SettingsPageViewModel));
}

public class ListItemTemplate
{
    public ListItemTemplate(Type type, string iconKey)
        : this(type, type.Name.Replace("PageViewModel", ""), iconKey)
    {
    }

    public ListItemTemplate(Type type, string label, string iconKey)
    {
        ModelType = type;
        Label = label;
        Application.Current!.TryFindResource(iconKey, out var res);
        ListItemIcon = res as StreamGeometry;
    }

    public string Label { get; }
    public Type ModelType { get; }
    public bool IsPlanned => false;
    public string Tooltip => IsPlanned ? Label + " (planned)" : Label;
    public StreamGeometry? ListItemIcon { get; }
}
