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

public class FfmpegDetectionResult
{
    public bool IsFound { get; set; }
    public string ExecutablePath { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string FullOutput { get; set; } = string.Empty;
}

public class ExecutionProgress
{
    public double Percentage { get; set; }
    public TimeSpan CurrentTime { get; set; }
    public double Speed { get; set; }
    public double Fps { get; set; }
    public string CurrentAction { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public bool HasError { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
}
