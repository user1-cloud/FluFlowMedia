using System.Diagnostics;
using FluFlowMedia.Models;

namespace FluFlowMedia.Services;

public interface IFfmpegService
{
    Task<FfmpegDetectionResult> DetectAsync();
    Task<string?> DownloadAsync(IProgress<double>? progress = null);
    void SetCustomPath(string path);
    string? GetFfmpegPath();
}

public class FfmpegService : IFfmpegService
{
    private string? _ffmpegPath;
    private readonly ISettingsService _settings;

    public FfmpegService(ISettingsService settings)
    {
        _settings = settings;
        var appSettings = _settings.LoadSettings();
        _ffmpegPath = appSettings.FfmpegPath;
    }

    public async Task<FfmpegDetectionResult> DetectAsync()
    {
        // 1. Check cached path
        if (!string.IsNullOrEmpty(_ffmpegPath) && File.Exists(_ffmpegPath))
        {
            return await GetVersionAsync(_ffmpegPath);
        }

        // 2. Check PATH
        var pathDirs = Environment.GetEnvironmentVariable("PATH")?.Split(Path.PathSeparator) ?? [];
        foreach (var dir in pathDirs)
        {
            var exePath = Path.Combine(dir, "ffmpeg.exe");
            if (File.Exists(exePath))
            {
                _ffmpegPath = exePath;
                return await GetVersionAsync(exePath);
            }
        }

        // 3. Check common locations
        var commonPaths = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ffmpeg", "bin", "ffmpeg.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FluFlowMedia", "ffmpeg", "ffmpeg.exe"),
        };

        foreach (var p in commonPaths)
        {
            if (File.Exists(p))
            {
                _ffmpegPath = p;
                return await GetVersionAsync(p);
            }
        }

        return new FfmpegDetectionResult { IsFound = false };
    }

    public async Task<string?> DownloadAsync(IProgress<double>? progress = null)
    {
        try
        {
            var ffmpegDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FluFlowMedia", "ffmpeg");
            Directory.CreateDirectory(ffmpegDir);

            var zipPath = Path.Combine(ffmpegDir, "ffmpeg.zip");

            using var client = new HttpClient();
            client.Timeout = TimeSpan.FromMinutes(10);

            // Download from gyan.dev
            var url = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1;
            using var stream = await response.Content.ReadAsStreamAsync();
            using var fileStream = File.Create(zipPath);

            var buffer = new byte[8192];
            long totalRead = 0;
            int bytesRead;
            while ((bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                await fileStream.WriteAsync(buffer, 0, bytesRead);
                totalRead += bytesRead;
                if (totalBytes > 0)
                    progress?.Report((double)totalRead / totalBytes * 100);
            }

            // Extract
            await Task.Run(() =>
            {
                System.IO.Compression.ZipFile.ExtractToDirectory(zipPath, ffmpegDir, true);
            });

            // Find ffmpeg.exe
            var ffmpegExe = Directory.GetFiles(ffmpegDir, "ffmpeg.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (ffmpegExe != null)
            {
                _ffmpegPath = ffmpegExe;
                var settings = _settings.LoadSettings();
                settings.FfmpegPath = ffmpegExe;
                _settings.SaveSettings(settings);
                File.Delete(zipPath);
                return ffmpegExe;
            }
        }
        catch { }
        return null;
    }

    public void SetCustomPath(string path)
    {
        if (File.Exists(path))
        {
            _ffmpegPath = path;
            var settings = _settings.LoadSettings();
            settings.FfmpegPath = path;
            _settings.SaveSettings(settings);
        }
    }

    public string? GetFfmpegPath() => _ffmpegPath;

    private static async Task<FfmpegDetectionResult> GetVersionAsync(string exePath)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = "-version",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null)
                return new FfmpegDetectionResult { IsFound = false };

            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();

            var versionLine = output.Split('\n').FirstOrDefault() ?? "";
            return new FfmpegDetectionResult
            {
                IsFound = true,
                ExecutablePath = exePath,
                Version = versionLine.Trim(),
                FullOutput = output
            };
        }
        catch
        {
            return new FfmpegDetectionResult { IsFound = false };
        }
    }
}
