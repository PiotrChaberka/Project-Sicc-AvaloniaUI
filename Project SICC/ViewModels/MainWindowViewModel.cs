using System;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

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

    public ObservableCollection<ListItemTemplate> Items { get; } = new()
    {
        new ListItemTemplate(typeof(HomePageViewModel), "Home", "HomeRegular"),
        new ListItemTemplate(typeof(ClientsPageViewModel), "Clients", "ClientsRegular"),
        new ListItemTemplate(typeof(ContractorsPageViewModel), "Contractors", "ContractorsIcon"),
        new ListItemTemplate(typeof(SpreadsheetExportViewModel), "Spreadsheet export", "SpreadsheetIcon"),
    };

    public MainWindowViewModel()
    {
        SelectedListItem = Items[0];
    }

    partial void OnSelectedListItemChanged(ListItemTemplate? value)
    {
        if (_isSyncingSelection || value is null) return;
        NavigateTo(value.ModelType, syncSidebar: false);
    }

    public void NavigateTo(Type viewModelType, bool syncSidebar = true)
    {
        var instance = Activator.CreateInstance(viewModelType);
        if (instance is not ViewModelBase vm) return;

        CurrentPage = vm;

        if (syncSidebar)
        {
            var match = Items.FirstOrDefault(i => i.ModelType == viewModelType);
            if (match is null && (
                viewModelType == typeof(ContractorDetailsViewModel) ||
                viewModelType == typeof(ContractsViewModel) ||
                viewModelType == typeof(ContractsHistoryViewModel) ||
                viewModelType == typeof(ProductsViewModel)))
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
    public StreamGeometry? ListItemIcon { get; }
}
