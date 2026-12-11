using System.Diagnostics;
using System.Reflection;
using System.Text.Json;

namespace WinClean.Tool.ArchiveManager;

public static class AutoUpdater
{
    private const string LatestReleaseApi = "https://api.github.com/repos/ThanhNguyenVN93/WinClean-7Zip/releases/latest";

    public static Version CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);

    public sealed record UpdateInfo(Version Version, string TagName, string DownloadUrl, string AssetName, string Notes);

    public static async Task<UpdateInfo?> CheckForUpdateAsync(CancellationToken cancellationToken = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WinClean-7Zip/1.0");

        using var resp = await http.GetAsync(LatestReleaseApi, cancellationToken);
        if (!resp.IsSuccessStatusCode) return null;

        await using var stream = await resp.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = doc.RootElement;

        var tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? "" : "";
        var cleanTag = tag.TrimStart('v', 'V').Split('-')[0];
        if (!Version.TryParse(cleanTag, out var remoteVer))
            return null;

        var local = new Version(CurrentVersion.Major, CurrentVersion.Minor, Math.Max(0, CurrentVersion.Build));
        var remote = new Version(remoteVer.Major, remoteVer.Minor, Math.Max(0, remoteVer.Build));
        if (remote <= local)
            return null;

        var wantedAsset = Environment.Is64BitProcess
            ? "WinClean7zSetup-Standalone-x64.exe"
            : "WinClean7zSetup-Standalone-x86.exe";

        string? dlUrl = null;
        if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assetsEl.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (string.Equals(name, wantedAsset, StringComparison.OrdinalIgnoreCase))
                {
                    dlUrl = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                    break;
                }
            }
        }

        if (string.IsNullOrEmpty(dlUrl))
            return null;

        var notes = root.TryGetProperty("body", out var bodyEl) ? bodyEl.GetString() ?? "" : "";
        return new UpdateInfo(remote, tag, dlUrl, wantedAsset, notes);
    }

    public static async Task DownloadAndApplyUpdateAsync(
        UpdateInfo update,
        Action<int, string>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        var currentExe = Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, "ArchiveManager.exe");

        var tempExe = Path.Combine(Path.GetTempPath(), $"WinClean7z_Update_{Guid.NewGuid():N}.exe");

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WinClean-7Zip/1.0");

        using var resp = await http.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        resp.EnsureSuccessStatusCode();

        var total = resp.Content.Headers.ContentLength ?? -1L;
        await using var netStream = await resp.Content.ReadAsStreamAsync(cancellationToken);
        await using (var fs = new FileStream(tempExe, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var buf = new byte[65536];
            long readTotal = 0;
            int read;
            while ((read = await netStream.ReadAsync(buf, cancellationToken)) > 0)
            {
                await fs.WriteAsync(buf.AsMemory(0, read), cancellationToken);
                readTotal += read;
                if (total > 0)
                {
                    int pct = (int)Math.Clamp(readTotal * 100 / total, 0, 100);
                    onProgress?.Invoke(pct, $"Đang tải bản cập nhật {update.TagName}... ({pct}%)");
                }
            }
        }

        onProgress?.Invoke(100, "Đang áp dụng bản cập nhật...");

        var batPath = Path.Combine(Path.GetTempPath(), $"WinClean7z_Swap_{Guid.NewGuid():N}.cmd");
        var script =
            "@echo off\r\n" +
            "timeout /t 1 /nobreak >nul\r\n" +
            $"move /y \"{tempExe}\" \"{currentExe}\" >nul\r\n" +
            $"start \"\" \"{currentExe}\"\r\n" +
            $"del \"%~f0\"\r\n";
        File.WriteAllText(batPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{batPath}\"",
            CreateNoWindow = true,
            UseShellExecute = false
        });

        Application.Exit();
    }
}
