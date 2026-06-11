namespace FluFlowMedia.Models;

public class NodeTemplate
{
    public string NodeType { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public NodeCategory Category { get; set; }
    public string Description { get; set; } = string.Empty;
    public string IconGlyph { get; set; } = string.Empty;
    public List<NodePort> DefaultInputPorts { get; set; } = new();
    public List<NodePort> DefaultOutputPorts { get; set; } = new();
    public Dictionary<string, string> DefaultParameters { get; set; } = new();
}
