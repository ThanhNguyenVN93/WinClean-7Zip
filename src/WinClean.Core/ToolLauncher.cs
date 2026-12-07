using System.Diagnostics;

namespace WinClean.Core;

public static class ToolLauncher
{
    public static string GetToolPath(string rootDir, ToolEntry tool)
        => Path.Combine(rootDir, "Tools", tool.Exe);

    public static bool IsInstalled(string rootDir, ToolEntry tool)
        => File.Exists(GetToolPath(rootDir, tool));

    public static void Launch(string rootDir, ToolEntry tool, string? args = null)
    {
        var exePath = GetToolPath(rootDir, tool);
        if (!File.Exists(exePath))
            throw new FileNotFoundException($"Tool not found: {exePath}", exePath);

        var psi = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = args ?? string.Empty,
            WorkingDirectory = Path.GetDirectoryName(exePath)!,
            UseShellExecute = true
        };
        Process.Start(psi);
    }

    public static async Task DownloadToolAsync(
        string rootDir,
        ToolEntry tool,
        string baseDownloadUrl,
        CancellationToken cancellationToken = default)
    {
        var toolsDir = Path.Combine(rootDir, "Tools");
        Directory.CreateDirectory(toolsDir);

        var targetPath = GetToolPath(rootDir, tool);
        var tempPath = targetPath + ".downloading";
        var url = baseDownloadUrl.TrimEnd('/') + "/" + tool.Exe;

        using var http = new HttpClient();
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await response.Content.CopyToAsync(fs, cancellationToken);
        }

        if (File.Exists(targetPath))
            File.Delete(targetPath);
        File.Move(tempPath, targetPath);
    }
}
