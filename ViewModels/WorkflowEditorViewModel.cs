using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluFlowMedia.Models;
using FluFlowMedia.Services;

namespace FluFlowMedia.ViewModels;

public partial class WorkflowEditorViewModel : ObservableObject
{
    private readonly WorkflowProfileService _profileService;
    private readonly WorkflowExecutionService _executionService;
    private readonly FfmpegService _ffmpegService;
    private readonly DialogService _dialog;
    private readonly FfmpegCommandBuilder _commandBuilder;
    private readonly LocalizationService _loc;
    private readonly CustomNodeTemplateService _customNodeService;

    [ObservableProperty]
    public partial ObservableCollection<WorkflowNode> Nodes { get; set; } = new();

    [ObservableProperty]
    public partial ObservableCollection<NodeConnection> Connections { get; set; } = new();

    [ObservableProperty]
    public partial WorkflowNode? SelectedNode { get; set; }

    [ObservableProperty]
    public partial WorkflowProfile? CurrentProfile { get; set; }

    [ObservableProperty]
    public partial string ProfileName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double CanvasScale { get; set; } = 1.0;

    [ObservableProperty]
    public partial string GeneratedCommand { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsExecuting { get; set; }

    [ObservableProperty]
    public partial double ExecutionProgress { get; set; }

    [ObservableProperty]
    public partial string ExecutionStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? ActiveConnectionSourcePortId { get; set; }

    [ObservableProperty]
    public partial ObservableCollection<QuickParameter> QuickParameters { get; set; } = new();

    [ObservableProperty]
    public partial bool IsPublishedAsNode { get; set; }

    public ObservableCollection<NodeTemplate> AvailableNodeTypes { get; } = new();

    public List<NodeTemplate> InputNodeTypes => AvailableNodeTypes.Where(t => t.Category == NodeCategory.Input).ToList();
    public List<NodeTemplate> ProcessingNodeTypes => AvailableNodeTypes.Where(t => t.Category == NodeCategory.Processing).ToList();
    public List<NodeTemplate> OutputNodeTypes => AvailableNodeTypes.Where(t => t.Category == NodeCategory.Output).ToList();
    public List<NodeTemplate> PublishedNodeTypes => AvailableNodeTypes.Where(t => t.Category == NodeCategory.Published).ToList();
    public List<NodeTemplate> CustomNodeTypes => AvailableNodeTypes.Where(t => t.Category == NodeCategory.Custom).ToList();
    public List<NodeTemplate> ExternalInterfaceNodeTypes => AvailableNodeTypes.Where(t => t.Category == NodeCategory.ExternalInterface).ToList();

    public LocalizationService Loc => _loc;

    public WorkflowEditorViewModel(
        WorkflowProfileService profileService,
        WorkflowExecutionService executionService,
        FfmpegService ffmpegService,
        DialogService dialog,
        FfmpegCommandBuilder commandBuilder,
        LocalizationService loc,
        CustomNodeTemplateService customNodeService)
    {
        _profileService = profileService;
        _executionService = executionService;
        _ffmpegService = ffmpegService;
        _dialog = dialog;
        _commandBuilder = commandBuilder;
        _loc = loc;
        _customNodeService = customNodeService;

        ProfileName = _loc["Editor_Untitled"];
        AvailableNodeTypes = new ObservableCollection<NodeTemplate>(NodeTemplateCatalog.CreateAll(loc));

        _loc.LanguageChanged += OnLanguageChanged;
    }

    public async Task InitializeAsync()
    {
        await RefreshCustomNodesAsync();
        await RefreshPublishedNodesAsync();
    }

    private async void OnLanguageChanged(string lang)
    {
        // Preserve published and custom templates
        var published = AvailableNodeTypes.Where(t => t.Category == NodeCategory.Published).ToList();
        var custom = AvailableNodeTypes.Where(t => t.Category == NodeCategory.Custom).ToList();
        AvailableNodeTypes.Clear();
        foreach (var t in NodeTemplateCatalog.CreateAll(_loc))
            AvailableNodeTypes.Add(t);
        foreach (var t in published)
            AvailableNodeTypes.Add(t);
        foreach (var t in custom)
            AvailableNodeTypes.Add(t);
        OnPropertyChanged(nameof(PublishedNodeTypes));
        OnPropertyChanged(nameof(CustomNodeTypes));

        // Refresh all existing nodes' display names
        var templates = AvailableNodeTypes.ToDictionary(t => t.NodeType);
        foreach (var node in Nodes)
        {
            if (templates.TryGetValue(node.NodeType, out var template))
                node.DisplayName = template.DisplayName;

            // Skip port name localization for custom, published, and external interface nodes
            if (node.NodeType.StartsWith("custom:") || node.NodeType.StartsWith("published:") || node.Category == NodeCategory.ExternalInterface)
                continue;

            foreach (var port in node.InputPorts)
                port.Name = GetLocalizedPortName(port.DataType);
            foreach (var port in node.OutputPorts)
                port.Name = GetLocalizedPortName(port.DataType);
        }

        // Refresh Editor_Untitled if profile name is still default
        if (CurrentProfile == null)
            ProfileName = _loc["Editor_Untitled"];
    }

    private string GetLocalizedPortName(PortDataType dataType) => dataType switch
    {
        PortDataType.Video => _loc["Port_Video"],
        PortDataType.Audio => _loc["Port_Audio"],
        _ => dataType.ToString()
    };

    public async Task RefreshPublishedNodesAsync()
    {
        // Remove existing published templates
        var existing = AvailableNodeTypes.Where(t => t.Category == NodeCategory.Published).ToList();
        foreach (var t in existing)
            AvailableNodeTypes.Remove(t);

        var published = await _profileService.LoadPublishedProfilesAsync();
        foreach (var profile in published)
        {
            // Auto-detect ports from external interface nodes, or fallback to input/output nodes
            var inputPorts = AutoDetectInputPorts(profile.Graph);
            var outputPorts = AutoDetectOutputPorts(profile.Graph);

            var template = new NodeTemplate
            {
                NodeType = $"published:{profile.Id}",
                DisplayName = profile.Name,
                Category = NodeCategory.Published,
                Description = profile.Description,
                IconGlyph = "",
                DefaultInputPorts = inputPorts,
                DefaultOutputPorts = outputPorts,
                DefaultParameters = new Dictionary<string, string>(
                    profile.QuickParameters.ToDictionary(q => q.DisplayName, q => q.Value))
            };

            AvailableNodeTypes.Add(template);
        }

        OnPropertyChanged(nameof(PublishedNodeTypes));
    }

    private static List<NodePort> AutoDetectInputPorts(WorkflowGraph graph)
    {
        return graph.Nodes.Where(n => n.NodeType == "external_input")
            .SelectMany(n => n.OutputPorts)
            .Select(p => new NodePort { Name = p.Name, Direction = PortDirection.Input, DataType = p.DataType })
            .ToList();
    }

    private static List<NodePort> AutoDetectOutputPorts(WorkflowGraph graph)
    {
        return graph.Nodes.Where(n => n.NodeType == "external_output")
            .SelectMany(n => n.InputPorts)
            .Select(p => new NodePort { Name = p.Name, Direction = PortDirection.Output, DataType = p.DataType })
            .ToList();
    }

    public async Task RefreshCustomNodesAsync()
    {
        var existing = AvailableNodeTypes.Where(t => t.Category == NodeCategory.Custom).ToList();
        foreach (var t in existing)
            AvailableNodeTypes.Remove(t);

        var custom = await _customNodeService.LoadAllAsync();
        foreach (var t in custom)
        {
            t.Category = NodeCategory.Custom;
            AvailableNodeTypes.Add(t);
        }

        OnPropertyChanged(nameof(CustomNodeTypes));
    }

    [RelayCommand]
    private async Task CreateCustomNode()
    {
        var editorVm = new CustomNodeEditorViewModel(_loc, _customNodeService);
        var editor = new CustomNodeEditorDialog(editorVm, _loc, _dialog);
        var window = App.Current is App app ? app.ActiveWindow : null;

        var result = await editor.ShowAsync(window);
        if (result != null && await result.SaveAsync())
            await RefreshCustomNodesAsync();
    }

    [RelayCommand]
    private async Task EditCustomNode(string nodeType)
    {
        var template = AvailableNodeTypes.FirstOrDefault(t => t.NodeType == nodeType);
        if (template == null) return;

        var editorVm = new CustomNodeEditorViewModel(_loc, _customNodeService);
        editorVm.LoadTemplate(template);
        var editor = new CustomNodeEditorDialog(editorVm, _loc, _dialog);
        var window = App.Current is App app ? app.ActiveWindow : null;

        var result = await editor.ShowAsync(window);
        if (result != null && await result.SaveAsync())
            await RefreshCustomNodesAsync();
    }

    [RelayCommand]
    private async Task DeleteCustomNode(string nodeType)
    {
        var template = AvailableNodeTypes.FirstOrDefault(t => t.NodeType == nodeType);
        if (template == null) return;

        var confirm = await _dialog.ShowConfirmAsync(
            _loc["CustomNode_DeleteConfirm.Title"],
            _loc["CustomNode_DeleteConfirm.Message"]);
        if (!confirm) return;

        await _customNodeService.DeleteAsync(nodeType);
        await RefreshCustomNodesAsync();
    }

    public void LoadProfile(WorkflowProfile profile)
    {
        CurrentProfile = profile;
        ProfileName = profile.Name;
        IsPublishedAsNode = profile.IsPublishedAsNode;
        Nodes.Clear();
        Connections.Clear();
        QuickParameters.Clear();
        foreach (var node in profile.Graph.Nodes)
            Nodes.Add(node);
        foreach (var conn in profile.Graph.Connections)
            Connections.Add(conn);
        foreach (var qp in profile.QuickParameters)
            QuickParameters.Add(qp);
        RefreshLoadedNodesLocalization();
        UpdateGeneratedCommand();
        OnPropertyChanged(nameof(Nodes));
        OnPropertyChanged(nameof(Connections));
    }

    private void RefreshLoadedNodesLocalization()
    {
        var templates = AvailableNodeTypes.ToDictionary(t => t.NodeType);
        foreach (var node in Nodes)
        {
            if (templates.TryGetValue(node.NodeType, out var template))
                node.DisplayName = template.DisplayName;

            if (node.NodeType.StartsWith("custom:") || node.NodeType.StartsWith("published:") || node.Category == NodeCategory.ExternalInterface)
                continue;

            foreach (var port in node.InputPorts)
                port.Name = GetLocalizedPortName(port.DataType);
            foreach (var port in node.OutputPorts)
                port.Name = GetLocalizedPortName(port.DataType);
        }
    }

    [RelayCommand]
    private async Task AddNode(string nodeType)
    {
        if (!await CheckDependencyAsync(nodeType)) return;
        await AddNodeInternalAsync(nodeType);
    }

    private async Task<bool> CheckDependencyAsync(string nodeType)
    {
        if (!nodeType.StartsWith("published:")) return true;
        if (CurrentProfile == null) return true;

        var targetId = nodeType.Substring("published:".Length);
        if (targetId == CurrentProfile.Id)
        {
            await _dialog.ShowMessageAsync(_loc["Home_Error"], _loc["Dependency_SelfReference"]);
            return false;
        }

        var visited = new HashSet<string>();
        if (await HasDependencyOnAsync(targetId, CurrentProfile.Id, visited))
        {
            var template = AvailableNodeTypes.FirstOrDefault(t => t.NodeType == nodeType);
            var nodeName = template?.DisplayName ?? targetId;
            await _dialog.ShowMessageAsync(_loc["Home_Error"],
                string.Format(_loc["Dependency_Circular"], nodeName, ProfileName));
            return false;
        }

        return true;
    }

    private async Task<bool> HasDependencyOnAsync(string profileId, string targetId, HashSet<string> visited)
    {
        if (!visited.Add(profileId)) return false;
        if (profileId == targetId) return true;

        var allProfiles = await _profileService.LoadAllProfilesAsync();
        var profile = allProfiles.FirstOrDefault(p => p.Id == profileId);
        if (profile == null) return false;

        foreach (var node in profile.Graph.Nodes)
        {
            if (node.NodeType.StartsWith("published:"))
            {
                var depId = node.NodeType.Substring("published:".Length);
                if (await HasDependencyOnAsync(depId, targetId, visited))
                    return true;
            }
        }

        return false;
    }

    private async Task AddNodeInternalAsync(string nodeType)
    {
        var template = AvailableNodeTypes.FirstOrDefault(t => t.NodeType == nodeType);
        if (template == null) return;

        var node = new WorkflowNode
        {
            NodeType = template.NodeType,
            DisplayName = template.DisplayName,
            Category = template.Category,
            InputPorts = new ObservableCollection<NodePort>(template.DefaultInputPorts.Select(p => new NodePort
            {
                Name = p.Name,
                Direction = p.Direction,
                DataType = p.DataType,
                ParentNodeId = ""
            })),
            OutputPorts = new ObservableCollection<NodePort>(template.DefaultOutputPorts.Select(p => new NodePort
            {
                Name = p.Name,
                Direction = p.Direction,
                DataType = p.DataType,
                ParentNodeId = ""
            })),
            Parameters = new Dictionary<string, string>(template.DefaultParameters),
            CanvasX = 200 + Nodes.Count * 40,
            CanvasY = 100 + Nodes.Count * 30
        };

        // Store filter template and version snapshot for custom nodes
        if (!string.IsNullOrEmpty(template.FilterTemplate))
            node.Parameters["_filter_template"] = template.FilterTemplate;
        if (!string.IsNullOrEmpty(template.Version))
            node.Parameters["_template_version"] = template.Version;

        foreach (var port in node.InputPorts) port.ParentNodeId = node.Id;
        foreach (var port in node.OutputPorts) port.ParentNodeId = node.Id;

        // Pre-compute filter chain for published nodes
        if (node.NodeType.StartsWith("published:"))
            await PreparePublishedNodeAsync(node);

        Nodes.Add(node);
        UpdateGeneratedCommand();
    }

    private async Task PreparePublishedNodeAsync(WorkflowNode node)
    {
        var profileId = node.NodeType.Substring("published:".Length);
        var allProfiles = await _profileService.LoadAllProfilesAsync();
        var profile = allProfiles.FirstOrDefault(p => p.Id == profileId);
        if (profile == null) return;

        // Store the sub-graph so the command builder can use it directly
        node.SubGraph = profile.Graph;

        // Recursively prepare nested published nodes first
        await PrepareNestedPublishedNodesAsync(profile.Graph, allProfiles);

        foreach (var dataType in new[] { PortDataType.Video, PortDataType.Audio })
        {
            var filters = CollectSubgraphFilters(profile.Graph, dataType);
            if (filters.Count > 0)
            {
                var key = dataType == PortDataType.Audio ? "_audio_filter" : "_video_filter";
                node.Parameters[key] = string.Join(",", filters);
            }
        }
    }

    private async Task PrepareNestedPublishedNodesAsync(WorkflowGraph graph, List<WorkflowProfile> allProfiles)
    {
        foreach (var n in graph.Nodes)
        {
            if (!n.NodeType.StartsWith("published:")) continue;
            // Skip if already has pre-computed filters
            if (n.Parameters.ContainsKey("_video_filter") || n.Parameters.ContainsKey("_audio_filter"))
                continue;

            var nestedId = n.NodeType.Substring("published:".Length);
            var nestedProfile = allProfiles.FirstOrDefault(p => p.Id == nestedId);
            if (nestedProfile == null) continue;

            // Store the sub-graph for nested nodes too
            n.SubGraph = nestedProfile.Graph;

            // Recursively handle deeper nesting
            await PrepareNestedPublishedNodesAsync(nestedProfile.Graph, allProfiles);

            foreach (var dataType in new[] { PortDataType.Video, PortDataType.Audio })
            {
                var filters = CollectSubgraphFilters(nestedProfile.Graph, dataType);
                if (filters.Count > 0)
                {
                    var key = dataType == PortDataType.Audio ? "_audio_filter" : "_video_filter";
                    n.Parameters[key] = string.Join(",", filters);
                }
            }
        }
    }

    // Collect simple linear filter chain from sub-workflow graph for a given data type.
    // Returns empty list if the sub-workflow has branches, concat, or multiple paths.
    private List<string> CollectSubgraphFilters(WorkflowGraph graph, PortDataType dataType)
    {
        // Prefer external_output nodes; fall back to regular Output nodes
        var outputNodes = graph.Nodes.Where(n => n.NodeType == "external_output").ToList();
        if (outputNodes.Count == 0)
            outputNodes = graph.Nodes.Where(n => n.Category == NodeCategory.Output).ToList();
        if (outputNodes.Count == 0) return new List<string>();

        // Only handle simple linear chains (skip boundary nodes: ExternalInterface, Input, Output)
        foreach (var n in graph.Nodes.Where(n => n.Category != NodeCategory.ExternalInterface
                                                  && n.Category != NodeCategory.Input
                                                  && n.Category != NodeCategory.Output))
        {
            if (n.NodeType == "concat") return new List<string>();
            int inCount = graph.Connections.Count(c => c.TargetNodeId == n.Id);
            int outCount = graph.Connections.Count(c => c.SourceNodeId == n.Id);
            if (inCount > 1 || outCount > 1) return new List<string>();
        }

        var filters = new List<string>();
        var visited = new HashSet<string>();

        foreach (var outputNode in outputNodes)
        {
            foreach (var inputPort in outputNode.InputPorts)
            {
                if (inputPort.DataType != dataType) continue;
                var conn = graph.Connections.FirstOrDefault(c =>
                    c.TargetNodeId == outputNode.Id && c.TargetPortId == inputPort.Id);
                if (conn == null) continue;
                CollectFiltersBackward(conn.SourceNodeId, graph, dataType, visited, filters);
            }
        }

        filters.Reverse();
        return filters;
    }

    private void CollectFiltersBackward(string nodeId, WorkflowGraph graph,
        PortDataType dataType, HashSet<string> visited, List<string> filters)
    {
        if (!visited.Add(nodeId)) return;

        var node = graph.Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node == null) return;

        // Stop at input boundary nodes
        if (node.NodeType == "external_input" || node.Category == NodeCategory.Input) return;

        if (node.Category is NodeCategory.Processing or NodeCategory.Published or NodeCategory.Custom)
        {
            var filter = _commandBuilder.GetNodeFilter(node, dataType);
            if (!string.IsNullOrEmpty(filter))
                filters.Add(filter);
        }

        // Walk backward along the first matching incoming connection (linear chain)
        foreach (var inputPort in node.InputPorts)
        {
            if (inputPort.DataType != dataType) continue;
            var conn = graph.Connections.FirstOrDefault(c =>
                c.TargetNodeId == nodeId && c.TargetPortId == inputPort.Id);
            if (conn != null)
            {
                CollectFiltersBackward(conn.SourceNodeId, graph, dataType, visited, filters);
                break; // Linear chain: only one path per data type
            }
        }
    }

