using System.Diagnostics;

namespace WinClean.Tool.ArchiveManager;

public sealed record DefenderScanResult(bool Available, bool IsClean, string Summary);

internal static class DefenderScanner
{
    public static string? FindMpCmdRun()
    {
        var platformRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Microsoft", "Windows Defender", "Platform");
        if (Directory.Exists(platformRoot))
        {
            var latest = Directory.GetDirectories(platformRoot)
                .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                .Select(d => Path.Combine(d, "MpCmdRun.exe"))
                .FirstOrDefault(File.Exists);
            if (latest is not null) return latest;
        }

        var progFiles = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Windows Defender", "MpCmdRun.exe");
        return File.Exists(progFiles) ? progFiles : null;
    }

    public static async Task<DefenderScanResult> ScanFileAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var exe = FindMpCmdRun();
        if (exe is null)
            return new DefenderScanResult(false, true, "Không tìm thấy Windows Defender (MpCmdRun.exe) trên máy.");

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add("-Scan");
        psi.ArgumentList.Add("-ScanType");
        psi.ArgumentList.Add("3");
        psi.ArgumentList.Add("-File");
        psi.ArgumentList.Add(filePath);
        psi.ArgumentList.Add("-DisableRemediation");

        using var proc = Process.Start(psi);
        if (proc is null)
            return new DefenderScanResult(false, true, "Không thể khởi chạy Windows Defender.");

        var outTask = proc.StandardOutput.ReadToEndAsync(cancellationToken);
        var errTask = proc.StandardError.ReadToEndAsync(cancellationToken);
        await proc.WaitForExitAsync(cancellationToken);
        var output = (await outTask + "\n" + await errTask).Trim();

        // Exit code 0 = no threats; 2 = threat found
        bool clean = proc.ExitCode == 0;
        var summary = clean
            ? "Windows Defender: An toàn (Không phát hiện mối đe dọa)."
            : $"CẢNH BÁO: Windows Defender phát hiện mối đe dọa (ExitCode {proc.ExitCode})!\n{output}";

        return new DefenderScanResult(true, clean, summary);
    }
}
