using System.Text.Json;
using FluFlowMedia.Models;

namespace FluFlowMedia.Services;

public interface IWorkflowProfileService
{
    Task<List<WorkflowProfile>> LoadAllProfilesAsync();
    Task<List<WorkflowProfile>> LoadPublishedProfilesAsync();
    Task SaveProfileAsync(WorkflowProfile profile);
    Task DeleteProfileAsync(string profileId);
    Task<WorkflowProfile?> ImportProfileAsync();
    Task ExportProfileAsync(WorkflowProfile profile);
    WorkflowProfile CreateNewProfile(string name);
}

public class WorkflowProfileService : IWorkflowProfileService
{
    private static string ProfilesDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FluFlowMedia", "Profiles");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<List<WorkflowProfile>> LoadAllProfilesAsync()
    {
        var profiles = new List<WorkflowProfile>();
        Directory.CreateDirectory(ProfilesDir);

        foreach (var file in Directory.GetFiles(ProfilesDir, "*.json"))
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                var profile = JsonSerializer.Deserialize<WorkflowProfile>(json, JsonOptions);
                if (profile != null) profiles.Add(profile);
            }
            catch { }
        }

        return profiles.OrderByDescending(p => p.ModifiedAt).ToList();
    }

    public async Task<List<WorkflowProfile>> LoadPublishedProfilesAsync()
    {
        var all = await LoadAllProfilesAsync();
        return all.Where(p => p.IsPublishedAsNode).ToList();
    }

    public async Task SaveProfileAsync(WorkflowProfile profile)
    {
        Directory.CreateDirectory(ProfilesDir);
        profile.ModifiedAt = DateTime.Now;
        var json = JsonSerializer.Serialize(profile, JsonOptions);
        var filePath = Path.Combine(ProfilesDir, $"{profile.Id}.json");
        await File.WriteAllTextAsync(filePath, json);
    }

    public Task DeleteProfileAsync(string profileId)
    {
        var filePath = Path.Combine(ProfilesDir, $"{profileId}.json");
        if (File.Exists(filePath))
            File.Delete(filePath);
        return Task.CompletedTask;
    }

    public async Task<WorkflowProfile?> ImportProfileAsync()
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker();
        var hwnd = GetWindowHandle();
        if (hwnd != IntPtr.Zero)
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        picker.FileTypeFilter.Add(".json");
        picker.FileTypeFilter.Add(".ffw.json");

        var file = await picker.PickSingleFileAsync();
        if (file == null) return null;

        var json = await File.ReadAllTextAsync(file.Path);
        var profile = JsonSerializer.Deserialize<WorkflowProfile>(json, JsonOptions);
        if (profile != null)
        {
            profile.Id = Guid.NewGuid().ToString("N");
            await SaveProfileAsync(profile);
        }
        return profile;
    }

    public async Task ExportProfileAsync(WorkflowProfile profile)
    {
        var picker = new Windows.Storage.Pickers.FileSavePicker();
        var hwnd = GetWindowHandle();
        if (hwnd != IntPtr.Zero)
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

        var ffwExt = new List<string> { ".ffw.json" };
        picker.FileTypeChoices.Add("FFmpeg Workflow", ffwExt);
        picker.SuggestedFileName = $"{profile.Name}.ffw.json";

        var file = await picker.PickSaveFileAsync();
        if (file == null) return;

        var json = JsonSerializer.Serialize(profile, JsonOptions);
        await File.WriteAllTextAsync(file.Path, json);
    }

    public WorkflowProfile CreateNewProfile(string name)
    {
        return new WorkflowProfile
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            CreatedAt = DateTime.Now,
            ModifiedAt = DateTime.Now
        };
    }

    private static IntPtr GetWindowHandle()
    {
        var window = GetActiveWindow();
        if (window != null)
            return WinRT.Interop.WindowNative.GetWindowHandle(window);
        return IntPtr.Zero;
    }

    private static Microsoft.UI.Xaml.Window? GetActiveWindow()
    {
        // Try to find the active window from the app
        if (Microsoft.UI.Xaml.Application.Current is App app)
        {
            // Use reflection or stored reference
            return app.ActiveWindow;
        }
        return null;
    }
}
