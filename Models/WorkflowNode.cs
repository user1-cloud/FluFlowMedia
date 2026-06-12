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

    /// <summary>
    /// Sync port count when a control parameter (e.g., "inputs") changes.
    /// Called by the ViewModel after parameter updates.
    /// </summary>
    public void SyncDynamicPorts()
    {
        // Multi-input nodes: "inputs" parameter controls port count
        if (Parameters.TryGetValue("inputs", out var nStr) && int.TryParse(nStr, out var n) && n >= 1)
        {
            // Determine port data type from existing ports
            var dt = InputPorts.FirstOrDefault()?.DataType ?? PortDataType.Video;
            var prefix = dt == PortDataType.Audio ? "Audio" : "Video";

            while (InputPorts.Count < n)
            {
                InputPorts.Add(new NodePort
                {
                    Name = $"{prefix} {InputPorts.Count + 1}",
                    Direction = PortDirection.Input,
                    DataType = dt,
                    ParentNodeId = Id
                });
            }
            while (InputPorts.Count > n)
                InputPorts.RemoveAt(InputPorts.Count - 1);
        }
    }
}
