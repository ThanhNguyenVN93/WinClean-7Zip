using System.Text.Json;

namespace WinClean.Tool.ArchiveManager;

internal sealed class ArchivePrefs
{
    public bool LowPriority { get; set; }
    public bool OpenDestAfterExtract { get; set; }
    public bool KeepPaths { get; set; } = true;
    public int OverwriteIndex { get; set; }
    public int CompFormatIndex { get; set; }
    public int CompLevelIndex { get; set; } = 3;
    public int CompMethodIndex { get; set; }
    public bool CompSolid { get; set; } = true;
    public bool CompEncHeaders { get; set; } = true;
    public bool CompSfx { get; set; }
    public bool CompExcludeDev { get; set; }
    public string CompExcludeExtra { get; set; } = "";

    private static string PrefsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinClean",
        "7z-prefs.json");

    public static ArchivePrefs Load()
    {
        try
        {
            if (!File.Exists(PrefsPath))
                return new ArchivePrefs();
            var json = File.ReadAllText(PrefsPath);
            return JsonSerializer.Deserialize<ArchivePrefs>(json) ?? new ArchivePrefs();
        }
        catch
        {
            return new ArchivePrefs();
        }
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(PrefsPath)!;
            Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(PrefsPath, json);
        }
        catch { }
    }
}
