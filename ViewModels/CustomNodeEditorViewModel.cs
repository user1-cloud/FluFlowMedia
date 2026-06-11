using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluFlowMedia.Models;
using FluFlowMedia.Services;

namespace FluFlowMedia.ViewModels;

public partial class EditablePort : ObservableObject
{
    [ObservableProperty] private string _name = string.Empty;
    [ObservableProperty] private PortDataType _dataType = PortDataType.Video;
}

public partial class EditableParameter : ObservableObject
{
    [ObservableProperty] private string _key = string.Empty;
    [ObservableProperty] private string _defaultValue = string.Empty;
}

public partial class CustomNodeEditorViewModel : ObservableObject
{
    private readonly ILocalizationService _loc;
    private readonly ICustomNodeTemplateService _customNodeService;
    private string? _existingId;

    [ObservableProperty] private string _nodeName = string.Empty;
    [ObservableProperty] private string _description = string.Empty;
    [ObservableProperty] private NodeCategory _category = NodeCategory.Processing;
    [ObservableProperty] private string _iconGlyph = "";

    public List<NodeCategory> CategoryOptions { get; } = new()
        { NodeCategory.Input, NodeCategory.Processing, NodeCategory.Output };

    public List<PortDataType> DataTypeOptions { get; } = new()
        { PortDataType.Video, PortDataType.Audio, PortDataType.Subtitle, PortDataType.File, PortDataType.Generic };

    public ObservableCollection<EditablePort> InputPorts { get; } = new();
    public ObservableCollection<EditablePort> OutputPorts { get; } = new();
    public ObservableCollection<EditableParameter> Parameters { get; } = new();

    public ILocalizationService Loc => _loc;

    public CustomNodeEditorViewModel(
        ILocalizationService loc,
        ICustomNodeTemplateService customNodeService)
    {
        _loc = loc;
        _customNodeService = customNodeService;
        _existingId = null;
    }

    public void LoadTemplate(NodeTemplate template)
    {
        _existingId = template.NodeType;
        NodeName = template.DisplayName;
        Description = template.Description ?? string.Empty;
        Category = template.Category;
        IconGlyph = template.IconGlyph ?? "";

        InputPorts.Clear();
        foreach (var p in template.DefaultInputPorts)
            InputPorts.Add(new EditablePort { Name = p.Name, DataType = p.DataType });

        OutputPorts.Clear();
        foreach (var p in template.DefaultOutputPorts)
            OutputPorts.Add(new EditablePort { Name = p.Name, DataType = p.DataType });

        Parameters.Clear();
        foreach (var kv in template.DefaultParameters)
            Parameters.Add(new EditableParameter { Key = kv.Key, DefaultValue = kv.Value });
    }

    public NodeTemplate BuildTemplate()
    {
        var id = _existingId ?? $"custom:{Guid.NewGuid():N}";

        return new NodeTemplate
        {
            NodeType = id,
            DisplayName = NodeName,
            Category = Category,
            Description = Description,
            IconGlyph = IconGlyph,
            DefaultInputPorts = InputPorts.Select(p => new NodePort
            {
                Name = p.Name,
                Direction = PortDirection.Input,
                DataType = p.DataType
            }).ToList(),
            DefaultOutputPorts = OutputPorts.Select(p => new NodePort
            {
                Name = p.Name,
                Direction = PortDirection.Output,
                DataType = p.DataType
            }).ToList(),
            DefaultParameters = Parameters
                .Where(p => !string.IsNullOrWhiteSpace(p.Key))
                .ToDictionary(p => p.Key, p => p.DefaultValue)
        };
    }

    public bool IsValid => !string.IsNullOrWhiteSpace(NodeName);

    [RelayCommand]
    private void AddInputPort()
        => InputPorts.Add(new EditablePort { Name = $"Input {InputPorts.Count + 1}" });

    [RelayCommand]
    private void RemoveInputPort(EditablePort? port)
    {
        if (port != null)
            InputPorts.Remove(port);
    }

    [RelayCommand]
    private void AddOutputPort()
        => OutputPorts.Add(new EditablePort { Name = $"Output {OutputPorts.Count + 1}" });

    [RelayCommand]
    private void RemoveOutputPort(EditablePort? port)
    {
        if (port != null)
            OutputPorts.Remove(port);
    }

    [RelayCommand]
    private void AddParameter()
        => Parameters.Add(new EditableParameter());

    [RelayCommand]
    private void RemoveParameter(EditableParameter? param)
    {
        if (param != null)
            Parameters.Remove(param);
    }

    public async Task<bool> SaveAsync()
    {
        if (!IsValid) return false;
        var template = BuildTemplate();
        await _customNodeService.SaveAsync(template);
        return true;
    }
}
