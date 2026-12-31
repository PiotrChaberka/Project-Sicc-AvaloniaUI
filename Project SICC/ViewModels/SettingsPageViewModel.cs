using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Project_SICC.ViewModels;

public partial class SettingsPageViewModel : ViewModelBase
{
    private readonly Func<bool, string?> _save;
    private bool _savedVisibility;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChanges))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    private bool _showUnregisteredActivityTools;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string _statusMessage = "";

    [ObservableProperty]
    private bool _isWarning;

    public bool HasChanges => ShowUnregisteredActivityTools != _savedVisibility;
    public bool HasStatus => !string.IsNullOrEmpty(StatusMessage);

    internal SettingsPageViewModel(bool visibility, string? startupWarning, Func<bool, string?> save)
    {
        _savedVisibility = _showUnregisteredActivityTools = visibility;
        _save = save;
        StatusMessage = startupWarning ?? "";
        IsWarning = startupWarning is not null;
    }

    partial void OnShowUnregisteredActivityToolsChanged(bool value)
    {
        StatusMessage = "";
        IsWarning = false;
    }

    [RelayCommand(CanExecute = nameof(HasChanges))]
    private void Save()
    {
        var error = _save(ShowUnregisteredActivityTools);
        if (error is not null)
        {
            IsWarning = true;
            StatusMessage = error;
            return;
        }

        _savedVisibility = ShowUnregisteredActivityTools;
        OnPropertyChanged(nameof(HasChanges));
        SaveCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
        IsWarning = false;
        StatusMessage = "Preference saved. Navigation is now up to date.";
    }

    [RelayCommand(CanExecute = nameof(HasChanges))]
    private void Reset()
    {
        ShowUnregisteredActivityTools = _savedVisibility;
        StatusMessage = "Unsaved changes discarded.";
        IsWarning = false;
    }
}
