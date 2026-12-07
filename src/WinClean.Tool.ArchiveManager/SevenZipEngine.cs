using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace WinClean.Tool.ArchiveManager;

public sealed record ArchiveEntry(
    string Path,
    long Size,
    long PackedSize,
    string Modified,
    string Attributes,
    string Crc,
    string Method,
    bool Encrypted,
    bool IsFolder);

public sealed record ArchiveInfo(
    string Type,
    long PhysicalSize,
    long HeadersSize,
    string Method,
    bool Solid,
    int Blocks,
    List<ArchiveEntry> Entries);

public sealed record FileHashResult(
    string FileName,
    long Size,
    string Crc32,
    string Crc64,
    string Sha1,
    string Sha256,
    string Blake2sp);

public sealed record CommandResult(int ExitCode, string Output, string Error)
{
    public bool Success => ExitCode == 0;
}

public static class SevenZipEngine
{
    private static readonly Regex ProgressRegex = new(@"(?:^|\s)(\d{1,3})%", RegexOptions.Compiled);
    private static string? _engineExePath;
    private static readonly object _initLock = new();

    public static string EnsureEngineExtracted()
    {
        lock (_initLock)
        {
            if (_engineExePath is not null && File.Exists(_engineExePath))
                return _engineExePath;

            var dir = ResolveEngineDirectory();
            Directory.CreateDirectory(dir);

            ExtractResourceIfNeeded("WinClean.Tool.ArchiveManager.Engine.7z.exe", Path.Combine(dir, "7z.exe"));
            ExtractResourceIfNeeded("WinClean.Tool.ArchiveManager.Engine.7z.dll", Path.Combine(dir, "7z.dll"));
            ExtractResourceIfNeeded("WinClean.Tool.ArchiveManager.Engine.License.txt", Path.Combine(dir, "License.txt"));

            _engineExePath = Path.Combine(dir, "7z.exe");
            return _engineExePath;
        }
    }

    private static string ResolveEngineDirectory()
    {
        var arch = Environment.Is64BitProcess ? "x64" : "x86";
        var exeName = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "");
        if (!exeName.Contains("Setup", StringComparison.OrdinalIgnoreCase))
        {
            var baseDir = AppContext.BaseDirectory;
            var portableDir = Path.Combine(baseDir, $"7z-engine-{arch}");
            try
            {
                Directory.CreateDirectory(portableDir);
                var probe = Path.Combine(portableDir, ".write_test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return portableDir;
            }
            catch { }
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WinClean",
            $"7z-26.04-{arch}");
    }

    private static void ExtractResourceIfNeeded(string resourceName, string targetPath)
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded 7-Zip resource: {resourceName}");

        if (File.Exists(targetPath) && new FileInfo(targetPath).Length == stream.Length)
            return;

