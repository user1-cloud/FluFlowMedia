namespace FluFlowMedia.Models;

public class NodeConnection
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string SourceNodeId { get; set; } = string.Empty;
    public string SourcePortId { get; set; } = string.Empty;
    public string TargetNodeId { get; set; } = string.Empty;
    public string TargetPortId { get; set; } = string.Empty;
}
