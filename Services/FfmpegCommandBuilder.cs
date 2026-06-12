using System.Text;
using System.Text.RegularExpressions;
using FluFlowMedia.Models;

namespace FluFlowMedia.Services;

public class FfmpegCommandBuilder
{
    private readonly ThemeService _theme;

    public FfmpegCommandBuilder(ThemeService theme)
    {
        _theme = theme;
    }

    public string GetNodeFilter(WorkflowNode node, PortDataType context)
        => BuildNodeFilter(node, context);

    // ============================================================
    //  Public entry point
    // ============================================================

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

        // Partition graph into linear segments at merge/split points
        var (segments, segmentInputs, segmentOutputs) = PartitionGraph(graph, inputNodes, outputNodes, connectedIds);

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

        // --- Filter complex ---
        bool anySubgraphNeedsExpansion = segments
            .SelectMany(s => s.Nodes)
            .Any(n => n.SubGraph != null && !HasPrecomputedFilter(n, PortDataType.Video)
                                        && !HasPrecomputedFilter(n, PortDataType.Audio));

        var isComplex = segments.Count > 1
            || segments.Any(s => s.InputLabels.Count > 1)
            || outputNodes.Count > 1
            || inputNodes.Count > 1
            || anySubgraphNeedsExpansion;

        if (isComplex)
            AppendFilterComplex(sb, graph, segments, segmentInputs, segmentOutputs, inputMap, connectedIds);
        else
            AppendSimpleChain(sb, segments[0]);

        // --- Outputs ---
        foreach (var outputNode in outputNodes)
        {
            var outputName = outputNode.Parameters.GetValueOrDefault("outputName", "output");
            var format = outputNode.Parameters.GetValueOrDefault("format", "MP4");
            var formats = OutputFormatCatalog.GetFormats(outputNode.NodeType);
            var ext = formats.GetValueOrDefault(format)?.Extension ?? "mp4";
            var outputDir = _theme.OutputDirectory;
            var outputPath = Path.Combine(outputDir, $"{outputName}.{ext}");

            var hasVideo = outputNode.InputPorts.Any(p => p.DataType == PortDataType.Video);
            var hasAudio = outputNode.InputPorts.Any(p => p.DataType == PortDataType.Audio);
            var codec = outputNode.Parameters.GetValueOrDefault("codec", "libx264");
            var crf = outputNode.Parameters.GetValueOrDefault("crf", "");
            var bitrate = outputNode.Parameters.GetValueOrDefault("bitrate", "");

            if (isComplex)
            {
                // Map output labels connected to this output node
                var outId = outputNode.Id;
                var vLabels = new List<string>();
                var aLabels = new List<string>();

                foreach (var conn in graph.Connections.Where(c => c.TargetNodeId == outId))
                {
                    var source = graph.Nodes.FirstOrDefault(n => n.Id == conn.SourceNodeId);
                    if (source == null) continue;

                    var port = outputNode.InputPorts.FirstOrDefault(p => p.Id == conn.TargetPortId);
                    var dt = port?.DataType ?? PortDataType.Video;

                    var labelKey = dt == PortDataType.Audio ? $"{source.Id}_audio" : $"{source.Id}_video";
                    var label = segmentOutputs.GetValueOrDefault(labelKey, segmentOutputs.GetValueOrDefault(source.Id, "0:v"));

                    if (dt == PortDataType.Audio)
                        aLabels.Add(label);
                    else
                        vLabels.Add(label);
                }

                foreach (var l in vLabels) sb.Append($"-map \"[{l}]\" ");
                foreach (var l in aLabels) sb.Append($"-map \"[{l}]\" ");

                if (vLabels.Count == 0 && aLabels.Count == 0)
                    AppendDirectMap(sb, outputNode, graph, inputMap);
            }
            else
            {
                AppendDirectMap(sb, outputNode, graph, inputMap);
            }

            if (hasVideo && !hasAudio)
                sb.Append($"-c:v {codec} ");
            else if (hasAudio && !hasVideo)
                sb.Append($"-c:a {codec} ");
            else
            {
                if (hasVideo) sb.Append($"-c:v {codec} ");
                if (hasAudio) sb.Append("-c:a aac ");
            }

            if (!string.IsNullOrEmpty(bitrate)) sb.Append($"-b:a {bitrate} ");
            if (!string.IsNullOrEmpty(crf) && crf != "null" && hasVideo) sb.Append($"-crf {crf} ");
            sb.Append($"-y \"{EscapePath(outputPath)}\" ");
        }

