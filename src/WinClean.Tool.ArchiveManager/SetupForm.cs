using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinClean.Tool.ArchiveManager;

public sealed class SetupForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(16, 18, 24);
    private static readonly Color BgCard = Color.FromArgb(26, 30, 40);
    private static readonly Color BgInput = Color.FromArgb(20, 23, 31);
    private static readonly Color BorderSubtle = Color.FromArgb(48, 56, 74);
    private static readonly Color Accent = Color.FromArgb(59, 130, 246);
    private static readonly Color Green = Color.FromArgb(16, 185, 129);
    private static readonly Color Red = Color.FromArgb(220, 38, 38);
    private static readonly Color BtnNeutral = Color.FromArgb(51, 59, 77);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 246);
    private static readonly Color TextSecondary = Color.FromArgb(156, 163, 175);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly TextBox _dirBox;
    private readonly CheckBox _assocChk;
    private readonly CheckBox _contextChk;
    private readonly CheckBox _shortcutChk;
    private readonly Label _statusLbl;
    private readonly Button _installBtn;
    private readonly Button _uninstallBtn;

    public SetupForm()
    {
        Text = "Cài đặt WinClean 7-Zip Archive Manager";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(560, 420);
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

        var header = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = BgCard };
        header.Controls.Add(new Label
        {
            Text = "WinClean 7-Zip Setup",
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = TextPrimary,
            Location = new Point(20, 11),
            AutoSize = true,
            UseMnemonic = false
        });
        header.Controls.Add(new Label
        {
            Text = "Nhân 7-Zip 26.04 x64  •  Nhẹ, nhanh, hỗ trợ menu chuột phải & liên kết file nén",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = TextSecondary,
            Location = new Point(20, 39),
            AutoSize = true,
            UseMnemonic = false
        });
        header.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = BorderSubtle });

        var body = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };

        body.Controls.Add(new Label
        {
            Text = "Thư mục cài đặt (Destination folder):",
            ForeColor = TextSecondary,
            Location = new Point(20, 16),
            AutoSize = true,
            UseMnemonic = false
        });

        _dirBox = new TextBox
        {
            Text = ShellIntegration.IsInstalled(out var existingExe) && existingExe is not null
                ? Path.GetDirectoryName(existingExe)!
                : ShellIntegration.DefaultInstallDir,
            Location = new Point(20, 40),
            Size = new Size(424, 26),
            BackColor = BgInput,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };

        var browseBtn = MakeButton("Chọn...", BtnNeutral, 86, 26);
        browseBtn.Location = new Point(454, 39);
        browseBtn.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { SelectedPath = _dirBox.Text };
            if (dlg.ShowDialog() == DialogResult.OK)
                _dirBox.Text = dlg.SelectedPath;
        };

        var optWrap = new Panel
        {
            Location = new Point(20, 82),
            Size = new Size(520, 178),
            BackColor = BorderSubtle,
            Padding = new Padding(1)
        };
        var optCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgCard
        };

        _assocChk = new CheckBox
        {
            Text = "Đặt làm ứng dụng mặc định (.7z, .zip, .rar, .tar, .gz, .xz, .wim, .iso, .cab)",
            Checked = true,
            Location = new Point(16, 16),
            Size = new Size(488, 24),
            ForeColor = TextPrimary,
            UseMnemonic = false
        };

        _contextChk = new CheckBox
        {
            Text = "Thêm vào menu chuột phải Windows Explorer (Nén / Giải nén / Test)",
            Checked = true,
            Location = new Point(16, 48),
            Size = new Size(488, 24),
            ForeColor = TextPrimary,
            UseMnemonic = false
        };

        _shortcutChk = new CheckBox
        {
            Text = "Tạo shortcut trên Desktop & Start Menu",
            Checked = true,
            Location = new Point(16, 80),
            Size = new Size(488, 24),
            ForeColor = TextPrimary,
            UseMnemonic = false
        };

        var win11Hint = new Label
        {
            Text = "Lưu ý Windows 10/11: Nếu .zip/.rar đã bị ứng dụng khác khóa UserChoice,\nbạn có thể bấm 'Mở Default Apps' sau khi cài để chọn WinClean 7-Zip.",
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 8.2f),
            Location = new Point(16, 118),
            Size = new Size(488, 40),
            UseMnemonic = false
        };

        optCard.Controls.AddRange([_assocChk, _contextChk, _shortcutChk, win11Hint]);
        optWrap.Controls.Add(optCard);

        _statusLbl = new Label
        {
            Text = ShellIntegration.IsInstalled(out _) ? "Trạng thái: Đã cài đặt trên máy" : "Trạng thái: Sẵn sàng cài đặt",
            ForeColor = Accent,
            Location = new Point(20, 272),
            Size = new Size(520, 22),
            UseMnemonic = false
        };

        body.Controls.AddRange([_dirBox, browseBtn, optWrap, _statusLbl]);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = BgCard };
        footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = BorderSubtle });

        _installBtn = MakeButton("Cài đặt (Install)", Green, 142, 32);
        _installBtn.Location = new Point(398, 12);
        _installBtn.Click += (_, _) => RunInstall();

        var defAppsBtn = MakeButton("Mở Default Apps", Accent, 134, 32);
        defAppsBtn.Location = new Point(254, 12);
        defAppsBtn.Click += (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true }); } catch { }
        };

        _uninstallBtn = MakeButton("Gỡ cài đặt", Red, 105, 32);
        _uninstallBtn.Location = new Point(20, 12);
        _uninstallBtn.Visible = ShellIntegration.IsInstalled(out _);
        _uninstallBtn.Click += (_, _) => RunUninstall();

        footer.Controls.AddRange([_uninstallBtn, defAppsBtn, _installBtn]);

        Controls.Add(body);
        Controls.Add(footer);
        Controls.Add(header);

        Shown += (_, _) =>
        {
            _dirBox.SelectionStart = _dirBox.TextLength;
            _dirBox.SelectionLength = 0;
            _installBtn.Focus();
        };
    }

    private void RunInstall()
    {
        var dir = _dirBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(dir)) return;

        _installBtn.Enabled = false;
        _statusLbl.ForeColor = Accent;
        _statusLbl.Text = "Đang cài đặt và cấu hình Windows Registry...";
        Application.DoEvents();

        try
        {
            var exe = ShellIntegration.Install(dir, _assocChk.Checked, _contextChk.Checked, _shortcutChk.Checked);
            _statusLbl.ForeColor = Green;
            _statusLbl.Text = $"✓ Cài đặt thành công tại: {dir}";
            _uninstallBtn.Visible = true;

            if (MessageBox.Show(
                $"Cài đặt hoàn tất!\nĐường dẫn: {exe}\n\nBạn có muốn mở WinClean 7-Zip ngay bây giờ?",
                "WinClean 7-Zip Setup",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information) == DialogResult.Yes)
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                Close();
            }
        }
        catch (Exception ex)
        {
            _statusLbl.ForeColor = Red;
            _statusLbl.Text = "Lỗi cài đặt: " + ex.Message;
            MessageBox.Show("Cài đặt thất bại:\n" + ex.Message, "Setup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _installBtn.Enabled = true;
        }
    }

    private void RunUninstall()
    {
        if (MessageBox.Show("Gỡ bỏ WinClean 7-Zip, menu chuột phải và liên kết file?", "Gỡ cài đặt",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        ShellIntegration.Uninstall(removeFiles: true);
        _statusLbl.ForeColor = TextSecondary;
        _statusLbl.Text = "Đã gỡ cài đặt hoàn tất.";
        _uninstallBtn.Visible = false;
        MessageBox.Show("Đã gỡ cài đặt WinClean 7-Zip.", "Uninstall", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static Button MakeButton(string text, Color back, int w, int h)
    {
        var btn = new Button
        {
            Text = text,
            Size = new Size(w, h),
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }
}
