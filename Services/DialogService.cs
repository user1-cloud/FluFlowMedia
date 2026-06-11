using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluFlowMedia.Services;

public interface IDialogService
{
    void SetWindow(Window window);
    Task ShowMessageAsync(string title, string message);
    Task<bool> ShowConfirmAsync(string title, string message);
    Task<string?> ShowInputAsync(string title, string placeholder);
}

public class DialogService : IDialogService
{
    private Window? _window;
    private readonly ILocalizationService _loc;

    public DialogService(ILocalizationService loc)
    {
        _loc = loc;
    }

    public void SetWindow(Window window) => _window = window;

    public async Task ShowMessageAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = _loc["Dialog_OK"],
            XamlRoot = _window?.Content?.XamlRoot
        };
        await dialog.ShowAsync();
    }

    public async Task<bool> ShowConfirmAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            PrimaryButtonText = _loc["Dialog_Yes"],
            CloseButtonText = _loc["Dialog_No"],
            XamlRoot = _window?.Content?.XamlRoot
        };
        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary;
    }

    public async Task<string?> ShowInputAsync(string title, string placeholder)
    {
        var textBox = new TextBox { PlaceholderText = placeholder };
        var dialog = new ContentDialog
        {
            Title = title,
            Content = textBox,
            PrimaryButtonText = _loc["Dialog_OK"],
            CloseButtonText = _loc["Dialog_Cancel"],
            XamlRoot = _window?.Content?.XamlRoot
        };
        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary ? textBox.Text : null;
    }
}
