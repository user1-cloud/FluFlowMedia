namespace FluFlowMedia.Models;

public class WorkflowProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime ModifiedAt { get; set; } = DateTime.Now;
    public WorkflowGraph Graph { get; set; } = new();
    public List<QuickParameter> QuickParameters { get; set; } = new();
    public bool IsPublishedAsNode { get; set; }
    public List<NodePort>? PublishedInputPorts { get; set; }
    public List<NodePort>? PublishedOutputPorts { get; set; }
}
