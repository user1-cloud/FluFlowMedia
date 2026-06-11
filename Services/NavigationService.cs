using Microsoft.UI.Xaml.Controls;

namespace FluFlowMedia.Services;

public interface INavigationService
{
    void SetFrame(Frame frame);
    void SetNavigationView(NavigationView navView);
    void NavigateTo(string pageKey, object? parameter = null);
    void GoBack();
    bool CanGoBack { get; }
}

public class NavigationService : INavigationService
{
    private Frame? _frame;
    private NavigationView? _navView;

    public bool CanGoBack => _frame?.CanGoBack ?? false;

    public void SetFrame(Frame frame) => _frame = frame;
    public void SetNavigationView(NavigationView navView) => _navView = navView;

    public void NavigateTo(string pageKey, object? parameter = null)
    {
        if (_frame == null) return;

        Type? pageType = pageKey switch
        {
            "Home" => typeof(Pages.HomePage),
            "Settings" => typeof(Pages.SettingsPage),
            "WorkflowEditor" => typeof(Pages.WorkflowEditorPage),
            _ => null
        };

        if (pageType != null)
            _frame.Navigate(pageType, parameter);

        var tag = pageKey switch
        {
            "Home" => "home",
            "WorkflowEditor" => "workflow",
            "Settings" => "settings",
            _ => null
        };

        if (tag != null && _navView != null)
        {
            foreach (var item in _navView.MenuItems)
            {
                if (item is NavigationViewItem nvi && nvi.Tag is string t && t == tag)
                {
                    _navView.SelectedItem = nvi;
                    return;
                }
            }
            foreach (var item in _navView.FooterMenuItems)
            {
                if (item is NavigationViewItem nvi && nvi.Tag is string t && t == tag)
                {
                    _navView.SelectedItem = nvi;
                    return;
                }
            }
        }
    }

    public void GoBack()
    {
        if (_frame?.CanGoBack == true)
            _frame.GoBack();
    }
}
