namespace FluFlowMedia.Models;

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
