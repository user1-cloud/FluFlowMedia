using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace FluFlowMedia.Models;

public enum PortDirection { Input, Output }
public enum PortDataType { Video, Audio }

public class NodePort : INotifyPropertyChanged
{
    private string _name = string.Empty;

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];

    public string Name
    {
        get => _name;
        set { if (_name != value) { _name = value; OnPropertyChanged(); } }
    }

    public PortDirection Direction { get; set; }
    public PortDataType DataType { get; set; }
    public string ParentNodeId { get; set; } = string.Empty;
    public bool IsConnected { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public class NodeConnection
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string SourceNodeId { get; set; } = string.Empty;
    public string SourcePortId { get; set; } = string.Empty;
    public string TargetNodeId { get; set; } = string.Empty;
    public string TargetPortId { get; set; } = string.Empty;
}

public class WorkflowGraph
{
    public List<WorkflowNode> Nodes { get; set; } = new();
    public List<NodeConnection> Connections { get; set; } = new();
}
