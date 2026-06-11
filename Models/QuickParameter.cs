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
