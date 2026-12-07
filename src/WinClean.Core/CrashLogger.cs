namespace WinClean.Core;

public static class CrashLogger
{
    public static void Log(string rootDir, string source, Exception ex)
    {
        try
        {
            var logDir = Path.Combine(rootDir, "data", "logs");
            Directory.CreateDirectory(logDir);
            var logFile = Path.Combine(logDir, $"crash_{DateTime.Now:yyyyMMdd}.log");
            var entry = $"[{DateTime.Now:HH:mm:ss}] [{source}] {ex.GetType().Name}: {ex.Message}{Environment.NewLine}{ex.StackTrace}{Environment.NewLine}---{Environment.NewLine}";
            File.AppendAllText(logFile, entry);
        }
        catch { }
    }
}
