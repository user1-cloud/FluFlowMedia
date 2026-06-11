using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using FluFlowMedia.Models;
using Windows.UI;

using NavigationViewPaneDisplayMode = Microsoft.UI.Xaml.Controls.NavigationViewPaneDisplayMode;

namespace FluFlowMedia.Services;

public interface IThemeService
{
    AppThemeMode ThemeMode { get; set; }
    BackgroundMaterial WindowMaterial { get; set; }
    string AccentColor { get; set; }
    double CornerRadius { get; set; }
    NavigationDisplayMode NavDisplayMode { get; set; }
    string OutputDirectory { get; set; }
    ElementTheme ActualTheme { get; }
    SystemBackdrop? CurrentBackdrop { get; }
    void Initialize(Window window);
    void ApplyToWindow(Window window);
    void ResetToDefaults();
    event Action? ThemeChanged;
}

public class ThemeService : IThemeService
{
    private readonly ISettingsService _settings;
    private Window? _window;
    private AppSettings _currentSettings = new();

    public event Action? ThemeChanged;

    public ThemeService(ISettingsService settings)
    {
        _settings = settings;
        _currentSettings = _settings.LoadSettings();
    }

    public AppThemeMode ThemeMode
    {
        get => _currentSettings.ThemeMode;
        set { _currentSettings.ThemeMode = value; ApplyAndSave(); }
    }

    public BackgroundMaterial WindowMaterial
    {
        get => _currentSettings.WindowMaterial;
        set { _currentSettings.WindowMaterial = value; ApplyAndSave(); }
    }

    public string AccentColor
    {
        get => _currentSettings.AccentColor;
        set { _currentSettings.AccentColor = value; ApplyAndSave(); }
    }

    public double CornerRadius
    {
        get => _currentSettings.CornerRadius;
        set { _currentSettings.CornerRadius = value; ApplyAndSave(); }
    }

    public NavigationDisplayMode NavDisplayMode
    {
        get => _currentSettings.NavDisplayMode;
        set { _currentSettings.NavDisplayMode = value; ApplyAndSave(); }
    }

    public string OutputDirectory
    {
        get => _currentSettings.OutputDirectory;
        set { _currentSettings.OutputDirectory = value; _settings.SaveSettings(_currentSettings); }
    }

    public ElementTheme ActualTheme => ThemeMode switch
    {
        AppThemeMode.Light => ElementTheme.Light,
        AppThemeMode.Dark => ElementTheme.Dark,
        _ => ElementTheme.Default
    };

    public SystemBackdrop? CurrentBackdrop => WindowMaterial switch
    {
        BackgroundMaterial.Mica => new MicaBackdrop { Kind = MicaKind.Base },
        BackgroundMaterial.MicaAlt => new MicaBackdrop { Kind = MicaKind.BaseAlt },
        BackgroundMaterial.Acrylic => new DesktopAcrylicBackdrop(),
        _ => null
    };

    public void Initialize(Window window)
    {
        _window = window;
        ApplyToWindow(window);
    }

    public void ApplyToWindow(Window window)
    {
        window.SystemBackdrop = CurrentBackdrop;

        FrameworkElement? root = null;
        if (window.Content is FrameworkElement fe)
        {
            root = fe;
            root.RequestedTheme = ActualTheme;

            if (root is Panel panel)
            {
                if (WindowMaterial == BackgroundMaterial.Solid)
                {
                    var bg = IsEffectiveDark()
                        ? new SolidColorBrush(Color.FromArgb(255, 32, 32, 32))
                        : new SolidColorBrush(Color.FromArgb(255, 250, 250, 250));
                    panel.Background = bg;
                }
                else
                {
                    panel.Background = null;
                }
            }

            ApplyNavDisplayMode(root);
        }

        ApplyAccentColor(root);

        var corner = new Microsoft.UI.Xaml.CornerRadius(CornerRadius);
        Application.Current.Resources["ControlCornerRadius"] = corner;
        Application.Current.Resources["OverlayCornerRadius"] = corner;

        ThemeChanged?.Invoke();
    }