    public async Task AddNodeAt(string nodeType, double x, double y)
    {
        if (!await CheckDependencyAsync(nodeType)) return;
        var template = AvailableNodeTypes.FirstOrDefault(t => t.NodeType == nodeType);
        if (template == null) return;

        var node = new WorkflowNode
        {
            NodeType = template.NodeType,
            DisplayName = template.DisplayName,
            Category = template.Category,
            InputPorts = new ObservableCollection<NodePort>(template.DefaultInputPorts.Select(p => new NodePort
            {
                Name = p.Name,
                Direction = p.Direction,
                DataType = p.DataType,
                ParentNodeId = ""
            })),
            OutputPorts = new ObservableCollection<NodePort>(template.DefaultOutputPorts.Select(p => new NodePort
            {
                Name = p.Name,
                Direction = p.Direction,
                DataType = p.DataType,
                ParentNodeId = ""
            })),
            Parameters = new Dictionary<string, string>(template.DefaultParameters),
            CanvasX = Math.Clamp(x - 90, 0, 4000 - 240),
            CanvasY = Math.Clamp(y - 20, 0, 4000 - 120)
        };

        if (!string.IsNullOrEmpty(template.FilterTemplate))
            node.Parameters["_filter_template"] = template.FilterTemplate;
        if (!string.IsNullOrEmpty(template.Version))
            node.Parameters["_template_version"] = template.Version;

        foreach (var port in node.InputPorts) port.ParentNodeId = node.Id;
        foreach (var port in node.OutputPorts) port.ParentNodeId = node.Id;

        // Pre-compute filter chain for published nodes
        if (node.NodeType.StartsWith("published:"))
            await PreparePublishedNodeAsync(node);

        Nodes.Add(node);
        UpdateGeneratedCommand();
    }

