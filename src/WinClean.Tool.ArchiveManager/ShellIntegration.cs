using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WinClean.Tool.ArchiveManager;

public static class ShellIntegration
{
    public static readonly string[] SupportedExtensions =
    [
        ".7z", ".zip", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".wim", ".iso", ".cab"
    ];

    private const string ProgId = "WinClean7z.Archive";
    private const string AppRegKey = @"Software\WinClean7z";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\WinClean7z";

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    public static string DefaultInstallDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "WinClean 7-Zip");

    public static bool IsInstalled(out string? installedExe)
    {
        installedExe = null;
        using var key = Registry.CurrentUser.OpenSubKey(UninstallKey);
        var loc = key?.GetValue("InstallLocation") as string;
        if (string.IsNullOrWhiteSpace(loc)) return false;
        var exe = Path.Combine(loc, "ArchiveManager.exe");
        if (!File.Exists(exe)) return false;
        installedExe = exe;
        return true;
    }

    public static string Install(
        string installDir,
        bool setDefaultAssociations,
        bool addContextMenu,
        bool createShortcuts)
    {
        Directory.CreateDirectory(installDir);
        var currentExe = Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, "ArchiveManager.exe");
        var targetExe = Path.Combine(installDir, "ArchiveManager.exe");

        if (!string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(targetExe), StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(currentExe, targetExe, overwrite: true);
        }

        if (setDefaultAssociations)
            RegisterFileAssociations(targetExe);

        if (addContextMenu)
            RegisterContextMenu(targetExe);

        if (createShortcuts)
            CreateShortcuts(targetExe);

        RegisterUninstaller(installDir, targetExe);
        RefreshShell();
        return targetExe;
    }

    public static void Uninstall(bool removeFiles = true)
    {
        string? installDir = null;
        using (var key = Registry.CurrentUser.OpenSubKey(UninstallKey))
            installDir = key?.GetValue("InstallLocation") as string;

        UnregisterFileAssociations();
        UnregisterContextMenu();
        RemoveShortcuts();

        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(AppRegKey, throwOnMissingSubKey: false);
        RefreshShell();

        if (removeFiles && !string.IsNullOrWhiteSpace(installDir) && Directory.Exists(installDir))
        {
            var currentExe = Environment.ProcessPath ?? "";
            var targetExe = Path.Combine(installDir, "ArchiveManager.exe");
            if (string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(targetExe), StringComparison.OrdinalIgnoreCase))
            {
                // Schedule self-delete after exit
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{installDir}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                System.Diagnostics.Process.Start(psi);
            }
            else
            {
                try { Directory.Delete(installDir, recursive: true); } catch { }
            }
        }
    }

    public static void RegisterFileAssociations(string exePath)
    {
        // ProgID
        using (var progKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}"))
        {
            progKey.SetValue("", "WinClean 7-Zip Archive");
            using var iconKey = progKey.CreateSubKey("DefaultIcon");
            iconKey.SetValue("", $"\"{exePath}\",0");
            using var cmdKey = progKey.CreateSubKey(@"shell\open\command");
            cmdKey.SetValue("", $"\"{exePath}\" \"%1\"");
        }

        // Capabilities for Windows Default Apps
        using (var capKey = Registry.CurrentUser.CreateSubKey($@"{AppRegKey}\Capabilities"))
        {
            capKey.SetValue("ApplicationName", "WinClean 7-Zip");
            capKey.SetValue("ApplicationDescription", "Nén, giải nén và kiểm tra tệp bằng nhân 7-Zip");
            using var assocKey = capKey.CreateSubKey("FileAssociations");
            foreach (var ext in SupportedExtensions)
                assocKey.SetValue(ext, ProgId);
        }

        using (var regApps = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
        {
            regApps.SetValue("WinClean7z", $@"{AppRegKey}\Capabilities");
        }

        foreach (var ext in SupportedExtensions)
        {
            using var extKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ext}");
            var existing = extKey.GetValue("") as string;
            if (string.IsNullOrEmpty(existing))
                extKey.SetValue("", ProgId);

            using var openWith = extKey.CreateSubKey("OpenWithProgids");
            openWith.SetValue(ProgId, "");
        }
    }

    public static void UnregisterFileAssociations()
    {
        foreach (var ext in SupportedExtensions)
        {
            using (var extKey = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{ext}", writable: true))
            {
                if (extKey is not null)
                {
                    if (string.Equals(extKey.GetValue("") as string, ProgId, StringComparison.OrdinalIgnoreCase))
                        extKey.DeleteValue("", throwOnMissingValue: false);

                    using var openWith = extKey.OpenSubKey("OpenWithProgids", writable: true);
                    openWith?.DeleteValue(ProgId, throwOnMissingValue: false);
                }
            }
        }

        using (var regApps = Registry.CurrentUser.OpenSubKey(@"Software\RegisteredApplications", writable: true))
            regApps?.DeleteValue("WinClean7z", throwOnMissingValue: false);

        Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{ProgId}", throwOnMissingSubKey: false);
    }

    public static void RegisterContextMenu(string exePath)
    {
        // Clean up any legacy split menu keys
        UnregisterContextMenu();

        var archiveAppliesTo = string.Join(" OR ", SupportedExtensions.Select(e => $"System.FileExtension:={e}"));

        // Unified menu for files (*)
        using (var menuKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\*\shell\WinClean7z"))
        {
            menuKey.SetValue("MUIVerb", "WinClean 7-Zip");
            menuKey.SetValue("Icon", $"\"{exePath}\",0");
            menuKey.SetValue("SubCommands", "");

            AddSubMenu(menuKey, "01_ExtractHere", "Giải nén tại đây (Extract Here)", $"\"{exePath}\" --extract-here \"%1\"", exePath, archiveAppliesTo);
            AddSubMenu(menuKey, "02_ExtractSub", "Giải nén vào thư mục con", $"\"{exePath}\" --extract-sub \"%1\"", exePath, archiveAppliesTo);
            AddSubMenu(menuKey, "02b_ExtractSmart", "Giải nén thông minh (Smart Extract)", $"\"{exePath}\" --extract-smart \"%1\"", exePath, archiveAppliesTo);
            AddSubMenu(menuKey, "03_ExtractTo", "Giải nén tới...", $"\"{exePath}\" --extract-to \"%1\"", exePath, archiveAppliesTo);
            AddSubMenu(menuKey, "04_Test", "Kiểm tra toàn vẹn (Test Archive)", $"\"{exePath}\" --test \"%1\"", exePath, archiveAppliesTo);
            AddSubMenu(menuKey, "05_Open", "Mở bằng WinClean 7-Zip", $"\"{exePath}\" \"%1\"", exePath, archiveAppliesTo);
            AddSubMenu(menuKey, "06_Compress7z", "Nén thành .7z", $"\"{exePath}\" --compress-7z \"%1\"", exePath);
            AddSubMenu(menuKey, "07_CompressZip", "Nén thành .zip", $"\"{exePath}\" --compress-zip \"%1\"", exePath);
            AddSubMenu(menuKey, "08_AddArchive", "Thêm vào Archive (Tùy chọn)...", $"\"{exePath}\" --compress-ui \"%1\"", exePath);
        }

        // Menu for folders (Directory)
        using (var dirMenu = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Directory\shell\WinClean7z"))
        {
            dirMenu.SetValue("MUIVerb", "WinClean 7-Zip");
            dirMenu.SetValue("Icon", $"\"{exePath}\",0");
            dirMenu.SetValue("SubCommands", "");

            AddSubMenu(dirMenu, "01_Compress7z", "Nén thành .7z", $"\"{exePath}\" --compress-7z \"%1\"", exePath);
            AddSubMenu(dirMenu, "02_CompressZip", "Nén thành .zip", $"\"{exePath}\" --compress-zip \"%1\"", exePath);
            AddSubMenu(dirMenu, "03_AddArchive", "Thêm vào Archive (Tùy chọn)...", $"\"{exePath}\" --compress-ui \"%1\"", exePath);
        }
    }

    private static void AddSubMenu(
        RegistryKey parentMenu,
        string keyName,
        string label,
        string command,
        string exePath,
        string? appliesTo = null)
    {
        using var sub = parentMenu.CreateSubKey($@"shell\{keyName}");
        sub.SetValue("", label);
        sub.SetValue("Icon", $"\"{exePath}\",0");
        if (!string.IsNullOrEmpty(appliesTo))
            sub.SetValue("AppliesTo", appliesTo);
        using var cmd = sub.CreateSubKey("command");
        cmd.SetValue("", command);
    }

    public static void UnregisterContextMenu()
    {
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\*\shell\WinClean7z", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Directory\shell\WinClean7z", throwOnMissingSubKey: false);

        foreach (var ext in SupportedExtensions)
            Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\SystemFileAssociations\{ext}\shell\WinClean7zArchive", throwOnMissingSubKey: false);
    }

    private static void RegisterUninstaller(string installDir, string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallKey);
        key.SetValue("DisplayName", "WinClean 7-Zip Archive Manager");
        key.SetValue("DisplayVersion", "1.0.0");
        key.SetValue("Publisher", "WinClean Portable");
        key.SetValue("DisplayIcon", $"\"{exePath}\",0");
        key.SetValue("InstallLocation", installDir);
        key.SetValue("UninstallString", $"\"{exePath}\" --uninstall");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static void CreateShortcuts(string exePath)
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var startMenu = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            "WinClean 7-Zip");
        Directory.CreateDirectory(startMenu);

        CreateLnk(Path.Combine(desktop, "WinClean 7-Zip.lnk"), exePath, "Nén & Giải nén 7-Zip");
        CreateLnk(Path.Combine(startMenu, "WinClean 7-Zip.lnk"), exePath, "Nén & Giải nén 7-Zip");
        CreateLnk(Path.Combine(startMenu, "Gỡ cài đặt WinClean 7-Zip.lnk"), exePath, "Gỡ cài đặt", "--uninstall");
    }

    private static void RemoveShortcuts()
    {
        var desktopLnk = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "WinClean 7-Zip.lnk");
        if (File.Exists(desktopLnk))
            try { File.Delete(desktopLnk); } catch { }

        var startMenu = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            "WinClean 7-Zip");
        if (Directory.Exists(startMenu))
            try { Directory.Delete(startMenu, recursive: true); } catch { }
    }

    private static void CreateLnk(string lnkPath, string targetPath, string description, string args = "")
    {
        // Use PowerShell WScript.Shell COM to avoid adding COM reference to csproj
        var script =
            $"$ws = New-Object -ComObject WScript.Shell; " +
            $"$s = $ws.CreateShortcut('{lnkPath.Replace("'", "''")}'); " +
            $"$s.TargetPath = '{targetPath.Replace("'", "''")}'; " +
            $"$s.Arguments = '{args.Replace("'", "''")}'; " +
            $"$s.Description = '{description.Replace("'", "''")}'; " +
            $"$s.Save()";

        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -NonInteractive -Command \"{script}\"",
            CreateNoWindow = true,
            UseShellExecute = false
        };
        using var p = System.Diagnostics.Process.Start(psi);
        p?.WaitForExit(4000);
    }

    private static void RefreshShell()
    {
        SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
    }
}
