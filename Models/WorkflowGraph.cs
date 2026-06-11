namespace FluFlowMedia.Models;

public class WorkflowGraph
{
    public List<WorkflowNode> Nodes { get; set; } = new();
    public List<NodeConnection> Connections { get; set; } = new();
}
