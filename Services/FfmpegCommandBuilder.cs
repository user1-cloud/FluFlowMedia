using System.Text;
using FluFlowMedia.Models;

namespace FluFlowMedia.Services;

public interface IFfmpegCommandBuilder
{
    string BuildCommand(WorkflowGraph graph);
    string GetNodeFilter(WorkflowNode node, PortDataType context);
}

public class FfmpegCommandBuilder : IFfmpegCommandBuilder
{
    private readonly IThemeService _theme;

    public FfmpegCommandBuilder(IThemeService theme)
    {
        _theme = theme;
    }

    public string GetNodeFilter(WorkflowNode node, PortDataType context)
        => BuildNodeFilter(node, context);

    public string BuildCommand(WorkflowGraph graph)
    {
        if (graph.Nodes.Count == 0) return string.Empty;

        var connectedIds = new HashSet<string>();
        foreach (var conn in graph.Connections)
        {
            connectedIds.Add(conn.SourceNodeId);
            connectedIds.Add(conn.TargetNodeId);
        }

        if (connectedIds.Count == 0)
        {
            // Try standalone published/custom nodes with a stored sub-graph
            foreach (var node in graph.Nodes)
            {
                if (node.SubGraph != null)
                    return BuildCommand(node.SubGraph);
            }
            return string.Empty;
        }

        var inputNodes = graph.Nodes
            .Where(n => n.Category == NodeCategory.Input && connectedIds.Contains(n.Id))
            .ToList();
        var outputNodes = graph.Nodes
            .Where(n => n.Category == NodeCategory.Output && connectedIds.Contains(n.Id))
            .ToList();

        if (inputNodes.Count == 0 || outputNodes.Count == 0) return string.Empty;

        var sb = new StringBuilder();

        // --- Inputs ---
        var inputMap = new Dictionary<string, int>();
        for (int i = 0; i < inputNodes.Count; i++)
        {
            var node = inputNodes[i];
            var path = node.Parameters.GetValueOrDefault("filePath", "");
            sb.Append($"-i \"{EscapePath(path)}\" ");
            inputMap[node.Id] = i;
        }

        // --- Build per-output chains ---
        var outputChains = new List<OutputChain>();
        foreach (var outputNode in outputNodes)
        {
            var chain = BuildOutputChain(outputNode, graph, connectedIds);
            outputChains.Add(chain);
        }

        // --- Determine simple vs complex ---
        bool isComplex = outputChains.Count > 1 || inputNodes.Count > 1;
        if (!isComplex)
        {
            foreach (var node in graph.Nodes.Where(n => (n.Category is NodeCategory.Processing or NodeCategory.Published or NodeCategory.Custom or NodeCategory.ExternalInterface) && connectedIds.Contains(n.Id)))
            {
                if (node.NodeType == "concat") { isComplex = true; break; }
                int inCount = graph.Connections.Count(c => c.TargetNodeId == node.Id);
                int outCount = graph.Connections.Count(c => c.SourceNodeId == node.Id);
                if (inCount > 1 || outCount > 1) { isComplex = true; break; }
            }
        }

        if (isComplex)
            AppendComplexFilters(sb, graph, outputChains, inputMap, connectedIds);
        else
            AppendSimpleFilters(sb, outputChains[0]);

        // --- Outputs ---
        foreach (var chain in outputChains)
        {
            var outputNode = chain.OutputNode;
            var outputName = outputNode.Parameters.GetValueOrDefault("outputName", "output");
            var format = outputNode.Parameters.GetValueOrDefault("format", "MP4");
            var formats = OutputFormatCatalog.GetFormats(outputNode.NodeType);
            var ext = formats.GetValueOrDefault(format)?.Extension ?? "mp4";
            var outputDir = _theme.OutputDirectory;
            var outputPath = Path.Combine(outputDir, $"{outputName}.{ext}");

            var hasVideo = chain.OutputNode.InputPorts.Any(p => p.DataType == PortDataType.Video);
            var hasAudio = chain.OutputNode.InputPorts.Any(p => p.DataType == PortDataType.Audio);
            var hasSubtitle = chain.OutputNode.InputPorts.Any(p => p.DataType == PortDataType.Subtitle);

            var codec = outputNode.Parameters.GetValueOrDefault("codec", "libx264");
            var crf = outputNode.Parameters.GetValueOrDefault("crf", "");
            var bitrate = outputNode.Parameters.GetValueOrDefault("bitrate", "");

            if (isComplex)
            {
                if (chain.VideoNodes.Count > 0)
                    sb.Append($"-map \"[{chain.OutputVideoLabel}]\" ");
                if (chain.AudioNodes.Count > 0)
                    sb.Append($"-map \"[{chain.OutputAudioLabel}]\" ");
                if (chain.VideoNodes.Count == 0 && chain.AudioNodes.Count == 0)
                    AppendDirectMap(sb, chain, graph, inputMap);
            }
            else
            {
                AppendDirectMap(sb, chain, graph, inputMap);
            }

            if (hasVideo && !hasAudio && !hasSubtitle)
                sb.Append($"-c:v {codec} ");
            else if (hasAudio && !hasVideo && !hasSubtitle)
                sb.Append($"-c:a {codec} ");
            else if (hasSubtitle && !hasVideo && !hasAudio)
                sb.Append($"-c:s {codec} ");
            else
            {
                if (hasVideo)
                    sb.Append($"-c:v {codec} ");
                if (hasAudio)
                    sb.Append("-c:a aac ");
            }

            if (!string.IsNullOrEmpty(bitrate))
                sb.Append($"-b:a {bitrate} ");
            if (!string.IsNullOrEmpty(crf) && crf != "null" && hasVideo)
                sb.Append($"-crf {crf} ");
            sb.Append($"-y \"{EscapePath(outputPath)}\" ");
        }

        return sb.ToString().Trim();
    }

