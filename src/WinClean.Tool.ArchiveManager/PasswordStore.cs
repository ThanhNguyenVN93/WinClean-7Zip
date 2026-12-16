using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace WinClean.Tool.ArchiveManager;

internal static class PasswordStore
{
    private const int CryptProtectUiForbidden = 0x01;

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DataBlob pDataIn,
        string? szDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DataBlob pDataIn,
        IntPtr ppszDataDescr,
        IntPtr pOptionalEntropy,
        IntPtr pvReserved,
        IntPtr pPromptStruct,
        int dwFlags,
        out DataBlob pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    private static string StorePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinClean",
        "7z-passwords.dat");

    public static List<string> LoadAll()
    {
        try
        {
            if (!File.Exists(StorePath)) return [];
            var encrypted = File.ReadAllBytes(StorePath);
            var decrypted = Unprotect(encrypted);
            if (decrypted is null) return [];
            var json = Encoding.UTF8.GetString(decrypted);
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public static void SaveAll(IEnumerable<string> passwords)
    {
        var list = passwords
            .Where(p => !string.IsNullOrEmpty(p))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var dir = Path.GetDirectoryName(StorePath)!;
        Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(list);
        var plain = Encoding.UTF8.GetBytes(json);
        var protectedBytes = Protect(plain);
        if (protectedBytes is not null)
            File.WriteAllBytes(StorePath, protectedBytes);
    }

    public static void AddPassword(string password)
    {
        if (string.IsNullOrEmpty(password)) return;
        var list = LoadAll();
        if (!list.Contains(password, StringComparer.Ordinal))
        {
            list.Insert(0, password);
            SaveAll(list);
        }
    }

    private static byte[]? Protect(byte[] data)
    {
        var inHandle = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var inBlob = new DataBlob { cbData = data.Length, pbData = inHandle.AddrOfPinnedObject() };
            if (!CryptProtectData(ref inBlob, "WinClean7z", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out var outBlob))
                return null;
            try
            {
                var result = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                return result;
            }
            finally
            {
                LocalFree(outBlob.pbData);
            }
        }
        finally
        {
            inHandle.Free();
        }
    }

    private static byte[]? Unprotect(byte[] data)
    {
        var inHandle = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var inBlob = new DataBlob { cbData = data.Length, pbData = inHandle.AddrOfPinnedObject() };
            if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, CryptProtectUiForbidden, out var outBlob))
                return null;
            try
            {
                var result = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                return result;
            }
            finally
            {
                LocalFree(outBlob.pbData);
            }
        }
        finally
        {
            inHandle.Free();
        }
    }
}
