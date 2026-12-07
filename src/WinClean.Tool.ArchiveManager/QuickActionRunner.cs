using System.Runtime.InteropServices;

namespace WinClean.Tool.ArchiveManager;

public sealed class QuickProgressForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(16, 18, 24);
    private static readonly Color BgCard = Color.FromArgb(26, 30, 40);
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
    private int _pct;

    private QuickProgressForm(string title)
    {
        Text = "WinClean 7-Zip";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Size = new Size(460, 170);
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
            Size = new Size(410, 22),
            AutoEllipsis = true
        };
        _statusLbl = new Label
        {
            Text = "Đang khởi tạo 7-Zip...",
            ForeColor = TextSecondary,
            Location = new Point(16, 40),
            Size = new Size(410, 20),
            AutoEllipsis = true
        };

        _track = new Panel { Location = new Point(16, 70), Size = new Size(310, 24), BackColor = BgInput };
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
            Location = new Point(338, 68),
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
        List<string> args;
        bool showSuccessPopup = mode == "--test";

        switch (mode)
        {
            case "--extract-here":
                var dirHere = Path.GetDirectoryName(targets[0]) ?? Environment.CurrentDirectory;
                title = $"Giải nén: {Path.GetFileName(targets[0])}";
                args = ["x", "-aoa", "-bsp1", "-sccUTF-8", "-y", $"-o{dirHere}", targets[0]];
                break;

            case "--extract-sub":
                var parent = Path.GetDirectoryName(targets[0]) ?? Environment.CurrentDirectory;
                var sub = Path.Combine(parent, Path.GetFileNameWithoutExtension(targets[0]));
                Directory.CreateDirectory(sub);
                title = $"Giải nén vào thư mục: {Path.GetFileName(sub)}";
                args = ["x", "-aoa", "-bsp1", "-sccUTF-8", "-y", $"-o{sub}", targets[0]];
                break;

            case "--test":
                title = $"Kiểm tra toàn vẹn: {Path.GetFileName(targets[0])}";
                args = ["t", "-bsp1", "-sccUTF-8", "-y", targets[0]];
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
                args = ["a", $"-t{fmt}", "-mx=5", "-mmt=on", "-bsp1", "-sccUTF-8", "-y", outFile];
                args.AddRange(targets);
                break;

            default:
                return;
        }

        using var form = new QuickProgressForm(title);
        form.Shown += async (_, _) =>
        {
            try
            {
                var res = await SevenZipEngine.RunAsync(
                    args,
                    (pct, msg) => form.BeginInvoke(() =>
                    {
                        form._pct = pct;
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
                }
                else
                {
                    MessageBox.Show($"Thao tác thất bại (ExitCode {res.ExitCode}).\n{res.Error}",
                        "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
