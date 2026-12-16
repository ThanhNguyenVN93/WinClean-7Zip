using System.Runtime.InteropServices;

namespace WinClean.Tool.ArchiveManager;

public sealed class PasswordPromptForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(16, 18, 24);
    private static readonly Color BgInput = Color.FromArgb(20, 23, 31);
    private static readonly Color Accent = Color.FromArgb(59, 130, 246);
    private static readonly Color BtnNeutral = Color.FromArgb(51, 59, 77);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 246);
    private static readonly Color TextSecondary = Color.FromArgb(156, 163, 175);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly TextBox _passBox;

    public string Password => _passBox.Text;

    public PasswordPromptForm(string archiveName, bool wrongPrevious)
    {
        Text = "Nhập mật khẩu Archive";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(400, 155);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);

        HandleCreated += (_, _) =>
        {
            int dark = 1;
            _ = DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        };

        var msgLbl = new Label
        {
            Text = wrongPrevious
                ? $"Mật khẩu không đúng! Nhập lại mật khẩu cho:\n{archiveName}"
                : $"Tệp nén được bảo vệ bằng mật khẩu:\n{archiveName}",
            ForeColor = wrongPrevious ? Color.FromArgb(248, 113, 113) : TextPrimary,
            Location = new Point(16, 14),
            Size = new Size(368, 38),
            AutoEllipsis = true,
            UseMnemonic = false
        };

        _passBox = new TextBox
        {
            Location = new Point(16, 60),
            Size = new Size(368, 26),
            BackColor = BgInput,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            UseSystemPasswordChar = true
        };

        var showChk = new CheckBox
        {
            Text = "Hiện mật khẩu",
            Location = new Point(16, 94),
            AutoSize = true,
            ForeColor = TextSecondary
        };
        showChk.CheckedChanged += (_, _) => _passBox.UseSystemPasswordChar = !showChk.Checked;

        var okBtn = new Button
        {
            Text = "Tiếp tục",
            DialogResult = DialogResult.OK,
            Location = new Point(204, 110),
            Size = new Size(90, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = Accent,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        okBtn.FlatAppearance.BorderSize = 0;

        var cancelBtn = new Button
        {
            Text = "Hủy",
            DialogResult = DialogResult.Cancel,
            Location = new Point(302, 110),
            Size = new Size(82, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = BtnNeutral,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        cancelBtn.FlatAppearance.BorderSize = 0;

        AcceptButton = okBtn;
        CancelButton = cancelBtn;

        Controls.AddRange([msgLbl, _passBox, showChk, okBtn, cancelBtn]);
        Shown += (_, _) => _passBox.Focus();
    }
}

public sealed class QuickProgressForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(16, 18, 24);
    private static readonly Color BgInput = Color.FromArgb(20, 23, 31);
    private static readonly Color BorderSubtle = Color.FromArgb(48, 56, 74);
    private static readonly Color Accent = Color.FromArgb(59, 130, 246);
    private static readonly Color Red = Color.FromArgb(220, 38, 38);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 246);
    private static readonly Color TextSecondary = Color.FromArgb(156, 163, 175);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly Label _titleLbl;
    private readonly Label _statusLbl;
    private readonly Panel _track;
    private readonly Panel _fill;
    private readonly Label _pctLbl;
    private readonly CancellationTokenSource _cts = new();

    private QuickProgressForm(string title)
    {
        Text = "WinClean 7-Zip";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(460, 128);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);

        HandleCreated += (_, _) =>
        {
            int dark = 1;
            _ = DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        };

        _titleLbl = new Label
        {
            Text = title,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Location = new Point(16, 14),
            Size = new Size(428, 22),
            AutoEllipsis = true,
            UseMnemonic = false
        };
        _statusLbl = new Label
        {
            Text = "Đang khởi tạo 7-Zip...",
            ForeColor = TextSecondary,
            Location = new Point(16, 40),
            Size = new Size(428, 20),
            AutoEllipsis = true,
            UseMnemonic = false
        };

        _track = new Panel { Location = new Point(16, 72), Size = new Size(330, 26), BackColor = BgInput };
        _fill = new Panel { Dock = DockStyle.Left, Width = 0, BackColor = Accent };
        _pctLbl = new Label
        {
            Dock = DockStyle.Fill,
            Text = "0%",
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        };
        _track.Controls.Add(_pctLbl);
        _track.Controls.Add(_fill);
        _track.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderSubtle);
            e.Graphics.DrawRectangle(pen, 0, 0, _track.Width - 1, _track.Height - 1);
        };

        var cancelBtn = new Button
        {
            Text = "Hủy",
            Location = new Point(356, 71),
            Size = new Size(88, 28),
            FlatStyle = FlatStyle.Flat,
            BackColor = Red,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        cancelBtn.FlatAppearance.BorderSize = 0;
        cancelBtn.Click += (_, _) => _cts.Cancel();

        Controls.AddRange([_titleLbl, _statusLbl, _track, cancelBtn]);
    }

    public static void RunCliAction(string mode, string[] targets)
    {
        if (targets.Length == 0) return;

        string title;
        List<string> baseArgs;
        bool supportsPassword = false;
        bool showSuccessPopup = mode == "--test";

        switch (mode)
        {
            case "--extract-here":
                var dirHere = Path.GetDirectoryName(targets[0]) ?? Environment.CurrentDirectory;
                title = $"Giải nén: {Path.GetFileName(targets[0])}";
                baseArgs = ["x", "-aoa", "-bsp1", "-sccUTF-8", "-y", $"-o{dirHere}"];
                supportsPassword = true;
                break;

            case "--extract-sub":
                var parent = Path.GetDirectoryName(targets[0]) ?? Environment.CurrentDirectory;
                var sub = Path.Combine(parent, Path.GetFileNameWithoutExtension(targets[0]));
                Directory.CreateDirectory(sub);
                title = $"Giải nén vào thư mục: {Path.GetFileName(sub)}";
                baseArgs = ["x", "-aoa", "-bsp1", "-sccUTF-8", "-y", $"-o{sub}"];
                supportsPassword = true;
                break;

            case "--extract-smart":
                var smartParent = Path.GetDirectoryName(targets[0]) ?? Environment.CurrentDirectory;
                string smartOut;
                try
                {
                    var info = SevenZipEngine.ListArchiveAsync(targets[0]).GetAwaiter().GetResult();
                    smartOut = SevenZipEngine.ComputeSmartExtractTarget(info, targets[0], smartParent);
                }
                catch
                {
                    smartOut = Path.Combine(smartParent, Path.GetFileNameWithoutExtension(targets[0]));
                }
                Directory.CreateDirectory(smartOut);
                title = $"Giải nén thông minh: {Path.GetFileName(targets[0])}";
                baseArgs = ["x", "-aoa", "-bsp1", "-sccUTF-8", "-y", $"-o{smartOut}"];
                supportsPassword = true;
                break;

            case "--extract-to":
                using (var dlg = new FolderBrowserDialog
                {
                    Description = $"Chọn thư mục giải nén cho {Path.GetFileName(targets[0])}",
                    InitialDirectory = Path.GetDirectoryName(targets[0]) ?? Environment.CurrentDirectory
                })
                {
                    if (dlg.ShowDialog() != DialogResult.OK) return;
                    title = $"Giải nén tới {Path.GetFileName(dlg.SelectedPath)}: {Path.GetFileName(targets[0])}";
                    baseArgs = ["x", "-aoa", "-bsp1", "-sccUTF-8", "-y", $"-o{dlg.SelectedPath}"];
                    supportsPassword = true;
                }
                break;

            case "--test":
                title = $"Kiểm tra toàn vẹn: {Path.GetFileName(targets[0])}";
                baseArgs = ["t", "-bsp1", "-sccUTF-8", "-y"];
                supportsPassword = true;
                break;

            case "--compress-7z":
            case "--compress-zip":
                var fmt = mode == "--compress-zip" ? "zip" : "7z";
                var first = targets[0];
                var outDir = Path.GetDirectoryName(first) ?? Environment.CurrentDirectory;
                var baseName = Path.GetFileNameWithoutExtension(first);
                if (string.IsNullOrEmpty(baseName)) baseName = "Archive";
                var outFile = Path.Combine(outDir, $"{baseName}.{fmt}");
                title = $"Đang nén thành {Path.GetFileName(outFile)}";
                baseArgs = ["a", $"-t{fmt}", "-mx=5", "-mmt=on", "-bsp1", "-sccUTF-8", "-y", outFile];
                baseArgs.AddRange(targets);
                break;

            default:
                return;
        }

        using var form = new QuickProgressForm(title);
        form.Shown += async (_, _) =>
        {
            try
            {
                string? password = null;
                bool wrongPrev = false;

                while (true)
                {
                    var runArgs = new List<string>(baseArgs);
                    if (supportsPassword)
                    {
                        runArgs.Add(string.IsNullOrEmpty(password) ? "-p" : $"-p{password}");
                        runArgs.Add(targets[0]);
                    }

                    var res = await SevenZipEngine.RunAsync(
                        runArgs,
                        (pct, msg) => form.BeginInvoke(() =>
                        {
                            form._fill.Width = (int)(form._track.ClientSize.Width * (pct / 100.0));
                            form._pctLbl.Text = $"{pct}%";
                            form._statusLbl.Text = msg;
                        }),
                        null,
                        form._cts.Token);

                    if (res.Success)
                    {
                        if (showSuccessPopup)
                            MessageBox.Show("Kiểm tra hoàn tất: Everything is Ok!\nTệp nén toàn vẹn, không có lỗi.",
                                "WinClean 7-Zip Test", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        break;
                    }

                    var combined = res.Output + "\n" + res.Error;
                    bool isPasswordIssue = supportsPassword && (
                        combined.Contains("Wrong password", StringComparison.OrdinalIgnoreCase) ||
                        combined.Contains("Enter password", StringComparison.OrdinalIgnoreCase) ||
                        combined.Contains("Cannot open encrypted archive", StringComparison.OrdinalIgnoreCase) ||
                        combined.Contains("Data Error in encrypted file", StringComparison.OrdinalIgnoreCase));

                    if (isPasswordIssue)
                    {
                        form.Hide();
                        using var pwdDlg = new PasswordPromptForm(Path.GetFileName(targets[0]), wrongPrev);
                        if (pwdDlg.ShowDialog() != DialogResult.OK)
                            break;

                        password = pwdDlg.Password;
                        wrongPrev = true;
                        form._fill.Width = 0;
                        form._pctLbl.Text = "0%";
                        form._statusLbl.Text = "Đang thử lại với mật khẩu...";
                        form.Show();
                        continue;
                    }

                    MessageBox.Show($"Thao tác thất bại (ExitCode {res.ExitCode}).\n{res.Error}",
                        "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    break;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                form.Close();
            }
        };
        Application.Run(form);
    }
}
