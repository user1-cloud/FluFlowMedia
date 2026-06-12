namespace FluFlowMedia.Models;

public class QuickParameter
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string DisplayName { get; set; } = string.Empty;
    public string SourceNodeId { get; set; } = string.Empty;
    public string SourceParamKey { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool IsDropdown { get; set; }
    public List<string>? DropdownOptions { get; set; }
}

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
