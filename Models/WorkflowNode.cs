using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace FluFlowMedia.Models;

public enum NodeCategory { Input, Processing, Output, Published, Custom, ExternalInterface }

public class WorkflowNode : INotifyPropertyChanged
{
    private string _displayName = string.Empty;

    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string NodeType { get; set; } = string.Empty;

    public string DisplayName
    {
        get => _displayName;
        set { if (_displayName != value) { _displayName = value; OnPropertyChanged(); } }
    }

    public NodeCategory Category { get; set; }
    public double CanvasX { get; set; }
    public double CanvasY { get; set; }
    public double Width { get; set; } = 240;
    public double Height { get; set; } = 120;
    public ObservableCollection<NodePort> InputPorts { get; set; } = new();
    public ObservableCollection<NodePort> OutputPorts { get; set; } = new();
    public Dictionary<string, string> Parameters { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public WorkflowGraph? SubGraph { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
