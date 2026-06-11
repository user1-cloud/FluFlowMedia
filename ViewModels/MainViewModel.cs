using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using FluFlowMedia.Models;
using FluFlowMedia.Services;

namespace FluFlowMedia.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IThemeService _theme;
    private readonly INavigationService _nav;

    [ObservableProperty]
    public partial NavigationDisplayMode NavDisplayMode { get; set; }

    public HomeViewModel HomeViewModel { get; }
    public SettingsViewModel SettingsViewModel { get; }
    public WorkflowEditorViewModel WorkflowEditorViewModel { get; }

    public MainViewModel(
        IThemeService theme,
        INavigationService nav,
        HomeViewModel homeVm,
        SettingsViewModel settingsVm,
        WorkflowEditorViewModel workflowVm)
    {
        _theme = theme;
        _nav = nav;
        HomeViewModel = homeVm;
        SettingsViewModel = settingsVm;
        WorkflowEditorViewModel = workflowVm;

        NavDisplayMode = theme.NavDisplayMode;

        theme.ThemeChanged += () =>
        {
            NavDisplayMode = theme.NavDisplayMode;
        };
    }

    [RelayCommand]
    private void NavigateTo(string pageKey)
    {
        _nav.NavigateTo(pageKey);
    }

    [RelayCommand]
    private void GoBack()
    {
        _nav.GoBack();
    }
}
