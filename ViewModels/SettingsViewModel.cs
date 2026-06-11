using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluFlowMedia.Models;
using FluFlowMedia.Services;

namespace FluFlowMedia.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly IThemeService _theme;
    private readonly ILocalizationService _loc;

    [ObservableProperty]
    public partial int SelectedThemeIndex { get; set; }

    [ObservableProperty]
    public partial int SelectedMaterialIndex { get; set; }

    [ObservableProperty]
    public partial int SelectedAccentIndex { get; set; }

    [ObservableProperty]
    public partial double CornerRadius { get; set; }

    [ObservableProperty]
    public partial int SelectedNavModeIndex { get; set; }

    [ObservableProperty]
    public partial int SelectedLanguageIndex { get; set; }

    [ObservableProperty]
    public partial string SelectedThemeName { get; set; } = "System";

    [ObservableProperty]
    public partial string SelectedMaterialName { get; set; } = "Mica";

    [ObservableProperty]
    public partial string OutputDirectory { get; set; } = "";

    public ObservableCollection<string> ThemeNames { get; } = new();
    public ObservableCollection<string> MaterialNames { get; } = new();
    public ObservableCollection<string> AccentNames { get; } = new();
    public List<string> AccentValues { get; } = ["System", "#FF0000", "#0000FF", "#008000", "#800080"];
    public ObservableCollection<string> NavModeNames { get; } = new();
    public ObservableCollection<string> LanguageDisplayNames { get; } = new();
    public List<string> LanguageTags { get; } = new();

    public SettingsViewModel(IThemeService theme, ILocalizationService loc)
    {
        _theme = theme;
        _loc = loc;

        PopulateLocalizedLists();
        ReloadFromSettings();
    }

    private void ReloadFromSettings()
    {
        SelectedThemeIndex = (int)_theme.ThemeMode;
        SelectedMaterialIndex = (int)_theme.WindowMaterial;
        SelectedAccentIndex = AccentValues.IndexOf(_theme.AccentColor);
        if (SelectedAccentIndex < 0) SelectedAccentIndex = 0;
        CornerRadius = _theme.CornerRadius;
        SelectedNavModeIndex = (int)_theme.NavDisplayMode;

        SelectedThemeName = _theme.ThemeMode.ToString();
        SelectedMaterialName = _theme.WindowMaterial.ToString();
        OutputDirectory = _theme.OutputDirectory;

        var currentLang = _loc.CurrentLanguage;
        SelectedLanguageIndex = LanguageTags.IndexOf(currentLang);
        if (SelectedLanguageIndex < 0) SelectedLanguageIndex = 0;
    }

    [RelayCommand]
    private void ResetSettings()
    {
        _theme.ResetToDefaults();
        ReloadFromSettings();
    }

    private void PopulateLocalizedLists()
    {
        ThemeNames.Clear();
        ThemeNames.Add(_loc["Theme_System"]);
        ThemeNames.Add(_loc["Theme_Light"]);
        ThemeNames.Add(_loc["Theme_Dark"]);

        MaterialNames.Clear();
        MaterialNames.Add(_loc["Material_Mica"]);
        MaterialNames.Add(_loc["Material_MicaAlt"]);
        MaterialNames.Add(_loc["Material_Acrylic"]);
        MaterialNames.Add(_loc["Material_Solid"]);

        AccentNames.Clear();
        AccentNames.Add(_loc["Accent_System"]);
        AccentNames.Add(_loc["Accent_Red"]);
        AccentNames.Add(_loc["Accent_Blue"]);
        AccentNames.Add(_loc["Accent_Green"]);
        AccentNames.Add(_loc["Accent_Purple"]);

        NavModeNames.Clear();
        NavModeNames.Add(_loc["Nav_Compact"]);
        NavModeNames.Add(_loc["Nav_Expanded"]);
        NavModeNames.Add(_loc["Nav_Minimal"]);
        NavModeNames.Add(_loc["Nav_Top"]);

        var languages = _loc.AvailableLanguages;
        LanguageDisplayNames.Clear();
        LanguageTags.Clear();
        foreach (var (tag, name) in languages)
        {
            LanguageTags.Add(tag);
            LanguageDisplayNames.Add(name);
        }
    }

    partial void OnSelectedThemeIndexChanged(int value)
    {
        if (value >= 0 && value < 3)
        {
            _theme.ThemeMode = (AppThemeMode)value;
            SelectedThemeName = _theme.ThemeMode.ToString();
        }
    }

    partial void OnSelectedMaterialIndexChanged(int value)
    {
        if (value >= 0 && value < 4)
        {
            _theme.WindowMaterial = (BackgroundMaterial)value;
            SelectedMaterialName = _theme.WindowMaterial.ToString();
        }
    }

    partial void OnSelectedAccentIndexChanged(int value)
    {
        if (value >= 0 && value < AccentValues.Count)
            _theme.AccentColor = AccentValues[value];
    }

    partial void OnCornerRadiusChanged(double value)
    {
        _theme.CornerRadius = value;
    }

    partial void OnSelectedNavModeIndexChanged(int value)
    {
        if (value >= 0 && value < 4)
            _theme.NavDisplayMode = (NavigationDisplayMode)value;
    }

    partial void OnOutputDirectoryChanged(string value)
    {
        _theme.OutputDirectory = value;
    }

    private bool _languageChanging;

    partial void OnSelectedLanguageIndexChanged(int value)
    {
        if (_languageChanging) return;
        if (value >= 0 && value < LanguageTags.Count)
        {
            var newLang = LanguageTags[value];
            if (newLang != _loc.CurrentLanguage)
            {
                _languageChanging = true;
                _loc.SetLanguage(newLang);
                PopulateLocalizedLists();
                // Restore the selected index after rebuilding lists
                var idx = LanguageTags.IndexOf(newLang);
                if (idx >= 0) SelectedLanguageIndex = idx;
                _languageChanging = false;
            }
        }
    }
}
