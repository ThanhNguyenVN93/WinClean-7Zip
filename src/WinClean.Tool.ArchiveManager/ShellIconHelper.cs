using System.Runtime.InteropServices;

namespace WinClean.Tool.ArchiveManager;

internal static class ShellIconHelper
{
    private const uint ShgfiIcon = 0x000000100;
    private const uint ShgfiSmallIcon = 0x000000001;
    private const uint ShgfiUseFileAttributes = 0x000000010;
    private const uint FileAttributeDirectory = 0x00000010;
    private const uint FileAttributeNormal = 0x00000080;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileInfo
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(
        string pszPath,
        uint dwFileAttributes,
        out ShFileInfo psfi,
        uint cbFileInfo,
        uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static readonly Dictionary<string, Bitmap> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object SyncLock = new();

    public static Bitmap GetFolderIcon()
    {
        lock (SyncLock)
        {
            if (Cache.TryGetValue("<DIR>", out var cached))
                return cached;

            var bmp = ExtractIconBitmap("folder", isDirectory: true);
            Cache["<DIR>"] = bmp;
            return bmp;
        }
    }

    public static Bitmap GetFileIcon(string fileName)
    {
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrEmpty(ext)) ext = ".__noext__";

        lock (SyncLock)
        {
            if (Cache.TryGetValue(ext, out var cached))
                return cached;

            var bmp = ExtractIconBitmap("file" + (ext == ".__noext__" ? "" : ext), isDirectory: false);
            Cache[ext] = bmp;
            return bmp;
        }
    }

    private static Bitmap ExtractIconBitmap(string dummyName, bool isDirectory)
    {
        uint attrs = isDirectory ? FileAttributeDirectory : FileAttributeNormal;
        uint flags = ShgfiIcon | ShgfiSmallIcon | ShgfiUseFileAttributes;

        if (SHGetFileInfo(dummyName, attrs, out var shfi, (uint)Marshal.SizeOf<ShFileInfo>(), flags) != IntPtr.Zero
            && shfi.hIcon != IntPtr.Zero)
        {
            try
            {
                using var icon = Icon.FromHandle(shfi.hIcon);
                return new Bitmap(icon.ToBitmap(), new Size(16, 16));
            }
            finally
            {
                DestroyIcon(shfi.hIcon);
            }
        }

        return new Bitmap(16, 16);
    }
}
