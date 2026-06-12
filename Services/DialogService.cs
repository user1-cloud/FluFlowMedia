using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FluFlowMedia.Services;

public class DialogService
{
    private Window? _window;
    private readonly LocalizationService _loc;

    public DialogService(LocalizationService loc)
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