        using var fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.CopyTo(fs);
    }

    public static async Task<CommandResult> RunAsync(
        IEnumerable<string> arguments,
        Action<int, string>? onProgress = null,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default)
    {
        var exe = EnsureEngineExtracted();
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        foreach (var arg in arguments)
            psi.ArgumentList.Add(arg);

        using var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var outSb = new StringBuilder();
        var errSb = new StringBuilder();

        if (!proc.Start())
            throw new InvalidOperationException("Failed to start 7z.exe process.");

        // Close stdin immediately so 7z never hangs waiting for interactive input.
        proc.StandardInput.Close();

        using var reg = cancellationToken.Register(() =>
        {
            try
            {
                if (!proc.HasExited)
                    proc.Kill(entireProcessTree: true);
            }
            catch { }
        });

        var readOut = Task.Run(async () =>
        {
            var buf = new char[1024];
            var lineBuf = new StringBuilder();
            int read;
            while ((read = await proc.StandardOutput.ReadAsync(buf, 0, buf.Length)) > 0)
            {
                for (int i = 0; i < read; i++)
                {
                    char c = buf[i];
                    if (c == '\r' || c == '\n')
                    {
                        if (lineBuf.Length > 0)
                        {
                            var line = lineBuf.ToString();
                            lineBuf.Clear();
                            ProcessLine(line, outSb, onProgress, onOutputLine);
                        }
                    }
                    else
                    {
                        lineBuf.Append(c);
                    }
                }
            }
            if (lineBuf.Length > 0)
                ProcessLine(lineBuf.ToString(), outSb, onProgress, onOutputLine);
        }, CancellationToken.None);

        var readErr = Task.Run(async () =>
        {
            string? line;
            while ((line = await proc.StandardError.ReadLineAsync()) != null)
            {
                lock (errSb) errSb.AppendLine(line);
                onOutputLine?.Invoke("[ERR] " + line);
            }
        }, CancellationToken.None);

        await proc.WaitForExitAsync(cancellationToken);
        await Task.WhenAll(readOut, readErr);

        return new CommandResult(proc.ExitCode, outSb.ToString(), errSb.ToString());
    }

    private static void ProcessLine(
        string line,
        StringBuilder outSb,
        Action<int, string>? onProgress,
        Action<string>? onOutputLine)
    {
        var trimmed = line.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        var m = ProgressRegex.Match(trimmed);
        if (m.Success && int.TryParse(m.Groups[1].Value, out int pct))
        {
            pct = Math.Clamp(pct, 0, 100);
            onProgress?.Invoke(pct, trimmed);
            return;
        }

        lock (outSb) outSb.AppendLine(line);
        onOutputLine?.Invoke(line);
    }

    public static async Task<ArchiveInfo> ListArchiveAsync(
        string archivePath,
        string? password = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "l", "-slt", "-sccUTF-8", "-y" };
        if (!string.IsNullOrEmpty(password))
            args.Add($"-p{password}");
        else
            args.Add("-p");
        args.Add(archivePath);

        var res = await RunAsync(args, cancellationToken: cancellationToken);
        if (!res.Success && string.IsNullOrWhiteSpace(res.Output))
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(res.Error) ? $"7z exited with code {res.ExitCode}" : res.Error);

        return ParseSltOutput(res.Output);
    }

    private static ArchiveInfo ParseSltOutput(string output)
    {
        string type = "";
        long physSize = 0;
        long headersSize = 0;
        string method = "";
        bool solid = false;
        int blocks = 0;

        var entries = new List<ArchiveEntry>();
        var lines = output.Split(["\r\n", "\n"], StringSplitOptions.None);

        bool inEntries = false;
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        void FlushEntry()
        {
            if (props.Count == 0 || !props.TryGetValue("Path", out var path)) return;
            long.TryParse(props.GetValueOrDefault("Size", "0"), out long size);
            long.TryParse(props.GetValueOrDefault("Packed Size", "0"), out long packed);
            var mod = props.GetValueOrDefault("Modified", "");
            var attr = props.GetValueOrDefault("Attributes", "");
            var crc = props.GetValueOrDefault("CRC", "");
            var m = props.GetValueOrDefault("Method", "");
            var enc = props.GetValueOrDefault("Encrypted", "-") == "+";
            var folder = props.GetValueOrDefault("Folder", "-") == "+" || attr.Contains('D');
            entries.Add(new ArchiveEntry(path, size, packed, mod, attr, crc, m, enc, folder));
            props.Clear();
        }

        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line == "----------")
            {
                inEntries = true;
                continue;
            }

            if (string.IsNullOrEmpty(line))
            {
                if (inEntries) FlushEntry();
                continue;
            }

            int eq = line.IndexOf(" = ", StringComparison.Ordinal);
            if (eq <= 0) continue;

            var key = line[..eq].Trim();
            var val = line[(eq + 3)..].Trim();

            if (!inEntries)
            {
                switch (key)
                {
                    case "Type": type = val; break;
                    case "Physical Size": long.TryParse(val, out physSize); break;
                    case "Headers Size": long.TryParse(val, out headersSize); break;
                    case "Method": method = val; break;
                    case "Solid": solid = val == "+"; break;
                    case "Blocks": int.TryParse(val, out blocks); break;
                }
            }
            else
            {
                props[key] = val;
            }
        }
        if (inEntries) FlushEntry();

        return new ArchiveInfo(type, physSize, headersSize, method, solid, blocks, entries);
    }

    public static async Task<List<FileHashResult>> ComputeHashesAsync(
        IEnumerable<string> paths,
        Action<int, string>? onProgress = null,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "h", "-scrc*", "-sccUTF-8", "-bsp1" };
        args.AddRange(paths);

        var res = await RunAsync(args, onProgress, onOutputLine, cancellationToken);
        var results = new List<FileHashResult>();

        var lines = res.Output.Split(["\r\n", "\n"], StringSplitOptions.None);
        var colBounds = new Dictionary<string, (int Start, int Length)>(StringComparer.OrdinalIgnoreCase);
        string? headerLine = null;
        bool inTable = false;

        foreach (var raw in lines)
        {
            if (raw.StartsWith("CRC32", StringComparison.OrdinalIgnoreCase) && raw.Contains("Name", StringComparison.OrdinalIgnoreCase))
            {
                headerLine = raw;
                continue;
            }

            if (raw.StartsWith("--------"))
            {
                if (!inTable && headerLine is not null)
                {
                    colBounds.Clear();
                    int pos = 0;
                    while (pos < raw.Length)
                    {
                        while (pos < raw.Length && raw[pos] == ' ') pos++;
                        if (pos >= raw.Length) break;
                        int end = pos;
                        while (end < raw.Length && raw[end] != ' ') end++;
                        if (pos < headerLine.Length)
                        {
                            var hEnd = Math.Min(end, headerLine.Length);
                            var colName = headerLine[pos..hEnd].Trim();
                            if (!string.IsNullOrEmpty(colName))
                                colBounds[colName] = (pos, end - pos);
                        }
                        pos = end;
                    }
                    inTable = true;
                }
                else
                {
                    inTable = false;
                }
                continue;
            }

            if (inTable && colBounds.TryGetValue("Name", out var nameCol) && raw.Length > nameCol.Start)
            {
                string GetCol(string col)
                {
                    if (!colBounds.TryGetValue(col, out var b) || b.Start >= raw.Length)
                        return "";
                    int len = Math.Min(b.Length, raw.Length - b.Start);
                    return raw.Substring(b.Start, len).Trim();
                }

                var name = raw[nameCol.Start..].Trim();
                if (string.IsNullOrEmpty(name)) continue;

                long.TryParse(GetCol("Size"), out long sz);
                results.Add(new FileHashResult(
                    name,
                    sz,
                    GetCol("CRC32"),
                    GetCol("CRC64"),
                    GetCol("SHA1"),
                    GetCol("SHA256"),
                    GetCol("BLAKE2sp")));
            }
        }

        return results;
    }
}
