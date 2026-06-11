using CommunityToolkit.WinUI.Controls;
using FluFlowMedia.Services;
using FluFlowMedia.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace FluFlowMedia.Pages;

public sealed partial class SettingsPage : Page
{
    private readonly ILocalizationService _loc;

    public SettingsViewModel ViewModel { get; }

    public SettingsPage()
    {
        var app = (App)Application.Current;
        _loc = app.GetService<ILocalizationService>();
        ViewModel = app.GetService<SettingsViewModel>();
        InitializeComponent();
        ApplyLocalizedTexts();

        _loc.LanguageChanged += OnLanguageChanged;
        Unloaded += (s, e) => _loc.LanguageChanged -= OnLanguageChanged;
    }

    private void ApplyLocalizedTexts()
    {
        PageTitle.Text = _loc["SettingsPage_Title.Text"];

        // Appearance section
        AppearanceExpander.Header = _loc["SettingsPage_Appearance.Header"];
        AppearanceExpander.Description = _loc["SettingsPage_Appearance.Description"];
        ThemeCard.Header = _loc["SettingsPage_Theme.Header"];
        ThemeCard.Description = _loc["SettingsPage_Theme.Description"];
        MaterialCard.Header = _loc["SettingsPage_BackgroundMaterial.Header"];
        MaterialCard.Description = _loc["SettingsPage_BackgroundMaterial.Description"];
        AccentCard.Header = _loc["SettingsPage_AccentColor.Header"];
        AccentCard.Description = _loc["SettingsPage_AccentColor.Description"];
        CornerRadiusCard.Header = _loc["SettingsPage_CornerRadius.Header"];
        CornerRadiusCard.Description = _loc["SettingsPage_CornerRadius.Description"];

        // Language section
        LanguageExpander.Header = _loc["SettingsPage_Language.Header"];
        LanguageExpander.Description = _loc["SettingsPage_Language.Description"];
        LanguageCard.Header = _loc["SettingsPage_SelectLanguage.Header"];
        LanguageCard.Description = _loc["SettingsPage_SelectLanguage.Description"];

        // Output section
        OutputExpander.Header = _loc["SettingsPage_Output.Header"];
        OutputExpander.Description = _loc["SettingsPage_Output.Description"];
        OutputDirCard.Header = _loc["SettingsPage_OutputDirectory.Header"];
        OutputDirCard.Description = _loc["SettingsPage_OutputDirectory.Description"];

        // Navigation section
        NavigationExpander.Header = _loc["SettingsPage_Navigation.Header"];
        NavModeCard.Header = _loc["SettingsPage_PaneDisplayMode.Header"];
        NavModeCard.Description = _loc["SettingsPage_PaneDisplayMode.Description"];

        // About section
        AboutExpander.Header = _loc["SettingsPage_About.Header"];
        VersionCard.Header = _loc["SettingsPage_Version.Header"];
        VersionCard.Description = _loc["SettingsPage_Version.Description"];
        FrameworkCard.Header = _loc["SettingsPage_Framework.Header"];
        FrameworkCard.Description = _loc["SettingsPage_Framework.Description"];

        // Reset button
        ResetButtonText.Text = _loc["SettingsPage_ResetButton.Text"];
    }

    private void OnLanguageChanged(string lang) => ApplyLocalizedTexts();

    private async void OnBrowseOutputDirClick(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        picker.SuggestedStartLocation = PickerLocationId.Downloads;
        picker.FileTypeFilter.Add("*");

        var window = (App)Application.Current;
        var hwnd = WindowNative.GetWindowHandle(window.ActiveWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        if (folder != null)
            ViewModel.OutputDirectory = folder.Path;
    }
}
