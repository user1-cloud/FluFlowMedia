using System.Diagnostics;
using System.Text.RegularExpressions;
using FluFlowMedia.Models;

namespace FluFlowMedia.Services;

public interface IWorkflowExecutionService
{
    Task<ExecutionProgress> ExecuteAsync(WorkflowGraph graph, IProgress<ExecutionProgress>? progress = null, CancellationToken ct = default);
}

public class WorkflowExecutionService : IWorkflowExecutionService
{
    private readonly IFfmpegService _ffmpegService;
    private readonly IFfmpegCommandBuilder _commandBuilder;

    public WorkflowExecutionService(IFfmpegService ffmpegService, IFfmpegCommandBuilder commandBuilder)
    {
        _ffmpegService = ffmpegService;
        _commandBuilder = commandBuilder;
    }

    public async Task<ExecutionProgress> ExecuteAsync(WorkflowGraph graph, IProgress<ExecutionProgress>? progress = null, CancellationToken ct = default)
    {
        var ffmpegPath = _ffmpegService.GetFfmpegPath();
        if (string.IsNullOrEmpty(ffmpegPath))
            return new ExecutionProgress { HasError = true, ErrorMessage = "FFmpeg not found." };

        var command = _commandBuilder.BuildCommand(graph);
        if (string.IsNullOrEmpty(command))
            return new ExecutionProgress { HasError = true, ErrorMessage = "Failed to build FFmpeg command." };

        // Get total duration for progress
        var totalDuration = await GetTotalDurationAsync(graph);

        var psi = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = $"-progress pipe:1 -nostats {command}",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        try
        {
            using var process = Process.Start(psi);
            if (process == null)
                return new ExecutionProgress { HasError = true, ErrorMessage = "Failed to start FFmpeg." };

            var ep = new ExecutionProgress();
            var stderrBuilder = new System.Text.StringBuilder();

            // Read stderr in background
            var stderrTask = Task.Run(async () =>
            {
                string? line;
                while ((line = await process.StandardError.ReadLineAsync()) != null)
                    stderrBuilder.AppendLine(line);
            });

            // Read stdout (progress) in background
            var stdoutTask = Task.Run(async () =>
            {
                var timeRegex = new Regex(@"out_time_us=(\d+)");
                var speedRegex = new Regex(@"speed=\s*([\d.]+)x");

                string? line;
                while ((line = await process.StandardOutput.ReadLineAsync()) != null)
                {

                    var timeMatch = timeRegex.Match(line);
                    if (timeMatch.Success && long.TryParse(timeMatch.Groups[1].Value, out var us))
                    {
                        ep.CurrentTime = TimeSpan.FromMicroseconds(us);
                        if (totalDuration.TotalSeconds > 0)
                            ep.Percentage = Math.Min(99, ep.CurrentTime.TotalSeconds / totalDuration.TotalSeconds * 100);
                    }

                    var speedMatch = speedRegex.Match(line);
                    if (speedMatch.Success && double.TryParse(speedMatch.Groups[1].Value, out var speed))
                        ep.Speed = speed;

                    progress?.Report(ep);
                }
            });

            await process.WaitForExitAsync(ct);
            await Task.WhenAll(stdoutTask, stderrTask);

            if (process.ExitCode != 0)
                return new ExecutionProgress { HasError = true, ErrorMessage = stderrBuilder.ToString().Trim(), IsCompleted = true };

            ep.Percentage = 100;
            ep.IsCompleted = true;
            return ep;
        }
        catch (OperationCanceledException)
        {
            return new ExecutionProgress { IsCompleted = true };
        }
        catch (Exception ex)
        {
            return new ExecutionProgress { HasError = true, ErrorMessage = ex.Message, IsCompleted = true };
        }
    }

    private static async Task<TimeSpan> GetTotalDurationAsync(WorkflowGraph graph)
    {
        var firstInput = graph.Nodes.FirstOrDefault(n => n.Category == NodeCategory.Input);
        if (firstInput == null)
        {
            // Try sub-graphs of published/custom nodes (standalone nodes with no external ports)
            foreach (var node in graph.Nodes)
            {
                if (node.SubGraph != null)
                    return await GetTotalDurationAsync(node.SubGraph);
            }
            return TimeSpan.Zero;
        }

        var path = firstInput.Parameters.GetValueOrDefault("filePath", "");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return TimeSpan.Zero;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "ffprobe",
                Arguments = $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{path}\"",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            if (process == null) return TimeSpan.Zero;

            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();

            if (double.TryParse(output.Trim(), out var seconds))
                return TimeSpan.FromSeconds(seconds);
        }
        catch { }

        return TimeSpan.Zero;
    }
}