    private void ApplyNavDisplayMode(FrameworkElement root)
    {
        var navView = FindChild<NavigationView>(root);
        if (navView != null)
        {
            navView.PaneDisplayMode = NavDisplayMode switch
            {
                NavigationDisplayMode.Compact => NavigationViewPaneDisplayMode.LeftCompact,
                NavigationDisplayMode.Expanded => NavigationViewPaneDisplayMode.Left,
                NavigationDisplayMode.Minimal => NavigationViewPaneDisplayMode.LeftMinimal,
                NavigationDisplayMode.Top => NavigationViewPaneDisplayMode.Top,
                _ => NavigationViewPaneDisplayMode.Left
            };
        }
    }

    private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                return match;
            var result = FindChild<T>(child);
            if (result != null)
                return result;
        }
        return null;
    }

    private void ApplyAccentColor(FrameworkElement? root)
    {
        var resources = Application.Current.Resources;

        if (AccentColor == "System")
        {
            ClearAccentResources(resources);
            return;
        }

        var color = ParseAccentColor(AccentColor);
        var isDark = IsEffectiveDark();

        var light1 = Lighten(color, 0.15);
        var light2 = Lighten(color, 0.30);
        var light3 = Lighten(color, 0.45);
        var dark1 = Darken(color, 0.15);
        var dark2 = Darken(color, 0.30);
        var dark3 = Darken(color, 0.45);

        // Core color keys — consumed by controls via ThemeResource
        resources["SystemAccentColor"] = color;
        resources["SystemAccentColorLight1"] = light1;
        resources["SystemAccentColorLight2"] = light2;
        resources["SystemAccentColorLight3"] = light3;
        resources["SystemAccentColorDark1"] = dark1;
        resources["SystemAccentColorDark2"] = dark2;
        resources["SystemAccentColorDark3"] = dark3;

        // Key brushes — theme-aware so text is always readable
        var fill = isDark ? light2 : color;
        var fillHover = isDark ? light3 : dark1;
        var fillPressed = isDark ? light1 : dark2;
        var accentText = isDark ? light1 : dark1;

        resources["AccentFillColorDefaultBrush"] = new SolidColorBrush(fill);
        resources["AccentFillColorSecondaryBrush"] = new SolidColorBrush(fill) { Opacity = 0.9 };
        resources["AccentFillColorTertiaryBrush"] = new SolidColorBrush(fill) { Opacity = 0.8 };
        resources["AccentFillColorDisabledBrush"] = new SolidColorBrush(fill) { Opacity = 0.3 };
        resources["AccentFillColorSelectedTextBackgroundBrush"] = new SolidColorBrush(fill);

        resources["AccentTextFillColorPrimaryBrush"] = new SolidColorBrush(accentText);
        resources["AccentTextFillColorSecondaryBrush"] = new SolidColorBrush(accentText) { Opacity = 0.85 };
        resources["AccentTextFillColorTertiaryBrush"] = new SolidColorBrush(accentText) { Opacity = 0.7 };
        resources["AccentTextFillColorDisabledBrush"] = new SolidColorBrush(accentText) { Opacity = 0.3 };

        resources["AccentButtonBackground"] = new SolidColorBrush(fill);
        resources["AccentButtonBackgroundPointerOver"] = new SolidColorBrush(fillHover);
        resources["AccentButtonBackgroundPressed"] = new SolidColorBrush(fillPressed);
        resources["AccentButtonBackgroundDisabled"] = new SolidColorBrush(fill) { Opacity = 0.3 };

        // Text ON accent fill — always light so text is readable on colored backgrounds
        resources["TextOnAccentFillColorPrimaryBrush"] = new SolidColorBrush(Colors.White);
        resources["TextOnAccentFillColorSecondaryBrush"] = new SolidColorBrush(Colors.White) { Opacity = 0.8 };
        resources["TextOnAccentFillColorDisabledBrush"] = new SolidColorBrush(Colors.White) { Opacity = 0.4 };
        resources["TextOnAccentAAFillColorPrimaryBrush"] = new SolidColorBrush(Colors.White);
        resources["TextOnAccentAAFillColorSecondaryBrush"] = new SolidColorBrush(Colors.White) { Opacity = 0.8 };
        resources["TextOnAccentAAFillColorDisabledBrush"] = new SolidColorBrush(Colors.White) { Opacity = 0.4 };
    }

    private bool IsEffectiveDark()
    {
        if (ThemeMode == AppThemeMode.Dark) return true;
        if (ThemeMode == AppThemeMode.Light) return false;
        return Application.Current.RequestedTheme == ApplicationTheme.Dark;
    }

    private static void ClearAccentResources(ResourceDictionary resources)
    {
        resources.Remove("SystemAccentColor");
        resources.Remove("SystemAccentColorLight1");
        resources.Remove("SystemAccentColorLight2");
        resources.Remove("SystemAccentColorLight3");
        resources.Remove("SystemAccentColorDark1");
        resources.Remove("SystemAccentColorDark2");
        resources.Remove("SystemAccentColorDark3");

        resources.Remove("AccentFillColorDefaultBrush");
        resources.Remove("AccentFillColorSecondaryBrush");
        resources.Remove("AccentFillColorTertiaryBrush");
        resources.Remove("AccentFillColorDisabledBrush");
        resources.Remove("AccentFillColorSelectedTextBackgroundBrush");

        resources.Remove("AccentTextFillColorPrimaryBrush");
        resources.Remove("AccentTextFillColorSecondaryBrush");
        resources.Remove("AccentTextFillColorTertiaryBrush");
        resources.Remove("AccentTextFillColorDisabledBrush");

        resources.Remove("AccentButtonBackground");
        resources.Remove("AccentButtonBackgroundPointerOver");
        resources.Remove("AccentButtonBackgroundPressed");
        resources.Remove("AccentButtonBackgroundDisabled");

        resources.Remove("TextOnAccentFillColorPrimaryBrush");
        resources.Remove("TextOnAccentFillColorSecondaryBrush");
        resources.Remove("TextOnAccentFillColorDisabledBrush");
        resources.Remove("TextOnAccentAAFillColorPrimaryBrush");
        resources.Remove("TextOnAccentAAFillColorSecondaryBrush");
        resources.Remove("TextOnAccentAAFillColorDisabledBrush");
    }

    private static Color ParseAccentColor(string accent)
    {
        return accent switch
        {
            "#FF0000" => Colors.Red,
            "#0000FF" => Colors.Blue,
            "#008000" => Colors.Green,
            "#800080" => Colors.Purple,
            _ => Colors.DodgerBlue
        };
    }

    private static Color Lighten(Color c, double amount)
    {
        return Color.FromArgb(c.A,
            (byte)Math.Min(255, c.R + (255 - c.R) * amount),
            (byte)Math.Min(255, c.G + (255 - c.G) * amount),
            (byte)Math.Min(255, c.B + (255 - c.B) * amount));
    }

    private static Color Darken(Color c, double amount)
    {
        return Color.FromArgb(c.A,
            (byte)Math.Max(0, c.R * (1 - amount)),
            (byte)Math.Max(0, c.G * (1 - amount)),
            (byte)Math.Max(0, c.B * (1 - amount)));
    }

    public void ResetToDefaults()
    {
        _currentSettings = new AppSettings();
        _settings.SaveSettings(_currentSettings);
        if (_window != null)
            ApplyToWindow(_window);
    }

    private void ApplyAndSave()
    {
        if (_window != null)
            ApplyToWindow(_window);
        _settings.SaveSettings(_currentSettings);
    }

}
