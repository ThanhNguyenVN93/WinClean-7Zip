namespace WinClean.Tool.ArchiveManager;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var exeName = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "");
        if (args.Length == 0 && exeName.Contains("Setup", StringComparison.OrdinalIgnoreCase))
        {
            Application.Run(new SetupForm());
            return;
        }

        if (args.Length > 0)
        {
            var mode = args[0].ToLowerInvariant();
            switch (mode)
            {
                case "--setup":
                    Application.Run(new SetupForm());
                    return;

                case "--uninstall":
                    if (MessageBox.Show("Gỡ cài đặt WinClean 7-Zip khỏi máy?", "Gỡ cài đặt",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        ShellIntegration.Uninstall(removeFiles: true);
                        MessageBox.Show("Đã gỡ cài đặt hoàn tất.", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return;

                case "--extract-here":
                case "--extract-sub":
                case "--extract-smart":
                case "--extract-to":
                case "--test":
                case "--compress-7z":
                case "--compress-zip":
                    QuickProgressForm.RunCliAction(mode, args.Skip(1).ToArray());
                    return;

                case "--compress-ui":
                    Application.Run(new ArchiveManagerForm(args.Length > 1 ? args[1] : null));
                    return;
            }
        }

        var initialPath = args.Length > 0 ? args[0] : null;
        Application.Run(new ArchiveManagerForm(initialPath));
    }
}
