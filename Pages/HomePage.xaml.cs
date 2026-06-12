using FluFlowMedia.Models;
using FluFlowMedia.Services;
using FluFlowMedia.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluFlowMedia.Pages;

public sealed partial class HomePage : Page
{
    private readonly LocalizationService _loc;

    public HomeViewModel ViewModel { get; }

    public HomePage()
    {
        var app = (App)Application.Current;
        ViewModel = app.GetService<HomeViewModel>();
        _loc = app.GetService<LocalizationService>();
        InitializeComponent();

        ApplyLocalizedTexts();
        _loc.LanguageChanged += OnLanguageChanged;
        Unloaded += (s, e) => _loc.LanguageChanged -= OnLanguageChanged;

        Loaded += async (s, e) => await ViewModel.LoadCommand.ExecuteAsync(null);
    }

    private void OnLanguageChanged(string lang) => ApplyLocalizedTexts();

    private void OnProfileItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is WorkflowProfile profile)
            ViewModel.OpenProfileCommand.Execute(profile);
    }

    private void OnDeleteProfileClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string profileId })
        {
            var profile = ViewModel.RecentProfiles.FirstOrDefault(p => p.Id == profileId);
            if (profile != null)
                ViewModel.DeleteProfileCommand.Execute(profile);
        }
    }

    private void ApplyLocalizedTexts()
    {
        AppTitle.Text = _loc["HomePage_AppTitle.Text"];
        Subtitle.Text = _loc["HomePage_Subtitle.Text"];
        SectionHeader.Text = _loc["HomePage_SectionHeader.Text"];
        InstallButton.Text = _loc["HomePage_InstallButton.Text"];
        DownloadingLabel.Text = _loc["HomePage_DownloadingLabel.Text"];
        QuickActions.Text = _loc["HomePage_QuickActions.Text"];
        NewProfile.Text = _loc["HomePage_NewProfile.Text"];
        ImportProfile.Text = _loc["HomePage_ImportProfile.Text"];
        RecentProfiles.Text = _loc["HomePage_RecentProfiles.Text"];
        EmptyState.Text = _loc["HomePage_EmptyState.Text"];
    }
}
