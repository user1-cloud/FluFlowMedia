using System;
using System.IO;

namespace FluFlowMedia.Models;

public enum AppThemeMode { System, Light, Dark }
public enum BackgroundMaterial { Mica, MicaAlt, Acrylic, Solid }
public enum NavigationDisplayMode { Compact, Expanded, Minimal, Top }

public class AppSettings
{
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
    public string AccentColor { get; set; } = "System";
    public BackgroundMaterial WindowMaterial { get; set; } = BackgroundMaterial.Mica;
    public double CornerRadius { get; set; } = 8.0;
    public NavigationDisplayMode NavDisplayMode { get; set; } = NavigationDisplayMode.Compact;
    public string? FfmpegPath { get; set; }
    public string OutputDirectory { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
}
