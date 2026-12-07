using System.Text.Json;

namespace WinClean.Core;

public sealed class Localization
{
    private readonly Dictionary<string, string> _strings;

    private Localization(Dictionary<string, string> strings)
    {
        _strings = strings;
    }

    public string this[string key] => _strings.TryGetValue(key, out var val) ? val : key;

    public static Localization Load(string rootDir, string lang)
    {
        var path = Path.Combine(rootDir, "languages", $"{lang}.json");
        if (!File.Exists(path))
            path = Path.Combine(rootDir, "languages", "en.json");

        if (!File.Exists(path))
            return new Localization(new Dictionary<string, string>());

        try
        {
            var json = File.ReadAllText(path);
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new();
            return new Localization(dict);
        }
        catch
        {
            return new Localization(new Dictionary<string, string>());
        }
    }
}
