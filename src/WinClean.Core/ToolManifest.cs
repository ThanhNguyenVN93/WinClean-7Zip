using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinClean.Core;

public sealed class ToolManifest
{
    [JsonPropertyName("version")]
    public string Version { get; set; } = "1.0.0";

    [JsonPropertyName("baseDownloadUrl")]
    public string BaseDownloadUrl { get; set; } = string.Empty;

    [JsonPropertyName("tools")]
    public List<ToolEntry> Tools { get; set; } = new();

    public static ToolManifest Load(string path)
    {
        if (!File.Exists(path))
            return new ToolManifest();

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<ToolManifest>(json) ?? new ToolManifest();
    }
}

public sealed class ToolEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("nameVi")]
    public string NameVi { get; set; } = string.Empty;

    [JsonPropertyName("exe")]
    public string Exe { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;
}
