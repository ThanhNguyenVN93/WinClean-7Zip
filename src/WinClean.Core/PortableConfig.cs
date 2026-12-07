using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinClean.Core;

public sealed class PortableConfig
{
    [JsonPropertyName("language")]
    public string Language { get; set; } = "vi";

    [JsonPropertyName("theme")]
    public string Theme { get; set; } = "dark";

    [JsonPropertyName("portableMode")]
    public bool PortableMode { get; set; } = true;

    public static PortableConfig Load(string rootDir)
    {
        var path = Path.Combine(rootDir, "data", "settings.json");
        if (!File.Exists(path))
            return new PortableConfig();

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<PortableConfig>(json) ?? new PortableConfig();
        }
        catch
        {
            return new PortableConfig();
        }
    }

    public void Save(string rootDir)
    {
        var dir = Path.Combine(rootDir, "data");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "settings.json");
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }
}
