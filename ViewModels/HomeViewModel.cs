using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluFlowMedia.Models;
using FluFlowMedia.Services;

namespace FluFlowMedia.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly FfmpegService _ffmpeg;
    private readonly WorkflowProfileService _profiles;
    private readonly NavigationService _nav;
    private readonly DialogService _dialog;
    private readonly LocalizationService _loc;

    [ObservableProperty]
    public partial ObservableCollection<WorkflowProfile> RecentProfiles { get; set; } = new();

    [ObservableProperty]
    public partial bool IsFfmpegInstalled { get; set; }

    [ObservableProperty]
    public partial string FfmpegVersion { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsDownloading { get; set; }

    [ObservableProperty]
    public partial double DownloadProgress { get; set; }

    public HomeViewModel(FfmpegService ffmpeg, WorkflowProfileService profiles, NavigationService nav, DialogService dialog, LocalizationService loc)
    {
        _ffmpeg = ffmpeg;
        _profiles = profiles;
        _nav = nav;
        _dialog = dialog;
        _loc = loc;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var result = await _ffmpeg.DetectAsync();
        IsFfmpegInstalled = result.IsFound;
        FfmpegVersion = result.IsFound ? result.Version : _loc["Ffmpeg_NotDetected"];

        var profiles = await _profiles.LoadAllProfilesAsync();
        RecentProfiles = new ObservableCollection<WorkflowProfile>(profiles.Take(10));
    }

    [RelayCommand]
    private async Task DownloadFfmpegAsync()
    {
        IsDownloading = true;
        DownloadProgress = 0;
        try
        {
            var progress = new Progress<double>(p => DownloadProgress = p);
            var path = await _ffmpeg.DownloadAsync(progress);
            if (path != null)
            {
                var result = await _ffmpeg.DetectAsync();
                IsFfmpegInstalled = result.IsFound;
                FfmpegVersion = result.Version;
                await _dialog.ShowMessageAsync(
                    _loc["Home_Success"],
                    string.Format(_loc["Home_FfmpegInstalled"], path));
            }
            else
            {
                await _dialog.ShowMessageAsync(_loc["Home_Error"], _loc["Home_FailedToDownload"]);
            }
        }
        catch (Exception ex)
        {
            await _dialog.ShowMessageAsync(_loc["Home_Error"], string.Format(_loc["Home_DownloadFailed"], ex.Message));
        }
        finally
        {
            IsDownloading = false;
        }
    }

    [RelayCommand]
    private async Task CreateNewProfileAsync()
    {
        var name = await _dialog.ShowInputAsync(_loc["Home_NewProfileTitle"], _loc["Home_EnterProfileName"]);
        if (string.IsNullOrWhiteSpace(name)) return;

        var profile = _profiles.CreateNewProfile(name);
        await _profiles.SaveProfileAsync(profile);
        _nav.NavigateTo("WorkflowEditor", profile);
    }

    [RelayCommand]
    private void OpenProfile(WorkflowProfile profile)
    {
        _nav.NavigateTo("WorkflowEditor", profile);
    }

    [RelayCommand]
    private async Task DeleteProfileAsync(WorkflowProfile profile)
    {
        var confirmed = await _dialog.ShowConfirmAsync(
            _loc["Home_DeleteProfileTitle"],
            string.Format(_loc["Home_DeleteProfileMessage"], profile.Name));
        if (!confirmed) return;

        await _profiles.DeleteProfileAsync(profile.Id);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ImportProfileAsync()
    {
        var profile = await _profiles.ImportProfileAsync();
        if (profile != null)
        {
            await LoadAsync();
            _nav.NavigateTo("WorkflowEditor", profile);
        }
    }
}