    // --- Path escaping ---

    private static string EscapePath(string path)
    {
        return path.Replace("\"", "\\\"");
    }

    // --- Chain building ---

    private class OutputChain
    {
        public WorkflowNode OutputNode = null!;
        public List<WorkflowNode> VideoNodes = new();
        public List<WorkflowNode> AudioNodes = new();
        public string OutputVideoLabel = "vout";
        public string OutputAudioLabel = "aout";
    }

    private static OutputChain BuildOutputChain(WorkflowNode outputNode, WorkflowGraph graph, HashSet<string> connectedIds)
    {
        var chain = new OutputChain { OutputNode = outputNode };

        foreach (var inputPort in outputNode.InputPorts)
        {
            var conn = graph.Connections.FirstOrDefault(c => c.TargetNodeId == outputNode.Id && c.TargetPortId == inputPort.Id);
            if (conn == null) continue;

            var sourceNode = graph.Nodes.FirstOrDefault(n => n.Id == conn.SourceNodeId);
            if (sourceNode == null || !connectedIds.Contains(sourceNode.Id)) continue;

            var nodes = new List<WorkflowNode>();
            var visited = new HashSet<string>();
            CollectProcessingBackward(conn.SourceNodeId, graph, visited, nodes, connectedIds);
            nodes.Reverse();

            if (inputPort.DataType == PortDataType.Audio)
                chain.AudioNodes = nodes;
            else
                chain.VideoNodes = nodes;
        }

        return chain;
    }

    private static void CollectProcessingBackward(string nodeId, WorkflowGraph graph, HashSet<string> visited, List<WorkflowNode> collected, HashSet<string> connectedIds)
    {
        if (!visited.Add(nodeId)) return;

        var node = graph.Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node == null || !connectedIds.Contains(node.Id)) return;

        if (node.Category is NodeCategory.Processing or NodeCategory.Published or NodeCategory.Custom or NodeCategory.ExternalInterface)
            collected.Add(node);

