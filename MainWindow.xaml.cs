using FluFlowMedia.Pages;
using FluFlowMedia.Services;
using FluFlowMedia.ViewModels;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinRT.Interop;

namespace FluFlowMedia;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }

    public MainWindow()
    {
        InitializeComponent();

        var app = (App)Application.Current;
        ViewModel = app.GetService<MainViewModel>();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        var hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = AppWindow.GetFromWindowId(windowId);
        appWindow.Title = "FluFlow Media";

        app.GetService<IDialogService>().SetWindow(this);
        var navService = app.GetService<INavigationService>();
        navService.SetFrame(NavContentFrame);
        navService.SetNavigationView(NavView);
        app.GetService<IThemeService>().Initialize(this);

        var loc = app.GetService<ILocalizationService>();
        loc.LanguageChanged += OnLanguageChanged;

        NavContentFrame.Navigate(typeof(HomePage));

        Closed += (s, e) => ((App)Application.Current).ActiveWindow = null;
    }

    private void OnLanguageChanged(string lang)
    {
        var loc = ((App)Application.Current).GetService<ILocalizationService>();
        NavHomeItem.Content = loc["MainWindow_Tab_Home.Content"];
        NavWorkflowItem.Content = loc["MainWindow_Tab_Workflow.Content"];
        NavSettingsItem.Content = loc["MainWindow_Tab_Settings.Content"];
    }

    private void TitleBar_PaneToggleRequested(object sender, RoutedEventArgs args)
    {
        NavView.IsPaneOpen = !NavView.IsPaneOpen;
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem { Tag: string tag })
        {
            Type? targetType = tag switch
            {
                "home" => typeof(HomePage),
                "workflow" => typeof(WorkflowEditorPage),
                "settings" => typeof(SettingsPage),
                _ => null
            };

            // Skip if already on this page (e.g. NavigateTo already set it with a parameter)
            if (targetType != null && NavContentFrame.Content?.GetType() != targetType)
                NavContentFrame.Navigate(targetType);
        }
    }
}
