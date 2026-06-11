using System.Text.Json;
using FluFlowMedia.Models;

namespace FluFlowMedia.Services;

public interface ICustomNodeTemplateService
{
    Task<List<NodeTemplate>> LoadAllAsync();
    Task SaveAsync(NodeTemplate template);
    Task DeleteAsync(string id);
}

public class CustomNodeTemplateService : ICustomNodeTemplateService
{
    private static string CustomNodesDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FluFlowMedia", "CustomNodes");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task<List<NodeTemplate>> LoadAllAsync()
    {
        var templates = new List<NodeTemplate>();
        Directory.CreateDirectory(CustomNodesDir);

        foreach (var file in Directory.GetFiles(CustomNodesDir, "*.json"))
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                var template = JsonSerializer.Deserialize<NodeTemplate>(json, JsonOptions);
                if (template != null) templates.Add(template);
            }
            catch { }
        }

        return templates;
    }

    public async Task SaveAsync(NodeTemplate template)
    {
        Directory.CreateDirectory(CustomNodesDir);
        var id = template.NodeType.StartsWith("custom:")
            ? template.NodeType["custom:".Length..]
            : template.NodeType;
        var json = JsonSerializer.Serialize(template, JsonOptions);
        var filePath = Path.Combine(CustomNodesDir, $"{id}.json");
        await File.WriteAllTextAsync(filePath, json);
    }

    public Task DeleteAsync(string nodeType)
    {
        var id = nodeType.StartsWith("custom:")
            ? nodeType["custom:".Length..]
            : nodeType;
        var filePath = Path.Combine(CustomNodesDir, $"{id}.json");
        if (File.Exists(filePath))
            File.Delete(filePath);
        return Task.CompletedTask;
    }
}