        var incoming = graph.Connections.Where(c => c.TargetNodeId == nodeId).ToList();
        foreach (var conn in incoming)
            CollectProcessingBackward(conn.SourceNodeId, graph, visited, collected, connectedIds);
    }

    // --- Simple filters ---

    private static void AppendSimpleFilters(StringBuilder sb, OutputChain chain)
    {
        var vf = string.Join(",", chain.VideoNodes.Select(n => BuildNodeFilter(n, PortDataType.Video)));
        var af = string.Join(",", chain.AudioNodes.Select(n => BuildNodeFilter(n, PortDataType.Audio)));

        if (!string.IsNullOrEmpty(vf))
            sb.Append($"-vf \"{EscapeFilter(vf)}\" ");
        if (!string.IsNullOrEmpty(af))
            sb.Append($"-af \"{EscapeFilter(af)}\" ");
    }

    // --- Complex filters ---

    private static void AppendComplexFilters(StringBuilder sb, WorkflowGraph graph, List<OutputChain> chains, Dictionary<string, int> inputMap, HashSet<string> connectedIds)
    {
        var parts = new List<string>();
        var labelIdx = 0;
        // Track label assigned to each node's output, keyed by node id + data type
        var nodeOutputLabel = new Dictionary<string, string>();

        foreach (var chain in chains)
        {
            // Build video chain
            if (chain.VideoNodes.Count > 0)
                BuildFilterChain(chain.VideoNodes, graph, inputMap, PortDataType.Video, chain.OutputVideoLabel, parts, nodeOutputLabel, ref labelIdx, connectedIds);

            // Build audio chain
            if (chain.AudioNodes.Count > 0)
                BuildFilterChain(chain.AudioNodes, graph, inputMap, PortDataType.Audio, chain.OutputAudioLabel, parts, nodeOutputLabel, ref labelIdx, connectedIds);
        }

        if (parts.Count > 0)
            sb.Append($"-filter_complex \"{string.Join(";", parts)}\" ");
    }

    private static void BuildFilterChain(List<WorkflowNode> nodes, WorkflowGraph graph,
        Dictionary<string, int> inputMap, PortDataType dataType, string finalOutputLabel,
        List<string> parts, Dictionary<string, string> nodeOutputLabel, ref int labelIdx,
        HashSet<string> connectedIds)
    {
        // Pre-process: for each node, determine its upstream label
        // Walk backward from each node to find what feeds it
        for (int i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];

            if (node.NodeType == "concat")
            {
                // Find the two video/audio input ports of the concat node
                var concatInputPorts = node.InputPorts
                    .Where(p => p.DataType == dataType)
                    .OrderBy(p => p.Name)
                    .ToList();

                if (concatInputPorts.Count < 2) continue;

                var inputLabels = new List<string>();
                foreach (var port in concatInputPorts)
                {
                    var label = ResolveStreamLabel(node.Id, port.Id, graph, inputMap, nodeOutputLabel, dataType);
                    inputLabels.Add(label);
                }

                var concatOutLabel = (i == nodes.Count - 1) ? finalOutputLabel : $"c{labelIdx++}";
                var v = dataType == PortDataType.Video ? "1" : "0";
                var a = dataType == PortDataType.Audio ? "1" : "0";
                parts.Add($"[{inputLabels[0]}][{inputLabels[1]}]concat=n=2:v={v}:a={a}[{concatOutLabel}]");
                nodeOutputLabel[$"{node.Id}_{dataType}"] = concatOutLabel;
            }
            else
            {
                // Linear node: find the single upstream label
                var upstreamLabel = ResolveStreamLabel(node.Id, null, graph, inputMap, nodeOutputLabel, dataType);
                var filter = BuildNodeFilter(node, dataType);

                if (string.IsNullOrEmpty(filter))
                {
                    // Pass-through node (published, custom, or no-op)
                    if (i == nodes.Count - 1)
                    {
                        // Last node — need a null filter to create the output label
                        var nullFilter = dataType == PortDataType.Audio ? "anull" : "null";
                        parts.Add($"[{upstreamLabel}]{nullFilter}[{finalOutputLabel}]");
                    }
                    // Propagate upstream label so downstream nodes resolve correctly
                    nodeOutputLabel[$"{node.Id}_{dataType}"] = upstreamLabel;
                    continue;
                }

                var outLabel = (i == nodes.Count - 1) ? finalOutputLabel : $"f{labelIdx++}";
                parts.Add($"[{upstreamLabel}]{filter}[{outLabel}]");
                nodeOutputLabel[$"{node.Id}_{dataType}"] = outLabel;
            }
        }
    }

    // Resolve the label feeding a node (or a specific input port of a node)
    private static string ResolveStreamLabel(string nodeId, string? specificPortId, WorkflowGraph graph,
        Dictionary<string, int> inputMap, Dictionary<string, string> nodeOutputLabel, PortDataType dataType)
    {
        NodeConnection? conn;
        if (specificPortId != null)
        {
            conn = graph.Connections.FirstOrDefault(c => c.TargetNodeId == nodeId && c.TargetPortId == specificPortId);
        }
        else
        {
            // Find the first incoming connection matching the data type
            var node = graph.Nodes.FirstOrDefault(n => n.Id == nodeId);
            if (node == null) return "0:v";

            var firstMatchingPort = node.InputPorts.FirstOrDefault(p => p.DataType == dataType);
            if (firstMatchingPort == null) return "0:v";

            conn = graph.Connections.FirstOrDefault(c => c.TargetNodeId == nodeId && c.TargetPortId == firstMatchingPort.Id);
        }

        if (conn == null) return "0:v";

        // Check if the source node already has an output label assigned
        var sourceNode = graph.Nodes.FirstOrDefault(n => n.Id == conn.SourceNodeId);
        if (sourceNode == null) return "0:v";

        if (sourceNode.Category == NodeCategory.Input)
        {
            if (!inputMap.TryGetValue(sourceNode.Id, out var idx)) return "0:v";
            var streamType = dataType == PortDataType.Audio ? "a" : "v";
            return $"{idx}:{streamType}";
        }

        // Processing node — look up its output label
        if (nodeOutputLabel.TryGetValue($"{sourceNode.Id}_{dataType}", out var label))
            return label;

        // Fallback: treat the source as an input stream mapping
        var fallbackInputId = FindInputNode(conn.SourceNodeId, graph, new HashSet<string>());
        if (fallbackInputId != null && inputMap.TryGetValue(fallbackInputId, out var fallbackIdx))
        {
            var streamType = dataType == PortDataType.Audio ? "a" : "v";
            return $"{fallbackIdx}:{streamType}";
        }

        return "0:v";
    }

    // --- Direct -map ---

    private static void AppendDirectMap(StringBuilder sb, OutputChain chain, WorkflowGraph graph, Dictionary<string, int> inputMap)
    {
        var hasMap = false;
        foreach (var inputPort in chain.OutputNode.InputPorts)
        {
            var conn = graph.Connections.FirstOrDefault(c => c.TargetNodeId == chain.OutputNode.Id && c.TargetPortId == inputPort.Id);
            if (conn == null) continue;

            var inputNodeId = FindInputNode(conn.SourceNodeId, graph, new HashSet<string>());
            if (inputNodeId == null || !inputMap.TryGetValue(inputNodeId, out var idx)) continue;

            var streamType = inputPort.DataType switch
            {
                PortDataType.Video => "v",
                PortDataType.Audio => "a",
                PortDataType.Subtitle => "s",
                _ => ""
            };
            if (!string.IsNullOrEmpty(streamType))
            {
                sb.Append($"-map {idx}:{streamType} ");
                hasMap = true;
            }
        }

        if (!hasMap)
            sb.Append("-map 0 ");
    }

    private static string? FindInputNode(string nodeId, WorkflowGraph graph, HashSet<string> visited)
    {
        if (!visited.Add(nodeId)) return null;

        var node = graph.Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node == null) return null;

        if (node.Category == NodeCategory.Input)
            return node.Id;

        var incoming = graph.Connections.FirstOrDefault(c => c.TargetNodeId == nodeId);
        if (incoming != null)
            return FindInputNode(incoming.SourceNodeId, graph, visited);

        return null;
    }

    // --- Node filter string (context-aware) ---

    private static string BuildNodeFilter(WorkflowNode node, PortDataType context)
    {
        // Published nodes: return pre-computed filter from sub-workflow expansion
        if (node.NodeType.StartsWith("published:"))
        {
            var key = context == PortDataType.Audio ? "_audio_filter" : "_video_filter";
            return node.Parameters.GetValueOrDefault(key, "");
        }

        var speed = node.Parameters.GetValueOrDefault("speed", "1.0");

        return node.NodeType switch
        {
            "scale" => $"scale={node.Parameters.GetValueOrDefault("width", "1920")}:{node.Parameters.GetValueOrDefault("height", "1080")}",
            "crop" => $"crop={node.Parameters.GetValueOrDefault("w", "1920")}:{node.Parameters.GetValueOrDefault("h", "1080")}:{node.Parameters.GetValueOrDefault("x", "0")}:{node.Parameters.GetValueOrDefault("y", "0")}",
            "trim" => $"trim=start={node.Parameters.GetValueOrDefault("start", "0")}:end={node.Parameters.GetValueOrDefault("end", "60")}",
            "volume" => $"volume={node.Parameters.GetValueOrDefault("volume", "1.0")}",
            "flip" => node.Parameters.GetValueOrDefault("direction", "horizontal") switch
            {
                "vertical" => "vflip",
                "both" => "hflip,vflip",
                _ => "hflip"
            },
            "fade" => context == PortDataType.Audio
                ? $"afade=t={node.Parameters.GetValueOrDefault("type", "in")}:st={node.Parameters.GetValueOrDefault("start", "0")}:d={node.Parameters.GetValueOrDefault("duration", "1")}"
                : $"fade=t={node.Parameters.GetValueOrDefault("type", "in")}:st={node.Parameters.GetValueOrDefault("start", "0")}:d={node.Parameters.GetValueOrDefault("duration", "1")}",
            "speed" => context == PortDataType.Audio
                ? $"atempo={speed}"
                : $"setpts={speed}*PTS",
            "rotate" => node.Parameters.GetValueOrDefault("angle", "90") switch
            {
                "180" => "transpose=2,transpose=2",
                "270" => "transpose=2",
                "custom" => $"rotate={node.Parameters.GetValueOrDefault("custom_angle", "0")}*PI/180",
                _ => "transpose=1" // 90° CW
            },
            "fps" => $"fps={node.Parameters.GetValueOrDefault("fps", "30")}",
            "eq" => BuildEqFilter(node),
            "pad" => $"pad={node.Parameters.GetValueOrDefault("width", "1920")}:{node.Parameters.GetValueOrDefault("height", "1080")}:{node.Parameters.GetValueOrDefault("x", "0")}:{node.Parameters.GetValueOrDefault("y", "0")}:{node.Parameters.GetValueOrDefault("color", "black")}",
            "reverse" => context == PortDataType.Audio ? "areverse" : "reverse",
            "loudnorm" => $"loudnorm=I={node.Parameters.GetValueOrDefault("target", "-23")}:LRA=7:TP=-2",
            "adelay" => $"adelay={node.Parameters.GetValueOrDefault("delay", "0")}|{node.Parameters.GetValueOrDefault("delay", "0")}",
            // Backward compat: old node types from profiles saved before the merge
            "hflip" => "hflip",
            "vflip" => "vflip",
            "fade_in" => $"fade=t=in:st={node.Parameters.GetValueOrDefault("start", "0")}:d={node.Parameters.GetValueOrDefault("duration", "1")}",
            "fade_out" => $"fade=t=out:st={node.Parameters.GetValueOrDefault("start", "0")}:d={node.Parameters.GetValueOrDefault("duration", "1")}",
            "setpts" => $"setpts={node.Parameters.GetValueOrDefault("expr", "PTS")}",
            "external_input" => "",
            "external_output" => "",
            _ => ""
        };
    }

    private static string BuildEqFilter(WorkflowNode node)
    {
        var brightness = node.Parameters.GetValueOrDefault("brightness", "0");
        var contrast = node.Parameters.GetValueOrDefault("contrast", "1.0");
        var saturation = node.Parameters.GetValueOrDefault("saturation", "1.0");
        var gamma = node.Parameters.GetValueOrDefault("gamma", "1.0");

        var parts = new List<string>();
        if (brightness != "0") parts.Add($"brightness={brightness}");
        if (contrast != "1.0") parts.Add($"contrast={contrast}");
        if (saturation != "1.0") parts.Add($"saturation={saturation}");
        if (gamma != "1.0") parts.Add($"gamma={gamma}");

        return parts.Count > 0 ? $"eq={string.Join(":", parts)}" : "";
    }

    // --- Filter escaping ---

    private static string EscapeFilter(string filter)
    {
        return filter.Replace("\"", "\\\"");
    }
}