        return sb.ToString().Trim();
    }

    // ============================================================
    //  Graph partitioning
    // ============================================================

    /// <summary>
    /// Represents a linear segment of the graph that can be executed as one filter chain.
    /// Merge nodes (concat, overlay, etc.) are included as the last node of their segment.
    /// </summary>
    private class LinearSegment
    {
        public List<WorkflowNode> Nodes { get; set; } = new();
        public List<string> InputLabels { get; set; } = new();  // labels feeding this segment
        public List<PortDataType> InputTypes { get; set; } = new();
        public string OutputLabel { get; set; } = "";
    }

    /// <summary>
    /// Cuts the DAG at nodes with multiple inputs (merge points).
    /// Each resulting segment is a linear chain that can be concatenated with commas in filter_complex.
    /// Returns (segments, segmentInputs, segmentOutputs) where the maps track label assignments.
    /// </summary>
    private (List<LinearSegment> segments, Dictionary<string, string> inputs, Dictionary<string, string> outputs)
        PartitionGraph(WorkflowGraph graph, List<WorkflowNode> inputNodes, List<WorkflowNode> outputNodes, HashSet<string> connectedIds)
    {
        var segments = new List<LinearSegment>();
        var labelIdx = 0;
        var nodeOutputLabel = new Dictionary<string, string>(); // nodeId → label
        var nodeAudioLabel = new Dictionary<string, string>();
        var segmentInputs = new Dictionary<string, string>();   // segment ref
        var segmentOutputs = new Dictionary<string, string>();

        // Process each output node separately
        foreach (var outputNode in outputNodes)
        {
            var chains = CollectChainsToOutput(outputNode, graph, inputNodes, connectedIds, nodeOutputLabel, nodeAudioLabel);

            foreach (var chain in chains)
            {
                var seg = new LinearSegment();

                foreach (var (nodeId, dt) in chain.NodeIds)
                {
                    var node = graph.Nodes.First(n => n.Id == nodeId);
                    seg.Nodes.Add(node);
                }

                // Determine input labels for this segment
                foreach (var (nodeId, dt) in chain.InputLabels)
                {
                    var isInput = inputNodes.Any(n => n.Id == nodeId);
                    if (isInput)
                    {
                        // It's an input node — use stream index
                        var idx = inputNodes.FindIndex(n => n.Id == nodeId);
                        var stype = dt == PortDataType.Audio ? "a" : "v";
                        seg.InputLabels.Add($"{idx}:{stype}");
                        seg.InputTypes.Add(dt);
                    }
                    else if (nodeOutputLabel.TryGetValue(dt == PortDataType.Audio ? $"{nodeId}_audio" : $"{nodeId}_video", out var lbl))
                    {
                        seg.InputLabels.Add(lbl);
                        seg.InputTypes.Add(dt);
                    }
                    else if (nodeOutputLabel.TryGetValue(nodeId, out var lbl2))
                    {
                        seg.InputLabels.Add(lbl2);
                        seg.InputTypes.Add(dt);
                    }
                }

                // Assign output label
                var outLabel = $"s{labelIdx++}";
                seg.OutputLabel = outLabel;
                var lastNode = seg.Nodes.Last();
                var labelKey = chain.DataType == PortDataType.Audio ? $"{lastNode.Id}_audio" : $"{lastNode.Id}_video";
                nodeOutputLabel[labelKey] = outLabel;
                if (!nodeOutputLabel.ContainsKey(lastNode.Id))
                    nodeOutputLabel[lastNode.Id] = outLabel;

                segmentOutputs[lastNode.Id] = outLabel;
                segmentOutputs[labelKey] = outLabel;

                // Prepend a direct source label if chain has no processing nodes
                if (seg.Nodes.Count == 0 || (seg.Nodes.Count == 1 && seg.Nodes[0].Category == NodeCategory.Output))
                {
                    var remoteInput = seg.InputLabels.FirstOrDefault();
                    if (remoteInput != null)
                        seg.OutputLabel = remoteInput;
                }

                segments.Add(seg);
            }
        }

        // Detect merge nodes and convert them to dedicated segments
        segments = ResolveMergeSegments(segments, graph, connectedIds, nodeOutputLabel, ref labelIdx);

        return (segments, segmentInputs, segmentOutputs);
    }

    /// <summary>
    /// Temporary structure for chain collection.
    /// </summary>
    private class ChainCollector
    {
        public List<(string NodeId, PortDataType Dt)> NodeIds { get; set; } = new();
        public List<(string NodeId, PortDataType Dt)> InputLabels { get; set; } = new();
        public PortDataType DataType { get; set; }
    }

    private List<ChainCollector> CollectChainsToOutput(
        WorkflowNode outputNode, WorkflowGraph graph, List<WorkflowNode> inputNodes,
        HashSet<string> connectedIds,
        Dictionary<string, string> nodeOutputLabel, Dictionary<string, string> nodeAudioLabel)
    {
        var result = new List<ChainCollector>();

        foreach (var inputPort in outputNode.InputPorts)
        {
            var conn = graph.Connections.FirstOrDefault(c => c.TargetNodeId == outputNode.Id && c.TargetPortId == inputPort.Id);
            if (conn == null) continue;

            var chain = new ChainCollector { DataType = inputPort.DataType };
            var nodes = new List<WorkflowNode>();
            CollectProcessingBackward(conn.SourceNodeId, graph, connectedIds, nodes, inputNodes);
            nodes.Reverse();

            foreach (var n in nodes)
                chain.NodeIds.Add((n.Id, inputPort.DataType));

            // Find input label
            if (nodes.Count > 0)
            {
                var first = nodes[0];
                var incoming = graph.Connections.Where(c => c.TargetNodeId == first.Id).ToList();
                if (incoming.Count > 0)
                {
                    foreach (var inc in incoming)
                    {
                        var src = graph.Nodes.FirstOrDefault(n => n.Id == inc.SourceNodeId);
                        if (src != null && src.Category == NodeCategory.Input)
                        {
                            chain.InputLabels.Add((src.Id, inputPort.DataType));
                        }
                        else if (src != null)
                        {
                            chain.InputLabels.Add((src.Id, inputPort.DataType));
                        }
                        break; // One input per linear chain
                    }
                }
            }
            else
            {
                // Direct connection from input to output
                chain.InputLabels.Add((conn.SourceNodeId, inputPort.DataType));
            }

            result.Add(chain);
        }

        return result;
    }

    private void CollectProcessingBackward(string nodeId, WorkflowGraph graph,
        HashSet<string> connectedIds, List<WorkflowNode> collected, List<WorkflowNode> inputNodes)
    {
        var node = graph.Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node == null || !connectedIds.Contains(node.Id)) return;
        if (node.Category == NodeCategory.Input) return;

        if (node.Category is NodeCategory.Processing or NodeCategory.Published or NodeCategory.Custom or NodeCategory.ExternalInterface)
            collected.Add(node);

        var incoming = graph.Connections.Where(c => c.TargetNodeId == nodeId).ToList();
        foreach (var conn in incoming)
            CollectProcessingBackward(conn.SourceNodeId, graph, connectedIds, collected, inputNodes);
    }

    private List<LinearSegment> ResolveMergeSegments(List<LinearSegment> segments, WorkflowGraph graph,
        HashSet<string> connectedIds, Dictionary<string, string> nodeOutputLabel, ref int labelIdx)
    {
        // For now, return segments as-is, with merge handling in filter_complex generation
        return segments;
    }

    // ============================================================
    //  Filter complex generation
    // ============================================================

    private void AppendFilterComplex(StringBuilder sb, WorkflowGraph graph,
        List<LinearSegment> segments,
        Dictionary<string, string> segmentInputs, Dictionary<string, string> segmentOutputs,
        Dictionary<string, int> inputMap, HashSet<string> connectedIds)
    {
        var parts = new List<string>();
        var nodeLabel = new Dictionary<string, string>(); // nodeId → label
        var labelIdx = 0;

        foreach (var seg in segments)
        {
            if (seg.Nodes.Count == 0) continue;

            // Generate filter chain for this segment
            BuildSegmentFilter(seg, parts, nodeLabel, ref labelIdx, connectedIds, graph, inputMap);
        }

        if (parts.Count > 0)
            sb.Append($"-filter_complex \"{string.Join(";", parts)}\" ");
    }

    private void BuildSegmentFilter(LinearSegment seg, List<string> parts,
        Dictionary<string, string> nodeLabel, ref int labelIdx,
        HashSet<string> connectedIds, WorkflowGraph graph, Dictionary<string, int> inputMap)
    {
        for (int i = 0; i < seg.Nodes.Count; i++)
        {
            var node = seg.Nodes[i];
            var dataType = seg.InputTypes.FirstOrDefault();

            // ── SubGraph expansion ──
            if (node.SubGraph != null && !HasPrecomputedFilter(node, dataType))
            {
                var subInputLabels = CollectNodeInputLabels(node, graph, inputMap, nodeLabel, dataType);
                var outLbl = i == seg.Nodes.Count - 1 ? seg.OutputLabel : $"l{labelIdx++}";
                ExpandSubgraph(node, subInputLabels, dataType, parts, outLbl, ref labelIdx);
                nodeLabel[node.Id] = outLbl;
                continue;
            }

            // Multi-input merge node (concat, hstack, vstack, overlay, xstack, amix)
            var inPorts = node.InputPorts
                .Where(p => p.DataType == seg.InputTypes.FirstOrDefault())
                .OrderBy(p => p.Name)
                .ToList();

            if (inPorts.Count >= 2)
            {
                var inputs = new List<string>();
                foreach (var port in inPorts)
                {
                    var conn = graph.Connections.FirstOrDefault(c => c.TargetNodeId == node.Id && c.TargetPortId == port.Id);
                    if (conn == null) continue;

                    if (inputMap.TryGetValue(conn.SourceNodeId, out var idx))
                        inputs.Add($"{idx}:v");
                    else if (nodeLabel.TryGetValue(conn.SourceNodeId, out var label))
                        inputs.Add(label);
                }

                if (inputs.Count < 2) continue;

                var filter = BuildNodeFilter(node, seg.InputTypes.FirstOrDefault());
                var outLbl = i == seg.Nodes.Count - 1 ? seg.OutputLabel : $"l{labelIdx++}";

                parts.Add($"[{string.Join("][", inputs)}]{filter}[{outLbl}]");
                nodeLabel[node.Id] = outLbl;
            }
            else
            {
                // Determine input label
                string inLabel;
                if (i == 0)
                {
                    inLabel = seg.InputLabels.FirstOrDefault() ?? "0:v";
                }
                else
                {
                    inLabel = nodeLabel.GetValueOrDefault(seg.Nodes[i - 1].Id, seg.InputLabels.FirstOrDefault() ?? "0:v");
                }

                var filter = BuildNodeFilter(node, seg.InputTypes.FirstOrDefault());
                var outLbl = i == seg.Nodes.Count - 1 ? seg.OutputLabel : $"l{labelIdx++}";

                if (string.IsNullOrEmpty(filter))
                {
                    // Pass-through — propagate input label
                    nodeLabel[node.Id] = inLabel;
                    if (i == seg.Nodes.Count - 1)
                        parts.Add($"[{inLabel}]null[{outLbl}]");
                }
                else
                {
                    parts.Add($"[{inLabel}]{filter}[{outLbl}]");
                    nodeLabel[node.Id] = outLbl;
                }
            }
        }
    }

    // ============================================================
    //  SubGraph inline expansion
    // ============================================================

    /// <summary>Check whether the node already has a pre-computed filter string.</summary>
    private static bool HasPrecomputedFilter(WorkflowNode node, PortDataType dataType)
    {
        var key = dataType == PortDataType.Audio ? "_audio_filter" : "_video_filter";
        return node.Parameters.TryGetValue(key, out var val) && !string.IsNullOrEmpty(val);
    }

    /// <summary>Collect the input labels feeding into a given node for a specific data type.</summary>
    private static List<string> CollectNodeInputLabels(WorkflowNode node, WorkflowGraph graph,
        Dictionary<string, int> inputMap, Dictionary<string, string> nodeLabel, PortDataType dataType)
    {
        var labels = new List<string>();
        foreach (var port in node.InputPorts.OrderBy(p => p.Name))
        {
            if (port.DataType != dataType) continue;
            var conn = graph.Connections.FirstOrDefault(c =>
                c.TargetNodeId == node.Id && c.TargetPortId == port.Id);
            if (conn == null) continue;

            if (inputMap.TryGetValue(conn.SourceNodeId, out var idx))
                labels.Add($"{idx}:v");
            else if (nodeLabel.TryGetValue(conn.SourceNodeId, out var lbl))
                labels.Add(lbl);
        }
        return labels;
    }

    /// <summary>
    /// Expand a node's SubGraph into filter_complex parts.
    /// Maps the node's incoming labels to the subgraph's external_input nodes,
    /// walks through internal processing, and routes external_output to the outer label.
    /// </summary>
    private void ExpandSubgraph(WorkflowNode node, List<string> inputLabels, PortDataType dataType,
        List<string> parts, string outerOutputLabel, ref int labelIdx)
    {
        var sg = node.SubGraph!;

        // ── Build connection lookup ──
        var connectedIds = new HashSet<string>();
        foreach (var c in sg.Connections)
        {
            connectedIds.Add(c.SourceNodeId);
            connectedIds.Add(c.TargetNodeId);
        }

        // ── Map input boundary nodes: prefer external_input, fall back to Input category ──
        var boundaryInputs = sg.Nodes
            .Where(n => n.NodeType == "external_input" || (n.Category == NodeCategory.Input && connectedIds.Contains(n.Id)))
            .OrderBy(n => n.NodeType == "external_input" ? 0 : 1) // external_input first
            .ThenBy(n => n.DisplayName)
            .ToList();

        var inputLabelMap = new Dictionary<string, string>(); // boundaryInputNodeId → label
        for (int k = 0; k < Math.Min(boundaryInputs.Count, inputLabels.Count); k++)
            inputLabelMap[boundaryInputs[k].Id] = inputLabels[k];

        // Fallback: assign 0:v style labels for unmatched boundary inputs
        int fallbackIdx = 0;
        foreach (var bi in boundaryInputs)
        {
            if (!inputLabelMap.ContainsKey(bi.Id))
                inputLabelMap[bi.Id] = $"{fallbackIdx++}:v";
        }

        // ── Find output boundary nodes: prefer external_output, fall back to Output category ──
        var boundaryOutputs = sg.Nodes
            .Where(n => n.NodeType == "external_output" || (n.Category == NodeCategory.Output && connectedIds.Contains(n.Id)))
            .OrderBy(n => n.NodeType == "external_output" ? 0 : 1)
            .ThenBy(n => n.DisplayName)
            .ToList();

        // ── Per-data-type label tracking ──
        var subLabel = new Dictionary<string, string>(); // internal node id → label
        var subLabelIdx = labelIdx + 100; // offset to avoid collisions with outer labels

        foreach (var bOut in boundaryOutputs)
        {
            foreach (var inPort in bOut.InputPorts.Where(p => p.DataType == dataType))
            {
                var conn = sg.Connections.FirstOrDefault(c =>
                    c.TargetNodeId == bOut.Id && c.TargetPortId == inPort.Id);
                if (conn == null) continue;

                // Walk backward from this connection and build the chain
                var chainIds = new List<string>();
                CollectSubChainBackward(conn.SourceNodeId, sg, connectedIds, chainIds, inputLabelMap.Keys.ToHashSet());
                chainIds.Reverse();

                string prevLabel;
                if (chainIds.Count > 0)
                {
                    // First node in chain: find its input coming from an external_input
                    var first = chainIds[0];
                    var inConn = sg.Connections.FirstOrDefault(c => c.TargetNodeId == first);
                    if (inConn != null && inputLabelMap.TryGetValue(inConn.SourceNodeId, out var extLbl))
                        prevLabel = extLbl;
                    else
                        prevLabel = inputLabels.FirstOrDefault() ?? "0:v";
                }
                else
                {
                    // Direct connection: boundary input → boundary output
                    var dirConn = sg.Connections.FirstOrDefault(c =>
                        c.TargetNodeId == bOut.Id && c.TargetPortId == inPort.Id);
                    if (dirConn != null && inputLabelMap.TryGetValue(dirConn.SourceNodeId, out var extLbl))
                        parts.Add($"[{extLbl}]null[{outerOutputLabel}]");
                    continue;
                }

                var processed = new HashSet<string>();
                for (int ci = 0; ci < chainIds.Count; ci++)
                {
                    var cnId = chainIds[ci];
                    if (!processed.Add(cnId)) continue; // skip nodes already visited via another path
                    var cn = sg.Nodes.First(n => n.Id == cnId);
                    var filter = BuildNodeFilter(cn, dataType);
                    var outLbl = ci == chainIds.Count - 1 ? outerOutputLabel : $"s{subLabelIdx++}";

                    // Check for multi-input nodes inside the subgraph
                    var subInPorts = cn.InputPorts.Where(p => p.DataType == dataType).ToList();
                    if (subInPorts.Count >= 2)
                    {
                        var subInputs = new List<string>();
                        foreach (var port in subInPorts)
                        {
                            var pConn = sg.Connections.FirstOrDefault(c =>
                                c.TargetNodeId == cnId && c.TargetPortId == port.Id);
                            if (pConn == null) continue;
                            if (inputLabelMap.TryGetValue(pConn.SourceNodeId, out var extLbl2))
                                subInputs.Add(extLbl2);
                            else if (subLabel.TryGetValue(pConn.SourceNodeId, out var intLbl2))
                                subInputs.Add(intLbl2);
                        }
                        if (subInputs.Count >= 2)
                        {
                            parts.Add($"[{string.Join("][", subInputs)}]{filter}[{outLbl}]");
                            subLabel[cnId] = outLbl;
                            prevLabel = outLbl;
                            continue;
                        }
                    }

                    // Single-input node — resolve input from its actual upstream source
                    string inLabel = prevLabel; // fallback
                    var inConn = sg.Connections.FirstOrDefault(c => c.TargetNodeId == cnId);
                    if (inConn != null)
                    {
                        if (inputLabelMap.TryGetValue(inConn.SourceNodeId, out var extLbl))
                            inLabel = extLbl;
                        else if (subLabel.TryGetValue(inConn.SourceNodeId, out var intLbl))
                            inLabel = intLbl;
                    }

                    if (string.IsNullOrEmpty(filter))
                    {
                        subLabel[cnId] = inLabel;
                        if (ci == chainIds.Count - 1)
                            parts.Add($"[{inLabel}]null[{outLbl}]");
                    }
                    else
                    {
                        parts.Add($"[{inLabel}]{filter}[{outLbl}]");
                        subLabel[cnId] = outLbl;
                        prevLabel = outLbl;
                    }
                }
            }
        }

        labelIdx = subLabelIdx - 100; // not strictly needed but keeps labels bounded
    }

    /// <summary>Walk backward from a node, collecting processing nodes in reverse order.</summary>
    private static void CollectSubChainBackward(string nodeId, WorkflowGraph graph,
        HashSet<string> connectedIds, List<string> collected, HashSet<string> stopIds)
    {
        if (stopIds.Contains(nodeId) || !connectedIds.Contains(nodeId))
            return;

        var node = graph.Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node == null || node.Category == NodeCategory.ExternalInterface)
            return;

        collected.Add(nodeId);

        // Follow the FIRST matching incoming connection per data type (linear chain)
        var incoming = graph.Connections
            .Where(c => c.TargetNodeId == nodeId)
            .ToList();

        foreach (var conn in incoming)
        {
            if (stopIds.Contains(conn.SourceNodeId)) continue;
            CollectSubChainBackward(conn.SourceNodeId, graph, connectedIds, collected, stopIds);
        }
    }

    // ============================================================
    //  Simple chain (no filter_complex needed)
    // ============================================================

    private void AppendSimpleChain(StringBuilder sb, LinearSegment seg)
    {
        var vfParts = new List<string>();
        var afParts = new List<string>();

        foreach (var node in seg.Nodes)
        {
            var vf = BuildNodeFilter(node, PortDataType.Video);
            var af = BuildNodeFilter(node, PortDataType.Audio);

            if (!string.IsNullOrEmpty(vf)) vfParts.Add(vf);
            if (!string.IsNullOrEmpty(af)) afParts.Add(af);
        }

        if (vfParts.Count > 0)
            sb.Append($"-vf \"{EscapeFilter(string.Join(",", vfParts))}\" ");
        if (afParts.Count > 0)
            sb.Append($"-af \"{EscapeFilter(string.Join(",", afParts))}\" ");
    }

    // ============================================================
    //  Direct -map
    // ============================================================

    private static void AppendDirectMap(StringBuilder sb, WorkflowNode outputNode, WorkflowGraph graph, Dictionary<string, int> inputMap)
    {
        var hasMap = false;
        foreach (var inputPort in outputNode.InputPorts)
        {
            var conn = graph.Connections.FirstOrDefault(c => c.TargetNodeId == outputNode.Id && c.TargetPortId == inputPort.Id);
            if (conn == null) continue;

            var inputNodeId = FindInputNode(conn.SourceNodeId, graph);
            if (inputNodeId == null || !inputMap.TryGetValue(inputNodeId, out var idx)) continue;

            var streamType = inputPort.DataType switch
            {
                PortDataType.Video => "v",
                PortDataType.Audio => "a",
                _ => ""
            };
            if (!string.IsNullOrEmpty(streamType))
            {
                sb.Append($"-map {idx}:{streamType} ");
                hasMap = true;
            }
        }

        if (!hasMap) sb.Append("-map 0 ");
    }

    private static string? FindInputNode(string nodeId, WorkflowGraph graph)
    {
        var node = graph.Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node == null) return null;
        if (node.Category == NodeCategory.Input) return node.Id;

        var incoming = graph.Connections.FirstOrDefault(c => c.TargetNodeId == nodeId);
        if (incoming != null)
            return FindInputNode(incoming.SourceNodeId, graph);

        return null;
    }

    // ============================================================
    //  Per-node filter strings
    // ============================================================

    private static string BuildNodeFilter(WorkflowNode node, PortDataType context)
    {
        // Published nodes: pre-computed filter from sub-workflow expansion
        if (node.NodeType.StartsWith("published:"))
        {
            var key = context == PortDataType.Audio ? "_audio_filter" : "_video_filter";
            return node.Parameters.GetValueOrDefault(key, "");
        }

        // Custom nodes: expand filter template with parameter values
        if (node.NodeType.StartsWith("custom:"))
        {
            var template = node.Parameters.GetValueOrDefault("_filter_template", "");
            if (string.IsNullOrEmpty(template)) return "";
            return SubstituteParams(template, node.Parameters);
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
                _ => "transpose=1"
            },
            "fps" => $"fps={node.Parameters.GetValueOrDefault("fps", "30")}",
            "eq" => BuildEqFilter(node),
            "pad" => $"pad={node.Parameters.GetValueOrDefault("width", "1920")}:{node.Parameters.GetValueOrDefault("height", "1080")}:{node.Parameters.GetValueOrDefault("x", "0")}:{node.Parameters.GetValueOrDefault("y", "0")}:{node.Parameters.GetValueOrDefault("color", "black")}",
            "reverse" => context == PortDataType.Audio ? "areverse" : "reverse",
            "loudnorm" => $"loudnorm=I={node.Parameters.GetValueOrDefault("target", "-23")}:LRA=7:TP=-2",
            "adelay" => $"adelay={node.Parameters.GetValueOrDefault("delay", "0")}|{node.Parameters.GetValueOrDefault("delay", "0")}",
            "hstack" => $"hstack=inputs={node.Parameters.GetValueOrDefault("inputs", "2")}",
            "vstack" => $"vstack=inputs={node.Parameters.GetValueOrDefault("inputs", "2")}",
            "overlay" => $"overlay=x={node.Parameters.GetValueOrDefault("x", "0")}:y={node.Parameters.GetValueOrDefault("y", "0")}",
            "xstack" => $"xstack=inputs={node.Parameters.GetValueOrDefault("inputs", "2")}:grid={node.Parameters.GetValueOrDefault("grid", "2x1")}",
            "amix" => $"amix=inputs={node.Parameters.GetValueOrDefault("inputs", "2")}",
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

    // ============================================================
    //  Parameter substitution for custom nodes
    // ============================================================

    private static readonly Regex _paramRegex =
        new(@"\{(\w+)\}", RegexOptions.Compiled);

    private static string SubstituteParams(string template, Dictionary<string, string> parameters)
    {
        return _paramRegex.Replace(template, m =>
            parameters.TryGetValue(m.Groups[1].Value, out var val) ? val : m.Value);
    }

    // ============================================================
    //  Helpers
    // ============================================================

    private static string EscapePath(string path) => path.Replace("\"", "\\\"");
    private static string EscapeFilter(string filter) => filter.Replace("\"", "\\\"");
}

public record OutputFormatInfo(string Extension, string DefaultCodec);

public static class OutputFormatCatalog
{
    public static Dictionary<string, OutputFormatInfo> GetFormats(string nodeType) => nodeType switch
    {
        "file_output" => new()
        {
            ["MP4"] = new("mp4", "libx264"),
            ["MKV"] = new("mkv", "libx264"),
            ["MOV"] = new("mov", "libx264"),
            ["AVI"] = new("avi", "mpeg4"),
            ["WebM"] = new("webm", "libvpx-vp9"),
        },
        "audio_output" => new()
        {
            ["M4A"] = new("m4a", "aac"),
            ["MP3"] = new("mp3", "libmp3lame"),
            ["WAV"] = new("wav", "pcm_s16le"),
            ["FLAC"] = new("flac", "flac"),
            ["OGG"] = new("ogg", "libvorbis"),
        },
        "image_output" => new()
        {
            ["PNG"] = new("png", "png"),
            ["JPG"] = new("jpg", "mjpeg"),
            ["WebP"] = new("webp", "libwebp"),
        },
        _ => new()
    };
}