    [RelayCommand]
    private void RemoveNode(string nodeId)
    {
        var node = Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node == null) return;

        var toRemove = Connections.Where(c => c.SourceNodeId == nodeId || c.TargetNodeId == nodeId).ToList();
        foreach (var conn in toRemove)
        {
            Connections.Remove(conn);
            ResetPortConnection(conn.SourceNodeId, conn.SourcePortId);
            ResetPortConnection(conn.TargetNodeId, conn.TargetPortId);
        }

        Nodes.Remove(node);
        var relatedQps = QuickParameters.Where(q => q.SourceNodeId == nodeId).ToList();
        foreach (var qp in relatedQps)
            QuickParameters.Remove(qp);
        if (SelectedNode == node) SelectedNode = null;
        UpdateGeneratedCommand();
    }

    [RelayCommand]
    private void SelectNode(WorkflowNode node)
    {
        SelectedNode = node;
    }

    [RelayCommand]
    private void ClearSelection()
    {
        SelectedNode = null;
    }

    [RelayCommand]
    private void StartConnection(string portId)
    {
        ActiveConnectionSourcePortId = portId;
    }

    [RelayCommand]
    private void CompleteConnection(string targetPortId)
    {
        if (string.IsNullOrEmpty(ActiveConnectionSourcePortId))
            return;

        var sourcePort = FindPort(ActiveConnectionSourcePortId);
        var targetPort = FindPort(targetPortId);

        if (sourcePort == null || targetPort == null) return;
        if (sourcePort.Direction == targetPort.Direction) return;
        if (sourcePort.ParentNodeId == targetPort.ParentNodeId) return;

        if (sourcePort.Direction == PortDirection.Input)
            (sourcePort, targetPort) = (targetPort, sourcePort);

        if (sourcePort.DataType != targetPort.DataType) return;

        var existing = Connections.Where(c =>
            c.SourcePortId == sourcePort.Id || c.TargetPortId == targetPort.Id ||
            c.SourcePortId == targetPort.Id || c.TargetPortId == sourcePort.Id).ToList();
        foreach (var conn in existing)
        {
            ResetPortConnection(conn.SourceNodeId, conn.SourcePortId);
            ResetPortConnection(conn.TargetNodeId, conn.TargetPortId);
            Connections.Remove(conn);
        }

        var connection = new NodeConnection
        {
            SourceNodeId = sourcePort.ParentNodeId,
            SourcePortId = sourcePort.Id,
            TargetNodeId = targetPort.ParentNodeId,
            TargetPortId = targetPort.Id
        };

        Connections.Add(connection);
        sourcePort.IsConnected = true;
        targetPort.IsConnected = true;

        ActiveConnectionSourcePortId = null;
        UpdateGeneratedCommand();
    }

    [RelayCommand]
    private void CancelConnection()
    {
        ActiveConnectionSourcePortId = null;
    }

    public void RemoveConnectionsForPort(string portId)
    {
        var existing = Connections.Where(c => c.SourcePortId == portId || c.TargetPortId == portId).ToList();
        foreach (var conn in existing)
        {
            ResetPortConnection(conn.SourceNodeId, conn.SourcePortId);
            ResetPortConnection(conn.TargetNodeId, conn.TargetPortId);
            Connections.Remove(conn);
        }
        UpdateGeneratedCommand();
    }

    [RelayCommand]
    private void MoveNode((string nodeId, double x, double y) move)
    {
        var node = Nodes.FirstOrDefault(n => n.Id == move.nodeId);
        if (node != null)
        {
            node.CanvasX = Math.Clamp(move.x, 0, 4000 - node.Width);
            node.CanvasY = Math.Clamp(move.y, 0, 4000 - node.Height);
        }
    }

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        if (CurrentProfile == null)
        {
            if (string.IsNullOrWhiteSpace(ProfileName) || ProfileName == _loc["Editor_Untitled"])
                ProfileName = await _dialog.ShowInputAsync(_loc["Home_SaveProfileTitle"], _loc["Home_EnterProfileName"]) ?? "";
            if (string.IsNullOrWhiteSpace(ProfileName)) return;
            CurrentProfile = _profileService.CreateNewProfile(ProfileName);
        }

        CurrentProfile.Name = ProfileName;
        CurrentProfile.Graph.Nodes = Nodes.ToList();
        CurrentProfile.Graph.Connections = Connections.ToList();
        CurrentProfile.QuickParameters = QuickParameters.ToList();

        CurrentProfile.IsPublishedAsNode = IsPublishedAsNode;
        await _profileService.SaveProfileAsync(CurrentProfile);
        await RefreshPublishedNodesAsync();
    }

    [RelayCommand]
    private async Task ExecuteWorkflowAsync()
    {
        if (IsExecuting) return;

        var ffmpegPath = _ffmpegService.GetFfmpegPath();
        if (string.IsNullOrEmpty(ffmpegPath))
        {
            await _dialog.ShowMessageAsync(_loc["Ffmpeg_Missing"], _loc["Ffmpeg_NotInstalledMessage"]);
            return;
        }

        if (!File.Exists(ffmpegPath))
        {
            await _dialog.ShowMessageAsync(_loc["Ffmpeg_Missing"], string.Format(_loc["Ffmpeg_NotFoundAt"], ffmpegPath));
            return;
        }

        var graph = new WorkflowGraph
        {
            Nodes = Nodes.ToList(),
            Connections = Connections.ToList()
        };

        IsExecuting = true;
        ExecutionProgress = 0;
        ExecutionStatus = _loc["Execution_Starting"];

        try
        {
            var progress = new Progress<ExecutionProgress>(p =>
            {
                ExecutionProgress = p.Percentage;
                ExecutionStatus = string.Format(_loc["Execution_Processing"], p.Percentage, p.Speed);
            });

            var result = await _executionService.ExecuteAsync(graph, progress);

            if (result.HasError)
                await _dialog.ShowMessageAsync(_loc["Home_Error"], result.ErrorMessage);
            else
                ExecutionStatus = _loc["Execution_Completed"];
        }
        catch (Exception ex)
        {
            await _dialog.ShowMessageAsync(_loc["Home_Error"], ex.Message);
        }
        finally
        {
            IsExecuting = false;
        }
    }

    [RelayCommand]
    private void ZoomIn()
    {
        CanvasScale = Math.Min(2.0, CanvasScale + 0.1);
    }

    [RelayCommand]
    private void ZoomOut()
    {
        CanvasScale = Math.Max(0.3, CanvasScale - 0.1);
    }

    [RelayCommand]
    private void ResetZoom()
    {
        CanvasScale = 1.0;
    }

    [RelayCommand]
    private void NewProfile()
    {
        CurrentProfile = null;
        IsPublishedAsNode = false;
        ProfileName = _loc["Editor_Untitled"];
        Nodes.Clear();
        Connections.Clear();
        QuickParameters.Clear();
        SelectedNode = null;
        UpdateGeneratedCommand();
        OnPropertyChanged(nameof(IsPublishedAsNode));
    }

    [RelayCommand]
    private void ClearCanvas()
    {
        Nodes.Clear();
        Connections.Clear();
        QuickParameters.Clear();
        SelectedNode = null;
        UpdateGeneratedCommand();
    }

    [RelayCommand]
    private void AutoLayout() => RunAutoLayout(compact: false);

    [RelayCommand]
    private void AutoLayoutCompact() => RunAutoLayout(compact: true);

    private void RunAutoLayout(bool compact)
    {
        var connectedIds = new HashSet<string>();
        foreach (var conn in Connections)
        {
            connectedIds.Add(conn.SourceNodeId);
            connectedIds.Add(conn.TargetNodeId);
        }

        var nodes = Nodes.Where(n => connectedIds.Contains(n.Id)
            || n.Category is NodeCategory.Input or NodeCategory.Output).ToList();
        if (nodes.Count == 0) return;

        // Build adjacency list
        var children = new Dictionary<string, List<string>>();
        var parents = new Dictionary<string, List<string>>();
        foreach (var n in nodes)
        {
            children[n.Id] = new List<string>();
            parents[n.Id] = new List<string>();
        }
        foreach (var conn in Connections)
        {
            if (children.ContainsKey(conn.SourceNodeId) && parents.ContainsKey(conn.TargetNodeId))
            {
                children[conn.SourceNodeId].Add(conn.TargetNodeId);
                parents[conn.TargetNodeId].Add(conn.SourceNodeId);
            }
        }

        // Assign layers via longest-path (Sugiyama layer assignment)
        var layer = new Dictionary<string, int>();
        foreach (var n in nodes)
            layer[n.Id] = -1;

        void AssignLayer(string id, int l)
        {
            if (l <= layer[id]) return;
            layer[id] = l;
            if (children.TryGetValue(id, out var kids))
                foreach (var kid in kids)
                    AssignLayer(kid, l + 1);
        }

        foreach (var n in nodes.Where(n => parents[n.Id].Count == 0 || n.Category == NodeCategory.Input))
            AssignLayer(n.Id, 0);

        foreach (var n in nodes)
            if (layer[n.Id] < 0) layer[n.Id] = 0;

        // Group nodes by layer
        var layers = new Dictionary<int, List<WorkflowNode>>();
        foreach (var n in nodes)
        {
            var l = layer[n.Id];
            if (!layers.ContainsKey(l)) layers[l] = new List<WorkflowNode>();
            layers[l].Add(n);
        }

        // Layout parameters
        double nodeW = compact ? 160 : 240;
        double nodeH = compact ? 80 : 120;
        double xSpacing = compact ? 24 : 48;
        double ySpacing = compact ? 16 : 40;

        double x = 60, y = 60;

        foreach (var l in layers.OrderBy(kv => kv.Key))
        {
            var layerNodes = l.Value;
            y = 60 + l.Key * (nodeH + ySpacing);

            double layerW = layerNodes.Count * (nodeW + xSpacing) - xSpacing;
            x = Math.Max(60, 500 - layerW / 2);

            foreach (var node in layerNodes)
            {
                node.CanvasX = Math.Clamp(x, 0, 4000 - nodeW);
                node.CanvasY = Math.Clamp(y, 0, 4000 - nodeH);
                node.Width = nodeW;
                node.Height = nodeH;
                x += nodeW + xSpacing;
            }
        }
    }

    public void AddQuickParameter(string nodeId, string paramKey, string displayName)
    {
        if (QuickParameters.Any(q => q.SourceNodeId == nodeId && q.SourceParamKey == paramKey))
            return;

        var node = Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node == null) return;

        var dropdownOptions = GetDropdownOptions(node.NodeType, paramKey);

        var qp = new QuickParameter
        {
            DisplayName = displayName,
            SourceNodeId = nodeId,
            SourceParamKey = paramKey,
            Value = node.Parameters.GetValueOrDefault(paramKey, ""),
            IsDropdown = dropdownOptions != null,
            DropdownOptions = dropdownOptions
        };

        QuickParameters.Add(qp);
    }

    [RelayCommand]
    private void RemoveQuickParameter(string paramId)
    {
        var qp = QuickParameters.FirstOrDefault(p => p.Id == paramId);
        if (qp != null)
            QuickParameters.Remove(qp);
    }

    public void SyncQuickParameterValue(string paramId, string newValue)
    {
        var qp = QuickParameters.FirstOrDefault(p => p.Id == paramId);
        if (qp == null) return;

        qp.Value = newValue;
        var node = Nodes.FirstOrDefault(n => n.Id == qp.SourceNodeId);
        if (node != null && node.Parameters.ContainsKey(qp.SourceParamKey))
        {
            node.Parameters[qp.SourceParamKey] = newValue;
            UpdateGeneratedCommand();
        }
    }

    private static List<string>? GetDropdownOptions(string nodeType, string paramKey) => paramKey switch
    {
        "format" => OutputFormatCatalog.GetFormats(nodeType).Keys.ToList(),
        "direction" => new List<string> { "horizontal", "vertical", "both" },
        "type" => new List<string> { "in", "out" },
        "angle" => new List<string> { "90", "180", "270", "custom" },
        _ => null
    };

    public void UpdateGeneratedCommand()
    {
        foreach (var node in Nodes)
            node.SyncDynamicPorts();

        foreach (var qp in QuickParameters)
        {
            var node = Nodes.FirstOrDefault(n => n.Id == qp.SourceNodeId);
            if (node != null && node.Parameters.TryGetValue(qp.SourceParamKey, out var val))
                qp.Value = val;
        }
        var graph = new WorkflowGraph { Nodes = Nodes.ToList(), Connections = Connections.ToList() };
        GeneratedCommand = _commandBuilder.BuildCommand(graph);
    }

    private NodePort? FindPort(string portId)
    {
        foreach (var node in Nodes)
        {
            var port = node.InputPorts.FirstOrDefault(p => p.Id == portId)
                ?? node.OutputPorts.FirstOrDefault(p => p.Id == portId);
            if (port != null) return port;
        }
        return null;
    }

    private void ResetPortConnection(string nodeId, string portId)
    {
        var node = Nodes.FirstOrDefault(n => n.Id == nodeId);
        if (node == null) return;
        var port = node.InputPorts.FirstOrDefault(p => p.Id == portId)
            ?? node.OutputPorts.FirstOrDefault(p => p.Id == portId);
        if (port != null) port.IsConnected = false;
    }
}
