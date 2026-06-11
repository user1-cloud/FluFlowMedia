using Windows.Globalization;

namespace FluFlowMedia.Services;

public interface ILocalizationService
{
    string GetString(string key);
    string this[string key] { get; }
    string CurrentLanguage { get; }
    void SetLanguage(string languageTag);
    IReadOnlyList<(string Tag, string DisplayName)> AvailableLanguages { get; }
    event Action<string>? LanguageChanged;
}

public class LocalizationService : ILocalizationService
{
    private const string DefaultLanguage = "en-US";

    private static readonly (string Tag, string Key)[] _availableLanguages =
    [
        ("en-US", "Lang_English"),
        ("zh-CN", "Lang_Chinese"),
    ];

    // All loaded resource dictionaries keyed by language tag
    private readonly Dictionary<string, Dictionary<string, string>> _allResources;

    // Currently active resource dictionary — never null after constructor
    private Dictionary<string, string> _active;

    public string CurrentLanguage { get; private set; }

    public IReadOnlyList<(string Tag, string DisplayName)> AvailableLanguages { get; }

    public event Action<string>? LanguageChanged;

    public LocalizationService()
    {
        // Load all available .resw files into memory
        _allResources = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (tag, _) in _availableLanguages)
        {
            var dict = LoadResourceFile(tag);
            if (dict != null)
                _allResources[tag] = dict;
        }

        // If no .resw files found at all, create minimal fallback
        if (_allResources.Count == 0)
        {
            var fallback = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Lang_English"] = "English",
                ["Lang_Chinese"] = "中文",
            };
            _allResources[DefaultLanguage] = fallback;
        }

        // Pick initial language: saved preference → system language match → default
        var saved = LoadLanguageSetting();
        string initialLanguage;

        if (!string.IsNullOrEmpty(saved) && _allResources.ContainsKey(saved))
        {
            initialLanguage = saved;
        }
        else if (_allResources.Count == 1)
        {
            initialLanguage = _allResources.Keys.First();
        }
        else
        {
            // Try to match system language
            var sysLang = System.Globalization.CultureInfo.CurrentUICulture.Name;
            initialLanguage = _allResources.ContainsKey(sysLang) ? sysLang : DefaultLanguage;
        }

        _active = _allResources[initialLanguage];
        CurrentLanguage = initialLanguage;

        // Sync XAML x:Uid resource system with our language choice
        SyncXamlLanguage(initialLanguage);

        // Build available languages list using the loaded resources
        AvailableLanguages = _availableLanguages
            .Where(l => _allResources.ContainsKey(l.Tag))
            .Select(l => (l.Tag, LookupIn(l.Tag, l.Key) ?? l.Key))
            .ToList();
    }

    public string GetString(string key)
    {
        if (_active.TryGetValue(key, out var value))
            return value;
        return $"[[{key}]]";
    }

    public string this[string key] => GetString(key);

    public void SetLanguage(string languageTag)
    {
        if (!_allResources.TryGetValue(languageTag, out var dict))
            return;

        _active = dict;
        CurrentLanguage = languageTag;
        SyncXamlLanguage(languageTag);
        SaveLanguageSetting(languageTag);
        LanguageChanged?.Invoke(languageTag);
    }

    private static void SyncXamlLanguage(string languageTag)
    {
        try
        {
            ApplicationLanguages.PrimaryLanguageOverride = languageTag;
        }
        catch
        {
            // WinRT may not be ready; XAML will follow system language as fallback
        }
    }

    private string? LookupIn(string languageTag, string key)
    {
        return _allResources.TryGetValue(languageTag, out var dict) && dict.TryGetValue(key, out var val)
            ? val : null;
    }

    private static Dictionary<string, string>? LoadResourceFile(string languageTag)
    {
        var path = FindReswPath(languageTag);
        if (path == null) return null;

        try
        {
            var text = File.ReadAllText(path);
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // Parse .resw without any XML library — trimming-safe.
            // Format: <data name="key" xml:space="preserve"><value>text</value></data>
            var searchStart = 0;
            while (true)
            {
                var dataStart = text.IndexOf("<data name=\"", searchStart, StringComparison.Ordinal);
                if (dataStart < 0) break;

                var nameStart = dataStart + 12; // len of '<data name="'
                var nameEnd = text.IndexOf('"', nameStart);
                if (nameEnd < 0) break;
                var name = text.Substring(nameStart, nameEnd - nameStart);

                var valueStart = text.IndexOf("<value>", nameEnd, StringComparison.Ordinal);
                if (valueStart < 0) break;
                valueStart += 7; // len of '<value>'

                var valueEnd = text.IndexOf("</value>", valueStart, StringComparison.Ordinal);
                if (valueEnd < 0) break;
                var value = text.Substring(valueStart, valueEnd - valueStart);

                if (!string.IsNullOrEmpty(name))
                    dict[name] = value;

                searchStart = valueEnd + 8; // len of '</value>'
            }
            return dict;
        }
        catch
        {
            return null;
        }
    }

    private static string? FindReswPath(string languageTag)
    {
        var paths = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Strings", languageTag, "Resources.resw"),
            Path.Combine(Directory.GetCurrentDirectory(), "Strings", languageTag, "Resources.resw"),
        };

        foreach (var path in paths)
        {
            if (File.Exists(path)) return path;
        }

        return null;
    }

    private static string LoadLanguageSetting()
    {
        try
        {
            var settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FluFlowMedia", "language.txt");
            return File.Exists(settingsPath) ? File.ReadAllText(settingsPath).Trim() : "";
        }
        catch { return ""; }
    }

    private static void SaveLanguageSetting(string languageTag)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FluFlowMedia");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "language.txt"), languageTag);
        }
        catch { /* best effort */ }
    }
}
