using System.Runtime.InteropServices;
using WinClean.Core;

namespace WinClean.Tool.ArchiveManager;

public sealed class ArchiveManagerForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(16, 18, 24);
    private static readonly Color BgCard = Color.FromArgb(26, 30, 40);
    private static readonly Color BgCardAlt = Color.FromArgb(33, 38, 50);
    private static readonly Color BgInput = Color.FromArgb(20, 23, 31);
    private static readonly Color BorderSubtle = Color.FromArgb(48, 56, 74);
    private static readonly Color Accent = Color.FromArgb(59, 130, 246);
    private static readonly Color Green = Color.FromArgb(16, 185, 129);
    private static readonly Color Amber = Color.FromArgb(217, 119, 6);
    private static readonly Color Red = Color.FromArgb(220, 38, 38);
    private static readonly Color BtnNeutral = Color.FromArgb(51, 59, 77);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 246);
    private static readonly Color TextSecondary = Color.FromArgb(156, 163, 175);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly List<(Button TabBtn, Panel Page)> _tabPages = new();
    private readonly Panel _contentHost;
    private readonly Panel _progressTrack;
    private readonly Panel _progressFill;
    private readonly Label _progressPctLabel;
    private readonly Label _statusLabel;
    private readonly Button _cancelBtn;

    // Tab 1: Compress
    private readonly DataGridView _compressGrid;
    private readonly TextBox _compOutputBox;
    private readonly ComboBox _compFormatBox;
    private readonly ComboBox _compLevelBox;
    private readonly ComboBox _compMethodBox;
    private readonly ComboBox _compSplitBox;
    private readonly CheckBox _compSolidChk;
    private readonly CheckBox _compEncHeadersChk;
    private readonly CheckBox _compDeleteSrcChk;
    private readonly TextBox _compPassBox;
    private readonly Button _compRunBtn;

    // Tab 2: Extract / Browse / Test
    private readonly TextBox _archPathBox;
    private readonly TextBox _extOutputBox;
    private readonly TextBox _extPassBox;
    private readonly ComboBox _extOverwriteBox;
    private readonly CheckBox _extKeepPathsChk;
    private readonly Label _archInfoLabel;
    private readonly DataGridView _archGrid;
    private readonly Button _extAllBtn;
    private readonly Button _extSelBtn;
    private readonly Button _testArchBtn;
    private readonly Button _delEntryBtn;

    // Tab 3: Hash Check
    private readonly DataGridView _hashGrid;
    private readonly TextBox _hashCompareBox;
    private readonly Label _hashCompareResult;
    private readonly Button _hashRunBtn;

    // Tab 4: Log & Benchmark
    private readonly RichTextBox _logBox;
    private readonly Button _benchBtn;

    private int _activeTab;
    private int _progressValue;
    private CancellationTokenSource? _cts;
    private bool _isBusy;

    private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".7z", ".zip", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".tbz2",
        ".xz", ".txz", ".wim", ".iso", ".cab", ".arj", ".lzh", ".zst"
    };

    public ArchiveManagerForm(string? initialPath = null)
    {
        Text = "WinClean - 7-Zip Archive Manager";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Size = new Size(1060, 700);
        MinimumSize = new Size(900, 580);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);
        AllowDrop = true;

        HandleCreated += (_, _) =>
        {
            int dark = 1;
            _ = DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        };

        // Top Header + Custom Dark Tab Bar
        var headerWrap = new Panel
        {
            Dock = DockStyle.Top,
            Height = 104,
            BackColor = BgCard
        };

        var titleLbl = new Label
        {
            Text = "7-Zip Archive Manager",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            ForeColor = TextPrimary,
            Location = new Point(18, 10),
            AutoSize = true
        };
        var subLbl = new Label
        {
            Text = "Nhân 7-Zip 26.04 x64  •  Nén / Giải nén / Test CRC / Hash Check  •  Kéo thả tệp vào cửa sổ",
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = TextSecondary,
            Location = new Point(18, 36),
            AutoSize = true
        };

        var tabBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            BackColor = BgCard,
            Padding = new Padding(14, 4, 14, 0),
            WrapContents = false
        };

        var divider = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 1,
            BackColor = BorderSubtle
        };

        var updateBtn = MakeButton("⟳ Cập nhật", BtnNeutral, 108, 30);
        updateBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        updateBtn.Location = new Point(headerWrap.Width - 322, 16);
        updateBtn.Click += async (_, _) => await CheckForUpdatesAsync(silent: false);

        var setupBtn = MakeButton("⚙ Cài đặt / Menu chuột phải", BtnNeutral, 188, 30);
        setupBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        setupBtn.Location = new Point(headerWrap.Width - 206, 16);
        setupBtn.Click += (_, _) =>
        {
            using var dlg = new SetupForm();
            dlg.ShowDialog(this);
        };

        headerWrap.Controls.Add(updateBtn);
        headerWrap.Controls.Add(setupBtn);
        headerWrap.Controls.Add(titleLbl);
        headerWrap.Controls.Add(subLbl);
        headerWrap.Controls.Add(tabBar);
        headerWrap.Controls.Add(divider);

        // Bottom Status & Custom Progress Bar
        var bottomBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
            BackColor = BgCard
        };
        var bottomTopBorder = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = BorderSubtle
        };
        var bottomInner = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgCard,
            Padding = new Padding(16, 7, 16, 7)
        };

        _statusLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Sẵn sàng (7-Zip Engine Ready)",
            ForeColor = TextSecondary,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };

        _progressTrack = new Panel
        {
            Dock = DockStyle.Right,
            Width = 220,
            BackColor = BgInput
        };
        _progressFill = new Panel
        {
            Dock = DockStyle.Left,
            Width = 0,
            BackColor = Accent
        };
        _progressPctLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = "0%",
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        };
        _progressTrack.Controls.Add(_progressPctLabel);
        _progressTrack.Controls.Add(_progressFill);
        _progressTrack.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderSubtle);
            e.Graphics.DrawRectangle(pen, 0, 0, _progressTrack.Width - 1, _progressTrack.Height - 1);
        };
        _progressTrack.SizeChanged += (_, _) => UpdateProgressBarVisual();

        _cancelBtn = MakeButton("Hủy (Cancel)", BtnNeutral, 105, 28);
        _cancelBtn.Dock = DockStyle.Right;
        _cancelBtn.ForeColor = TextSecondary;
        _cancelBtn.Enabled = false;
        _cancelBtn.Click += (_, _) => _cts?.Cancel();

        bottomInner.Controls.Add(_statusLabel);
        bottomInner.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 10 });
        bottomInner.Controls.Add(_progressTrack);
        bottomInner.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 10 });
        bottomInner.Controls.Add(_cancelBtn);

        bottomBar.Controls.Add(bottomInner);
        bottomBar.Controls.Add(bottomTopBorder);

        // Content Host
        _contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BgDark,
            Padding = new Padding(14)
        };

        // --- TAB 1: COMPRESS ---
        var pageCompress = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
        _compressGrid = MakeGrid();
        _compressGrid.Columns.Add("colName", "Tên tệp / Thư mục");
        _compressGrid.Columns.Add("colType", "Loại");
        _compressGrid.Columns.Add("colSize", "Kích thước");
        _compressGrid.Columns.Add("colPath", "Đường dẫn");
        _compressGrid.Columns[0].FillWeight = 26;
        _compressGrid.Columns[1].FillWeight = 10;
        _compressGrid.Columns[2].FillWeight = 14;
        _compressGrid.Columns[3].FillWeight = 50;

        _compOutputBox = MakeTextBox();
        _compFormatBox = MakeCombo(["7z", "zip", "tar", "wim", "xz", "gzip", "bzip2"], 0);
        _compLevelBox = MakeCombo(["0 - Store", "1 - Fastest", "3 - Fast", "5 - Normal", "7 - Maximum", "9 - Ultra"], 3);
        _compMethodBox = MakeCombo(["Auto", "LZMA2", "LZMA", "Deflate", "Deflate64", "BZip2", "PPMd"], 0);
        _compSplitBox = MakeCombo(["Không chia", "10m", "50m", "100m", "700m", "4096m"], 0);
        _compSplitBox.DropDownStyle = ComboBoxStyle.DropDown;
        _compSolidChk = MakeCheck("Solid (-ms)", true);
        _compEncHeadersChk = MakeCheck("Mã hóa tên tệp (-mhe)", true);
        _compDeleteSrcChk = MakeCheck("Xóa nguồn sau khi nén", false);
        _compPassBox = MakeTextBox();
        _compPassBox.UseSystemPasswordChar = true;
        _compRunBtn = MakeButton("▶  Bắt đầu Nén", Green, 160, 34);
        BuildCompressPage(pageCompress);

        // --- TAB 2: EXTRACT & TEST ---
        var pageExtract = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
        _archPathBox = MakeTextBox();
        _extOutputBox = MakeTextBox();
        _extPassBox = MakeTextBox();
        _extPassBox.UseSystemPasswordChar = true;
        _extOverwriteBox = MakeCombo(["Ghi đè (-aoa)", "Bỏ qua (-aos)", "Đổi tên mới (-aou)", "Đổi tên cũ (-aot)"], 0);
        _extKeepPathsChk = MakeCheck("Giữ cấu trúc thư mục (x)", true);
        _archInfoLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 28,
            ForeColor = Accent,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Text = "Chưa mở tệp nén nào. Nhấn 'Mở Archive...' hoặc kéo thả tệp vào đây.",
            TextAlign = ContentAlignment.MiddleLeft
        };
        _archGrid = MakeGrid();
        _archGrid.Columns.Add("colPath", "Đường dẫn trong Archive");
        _archGrid.Columns.Add("colSize", "Kích thước");
        _archGrid.Columns.Add("colPacked", "Đã nén");
        _archGrid.Columns.Add("colMod", "Ngày sửa");
        _archGrid.Columns.Add("colCrc", "CRC");
        _archGrid.Columns.Add("colMethod", "Method");
        _archGrid.Columns.Add("colEnc", "Mã hóa");
        _archGrid.Columns[0].FillWeight = 36;
        _archGrid.Columns[1].FillWeight = 11;
        _archGrid.Columns[2].FillWeight = 11;
        _archGrid.Columns[3].FillWeight = 16;
        _archGrid.Columns[4].FillWeight = 10;
        _archGrid.Columns[5].FillWeight = 10;
        _archGrid.Columns[6].FillWeight = 6;

        _extAllBtn = MakeButton("Giải nén Tất cả", Green, 138, 32);
        _extSelBtn = MakeButton("Giải nén Mục chọn", Accent, 148, 32);
        _testArchBtn = MakeButton("✓ Test / Check Lỗi", Amber, 148, 32);
        _delEntryBtn = MakeButton("Xóa mục chọn", Red, 122, 32);
        BuildExtractPage(pageExtract);

        // --- TAB 3: HASH CHECK ---
        var pageHash = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
        _hashGrid = MakeGrid();
        _hashGrid.Columns.Add("colFile", "Tên tệp");
        _hashGrid.Columns.Add("colSize", "Size");
        _hashGrid.Columns.Add("colCrc32", "CRC32");
        _hashGrid.Columns.Add("colSha1", "SHA1");
        _hashGrid.Columns.Add("colSha256", "SHA256");
        _hashGrid.Columns.Add("colBlake", "BLAKE2sp");
        _hashGrid.Columns[0].FillWeight = 18;
        _hashGrid.Columns[1].FillWeight = 9;
        _hashGrid.Columns[2].FillWeight = 10;
        _hashGrid.Columns[3].FillWeight = 19;
        _hashGrid.Columns[4].FillWeight = 26;
        _hashGrid.Columns[5].FillWeight = 18;

        _hashCompareBox = MakeTextBox();
        _hashCompareBox.PlaceholderText = "Dán mã CRC32 / SHA1 / SHA256 / BLAKE2sp cần đối chiếu vào đây...";
        _hashCompareResult = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = TextSecondary,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = ""
        };
        _hashRunBtn = MakeButton("Tính lại Hash", Accent, 125, 30);
        BuildHashPage(pageHash);

        // --- TAB 4: LOG & BENCHMARK ---
        var pageLog = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
        _logBox = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BackColor = BgInput,
            ForeColor = Color.FromArgb(209, 213, 219),
            BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 9.5f)
        };
        _benchBtn = MakeButton("Chạy Benchmark CPU 7-Zip", Accent, 200, 32);
        BuildLogPage(pageLog);

        AddTab(tabBar, "Nén (Compress)", pageCompress, 0);
        AddTab(tabBar, "Giải nén & Test", pageExtract, 1);
        AddTab(tabBar, "Kiểm tra Hash", pageHash, 2);
        AddTab(tabBar, "Console & Benchmark", pageLog, 3);
        SelectTab(0);

        Controls.Add(_contentHost);
        Controls.Add(bottomBar);
        Controls.Add(headerWrap);

        DragEnter += (_, e) =>
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
                e.Effect = DragDropEffects.Copy;
        };
        DragDrop += async (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
                return;
            await HandleDroppedFilesAsync(files);
        };

        if (!string.IsNullOrWhiteSpace(initialPath) && (File.Exists(initialPath) || Directory.Exists(initialPath)))
            Shown += async (_, _) => await HandleDroppedFilesAsync([initialPath]);

        Shown += async (_, _) => await CheckForUpdatesAsync(silent: true);
    }

    private void AddTab(FlowLayoutPanel tabBar, string title, Panel page, int index)
    {
        var btn = new Button
        {
            Text = title,
            Height = 36,
            AutoSize = true,
            MinimumSize = new Size(135, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = BgCard,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 6, 0),
            Padding = new Padding(12, 0, 12, 0)
        };
        btn.FlatAppearance.BorderSize = 0;
        btn.Click += (_, _) => SelectTab(index);

        page.Visible = false;
        _contentHost.Controls.Add(page);
        tabBar.Controls.Add(btn);
        _tabPages.Add((btn, page));
    }

    private void SelectTab(int index)
    {
        _activeTab = index;
        for (int i = 0; i < _tabPages.Count; i++)
        {
            bool active = i == index;
            var (btn, page) = _tabPages[i];
            btn.BackColor = active ? Accent : BgCardAlt;
            btn.ForeColor = active ? Color.White : TextSecondary;
            page.Visible = active;
            if (active) page.BringToFront();
        }
    }

    private void BuildCompressPage(Panel page)
    {
        var toolRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = BgDark,
            Padding = new Padding(0, 0, 0, 8)
        };
        var addFilesBtn = MakeButton("+ Thêm Tệp", Accent, 115, 30);
        var addFolderBtn = MakeButton("+ Thêm Thư mục", Accent, 135, 30);
        var removeBtn = MakeButton("Xóa mục chọn", BtnNeutral, 120, 30);
        var clearBtn = MakeButton("Xóa tất cả", BtnNeutral, 105, 30);

        addFilesBtn.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Multiselect = true };
            if (dlg.ShowDialog() == DialogResult.OK)
                AddCompressItems(dlg.FileNames);
        };
        addFolderBtn.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog();
            if (dlg.ShowDialog() == DialogResult.OK)
                AddCompressItems([dlg.SelectedPath]);
        };
        removeBtn.Click += (_, _) =>
        {
            foreach (DataGridViewRow row in _compressGrid.SelectedRows.Cast<DataGridViewRow>().ToList())
                _compressGrid.Rows.Remove(row);
        };
        clearBtn.Click += (_, _) => _compressGrid.Rows.Clear();
        toolRow.Controls.AddRange([addFilesBtn, addFolderBtn, removeBtn, clearBtn]);

        var optsCard = MakeCardPanel(168);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 8,
            RowCount = 4,
            BackColor = BgCard
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 85));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 75));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

        // Row 0: Output file + Browse
        layout.Controls.Add(MakeFieldLabel("Tệp đầu ra:"), 0, 0);
        _compOutputBox.Dock = DockStyle.Fill;
        _compOutputBox.Margin = new Padding(0, 5, 8, 5);
        layout.Controls.Add(_compOutputBox, 1, 0);
        layout.SetColumnSpan(_compOutputBox, 6);

        var browseOutBtn = MakeButton("Chọn nơi lưu...", BtnNeutral, 120, 28);
        browseOutBtn.Dock = DockStyle.Fill;
        browseOutBtn.Margin = new Padding(0, 3, 0, 3);
        browseOutBtn.Click += (_, _) =>
        {
            var fmt = _compFormatBox.SelectedItem?.ToString() ?? "7z";
            var ext = FormatToExt(fmt);
            using var dlg = new SaveFileDialog
            {
                Filter = $"Archive (*.{ext})|*.{ext}|All files (*.*)|*.*",
                FileName = Path.GetFileName(_compOutputBox.Text)
            };
            if (dlg.ShowDialog() == DialogResult.OK)
                _compOutputBox.Text = dlg.FileName;
        };
        layout.Controls.Add(browseOutBtn, 7, 0);

        // Row 1: Format, Level, Method, Split
        _compFormatBox.SelectedIndexChanged += (_, _) => UpdateOutputExtension();
        layout.Controls.Add(MakeFieldLabel("Định dạng:"), 0, 1);
        layout.Controls.Add(DockCombo(_compFormatBox), 1, 1);
        layout.Controls.Add(MakeFieldLabel("Mức nén:"), 2, 1);
        layout.Controls.Add(DockCombo(_compLevelBox), 3, 1);
        layout.Controls.Add(MakeFieldLabel("Thuật toán:"), 4, 1);
        layout.Controls.Add(DockCombo(_compMethodBox), 5, 1);
        layout.Controls.Add(MakeFieldLabel("Chia nhỏ:"), 6, 1);
        layout.Controls.Add(DockCombo(_compSplitBox), 7, 1);

        // Row 2: Password + checkboxes
        layout.Controls.Add(MakeFieldLabel("Mật khẩu:"), 0, 2);
        _compPassBox.Dock = DockStyle.Fill;
        _compPassBox.Margin = new Padding(0, 5, 10, 5);
        layout.Controls.Add(_compPassBox, 1, 2);
        layout.SetColumnSpan(_compPassBox, 2);

        var chkFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = BgCard,
            Padding = new Padding(6, 5, 0, 0),
            WrapContents = false
        };
        chkFlow.Controls.AddRange([_compEncHeadersChk, _compSolidChk, _compDeleteSrcChk]);
        layout.Controls.Add(chkFlow, 3, 2);
        layout.SetColumnSpan(chkFlow, 5);

        // Row 3: Run button
        _compRunBtn.Margin = new Padding(0, 4, 0, 0);
        layout.Controls.Add(_compRunBtn, 0, 3);
        layout.SetColumnSpan(_compRunBtn, 2);
        _compRunBtn.Click += async (_, _) => await RunCompressAsync();

        optsCard.Controls.Add(layout);

        var gridWrap = WrapGrid(_compressGrid);
        page.Controls.Add(gridWrap);
        page.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 10 });
        page.Controls.Add(optsCard);
        page.Controls.Add(toolRow);
    }

    private void BuildExtractPage(Panel page)
    {
        var topCard = MakeCardPanel(90);
        var topLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 2,
            BackColor = BgCard
        };
        topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        topLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 85));
        topLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        topLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

        topLayout.Controls.Add(MakeFieldLabel("Tệp Archive:"), 0, 0);
        _archPathBox.Dock = DockStyle.Fill;
        _archPathBox.Margin = new Padding(0, 5, 8, 5);
        topLayout.Controls.Add(_archPathBox, 1, 0);

        var openArchBtn = MakeButton("Mở Archive...", Accent, 118, 28);
        openArchBtn.Dock = DockStyle.Fill;
        openArchBtn.Margin = new Padding(0, 3, 6, 3);
        openArchBtn.Click += async (_, _) =>
        {
            using var dlg = new OpenFileDialog
            {
                Filter = "Archives|*.7z;*.zip;*.rar;*.tar;*.gz;*.tgz;*.bz2;*.xz;*.wim;*.iso;*.cab|All files (*.*)|*.*"
            };
            if (dlg.ShowDialog() == DialogResult.OK)
                await OpenArchiveAsync(dlg.FileName);
        };
        topLayout.Controls.Add(openArchBtn, 2, 0);

        var reloadBtn = MakeButton("Tải lại", BtnNeutral, 80, 28);
        reloadBtn.Dock = DockStyle.Fill;
        reloadBtn.Margin = new Padding(0, 3, 0, 3);
        reloadBtn.Click += async (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_archPathBox.Text))
                await OpenArchiveAsync(_archPathBox.Text);
        };
        topLayout.Controls.Add(reloadBtn, 3, 0);

        topLayout.Controls.Add(MakeFieldLabel("Giải nén tới:"), 0, 1);
        _extOutputBox.Dock = DockStyle.Fill;
        _extOutputBox.Margin = new Padding(0, 5, 8, 5);
        topLayout.Controls.Add(_extOutputBox, 1, 1);

        var browseDestBtn = MakeButton("Chọn thư mục", BtnNeutral, 118, 28);
        browseDestBtn.Dock = DockStyle.Fill;
        browseDestBtn.Margin = new Padding(0, 3, 6, 3);
        browseDestBtn.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog();
            if (dlg.ShowDialog() == DialogResult.OK)
                _extOutputBox.Text = dlg.SelectedPath;
        };
        topLayout.Controls.Add(browseDestBtn, 2, 1);

        topCard.Controls.Add(topLayout);

        var actionCard = MakeCardPanel(96);
        var actLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 2,
            BackColor = BgCard
        };
        actLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        actLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        actLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        actLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        actLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        actLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        actLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        actLayout.Controls.Add(MakeFieldLabel("Mật khẩu:"), 0, 0);
        _extPassBox.Dock = DockStyle.Fill;
        _extPassBox.Margin = new Padding(0, 5, 12, 5);
        actLayout.Controls.Add(_extPassBox, 1, 0);

        actLayout.Controls.Add(MakeFieldLabel("Trùng tệp:"), 2, 0);
        actLayout.Controls.Add(DockCombo(_extOverwriteBox), 3, 0);

        _extKeepPathsChk.Margin = new Padding(8, 7, 0, 0);
        actLayout.Controls.Add(_extKeepPathsChk, 4, 0);

        var btnFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = BgCard, Padding = new Padding(0, 4, 0, 0) };
        btnFlow.Controls.AddRange([_extAllBtn, _extSelBtn, _testArchBtn, _delEntryBtn]);
        actLayout.Controls.Add(btnFlow, 0, 1);
        actLayout.SetColumnSpan(btnFlow, 5);

        _extAllBtn.Click += async (_, _) => await RunExtractAsync(selectedOnly: false);
        _extSelBtn.Click += async (_, _) => await RunExtractAsync(selectedOnly: true);
        _testArchBtn.Click += async (_, _) => await RunTestArchiveAsync();
        _delEntryBtn.Click += async (_, _) => await RunDeleteEntriesAsync();

        actionCard.Controls.Add(actLayout);

        var gridWrap = WrapGrid(_archGrid);
        page.Controls.Add(gridWrap);
        page.Controls.Add(_archInfoLabel);
        page.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 10 });
        page.Controls.Add(actionCard);
        page.Controls.Add(topCard);
    }

    private void BuildHashPage(Panel page)
    {
        var toolRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = BgDark,
            Padding = new Padding(0, 0, 0, 8)
        };
        var addFilesBtn = MakeButton("+ Chọn Tệp", Accent, 115, 30);
        var addFolderBtn = MakeButton("+ Chọn Thư mục", Accent, 135, 30);
        var copySha256Btn = MakeButton("Copy SHA256", BtnNeutral, 118, 30);
        var clearBtn = MakeButton("Xóa bảng", BtnNeutral, 95, 30);

        addFilesBtn.Click += async (_, _) =>
        {
            using var dlg = new OpenFileDialog { Multiselect = true };
            if (dlg.ShowDialog() == DialogResult.OK)
                await RunHashAsync(dlg.FileNames);
        };
        addFolderBtn.Click += async (_, _) =>
        {
            using var dlg = new FolderBrowserDialog();
            if (dlg.ShowDialog() == DialogResult.OK)
                await RunHashAsync([dlg.SelectedPath]);
        };
        copySha256Btn.Click += (_, _) =>
        {
            if (_hashGrid.SelectedRows.Count > 0)
            {
                var sha = _hashGrid.SelectedRows[0].Cells[4].Value?.ToString();
                if (!string.IsNullOrEmpty(sha))
                {
                    Clipboard.SetText(sha);
                    _statusLabel.Text = "Đã copy SHA256 vào Clipboard.";
                }
            }
        };
        clearBtn.Click += (_, _) =>
        {
            _hashGrid.Rows.Clear();
            _hashCompareResult.Text = "";
        };

        _hashRunBtn.Click += async (_, _) =>
        {
            var existing = _hashGrid.Rows.Cast<DataGridViewRow>()
                .Select(r => r.Tag as string)
                .Where(p => !string.IsNullOrEmpty(p))
                .Cast<string>()
                .ToArray();
            if (existing.Length > 0)
                await RunHashAsync(existing);
        };

        toolRow.Controls.AddRange([addFilesBtn, addFolderBtn, _hashRunBtn, copySha256Btn, clearBtn]);

        var compareCard = MakeCardPanel(74);
        var cmpLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = BgCard
        };
        cmpLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        cmpLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cmpLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        cmpLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        cmpLayout.Controls.Add(MakeFieldLabel("Đối chiếu mã Hash:"), 0, 0);
        _hashCompareBox.Dock = DockStyle.Fill;
        _hashCompareBox.Margin = new Padding(0, 3, 0, 3);
        _hashCompareBox.TextChanged += (_, _) => VerifyHashMatch();
        cmpLayout.Controls.Add(_hashCompareBox, 1, 0);
        cmpLayout.Controls.Add(_hashCompareResult, 1, 1);

        compareCard.Controls.Add(cmpLayout);

        page.Controls.Add(WrapGrid(_hashGrid));
        page.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 10 });
        page.Controls.Add(compareCard);
        page.Controls.Add(toolRow);
    }

    private void BuildLogPage(Panel page)
    {
        var toolRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 42,
            BackColor = BgDark,
            Padding = new Padding(0, 0, 0, 8)
        };
        var clearBtn = MakeButton("Xóa Log", BtnNeutral, 95, 30);
        clearBtn.Click += (_, _) => _logBox.Clear();
        _benchBtn.Click += async (_, _) => await RunBenchmarkAsync();
        toolRow.Controls.AddRange([_benchBtn, clearBtn]);

        var logWrap = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BorderSubtle,
            Padding = new Padding(1)
        };
        logWrap.Controls.Add(_logBox);

        page.Controls.Add(logWrap);
        page.Controls.Add(toolRow);
    }

    private async Task HandleDroppedFilesAsync(string[] files)
    {
        if (files.Length == 1 && File.Exists(files[0]) && ArchiveExtensions.Contains(Path.GetExtension(files[0])))
        {
            SelectTab(1);
            await OpenArchiveAsync(files[0]);
            return;
        }

        if (_activeTab == 2)
        {
            await RunHashAsync(files);
        }
        else
        {
            SelectTab(0);
            AddCompressItems(files);
        }
    }

    private void AddCompressItems(IEnumerable<string> paths)
    {
        var existing = new HashSet<string>(
            _compressGrid.Rows.Cast<DataGridViewRow>().Select(r => r.Tag as string ?? ""),
            StringComparer.OrdinalIgnoreCase);

        foreach (var p in paths)
        {
            if (existing.Contains(p)) continue;
            if (File.Exists(p))
            {
                var fi = new FileInfo(p);
                int idx = _compressGrid.Rows.Add(fi.Name, "File", FormatSize(fi.Length), fi.FullName);
                _compressGrid.Rows[idx].Tag = fi.FullName;
            }
            else if (Directory.Exists(p))
            {
                var di = new DirectoryInfo(p);
                int idx = _compressGrid.Rows.Add(di.Name, "Folder", "--", di.FullName);
                _compressGrid.Rows[idx].Tag = di.FullName;
            }
        }

        if (string.IsNullOrWhiteSpace(_compOutputBox.Text) && _compressGrid.Rows.Count > 0)
        {
            var first = (string)_compressGrid.Rows[0].Tag!;
            var parent = Path.GetDirectoryName(first) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var baseName = Path.GetFileNameWithoutExtension(first);
            if (string.IsNullOrEmpty(baseName)) baseName = "Archive";
            var ext = FormatToExt(_compFormatBox.SelectedItem?.ToString() ?? "7z");
            _compOutputBox.Text = Path.Combine(parent, $"{baseName}.{ext}");
        }
    }

    private void UpdateOutputExtension()
    {
        if (string.IsNullOrWhiteSpace(_compOutputBox.Text)) return;
        var ext = FormatToExt(_compFormatBox.SelectedItem?.ToString() ?? "7z");
        _compOutputBox.Text = Path.ChangeExtension(_compOutputBox.Text, ext);
    }

    private static string FormatToExt(string fmt) => fmt switch
    {
        "gzip" => "gz",
        "bzip2" => "bz2",
        _ => fmt
    };

    private async Task RunCompressAsync()
    {
        if (_isBusy || _compressGrid.Rows.Count == 0) return;
        var outPath = _compOutputBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(outPath))
        {
            MessageBox.Show("Vui lòng chọn đường dẫn tệp nén đầu ra.", "7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var fmt = _compFormatBox.SelectedItem?.ToString() ?? "7z";
        var levelStr = _compLevelBox.SelectedItem?.ToString() ?? "5 - Normal";
        var level = levelStr[0];
        var method = _compMethodBox.SelectedItem?.ToString() ?? "Auto";
        var split = _compSplitBox.Text.Trim();
        var pass = _compPassBox.Text;

        var args = new List<string>
        {
            "a", $"-t{fmt}", $"-mx={level}", "-mmt=on", "-bsp1", "-bb1", "-sccUTF-8", "-y"
        };

        if (method != "Auto") args.Add($"-m0={method}");
        if (fmt == "7z") args.Add(_compSolidChk.Checked ? "-ms=on" : "-ms=off");
        if (!string.IsNullOrWhiteSpace(split) && split != "Không chia") args.Add($"-v{split}");
        if (!string.IsNullOrEmpty(pass))
        {
            args.Add($"-p{pass}");
            if (fmt == "7z" && _compEncHeadersChk.Checked) args.Add("-mhe=on");
        }
        if (_compDeleteSrcChk.Checked) args.Add("-sdel");

        args.Add(outPath);
        foreach (DataGridViewRow row in _compressGrid.Rows)
            args.Add((string)row.Tag!);

        var res = await ExecuteEngineTaskAsync("Đang nén dữ liệu...", args);
        if (res is null) return;

        if (res.Success)
        {
            _statusLabel.Text = $"Nén thành công: {Path.GetFileName(outPath)}";
            if (MessageBox.Show($"Nén hoàn tất!\n{outPath}\n\nMở Archive vừa tạo để kiểm tra?", "7-Zip",
                MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                SelectTab(1);
                if (File.Exists(outPath)) await OpenArchiveAsync(outPath);
                else if (File.Exists(outPath + ".001")) await OpenArchiveAsync(outPath + ".001");
            }
        }
        else
        {
            MessageBox.Show($"Nén thất bại (ExitCode {res.ExitCode}). Xem Console & Benchmark để biết chi tiết.",
                "7-Zip Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task OpenArchiveAsync(string archivePath)
    {
        if (_isBusy || !File.Exists(archivePath)) return;
        _archPathBox.Text = archivePath;
        if (string.IsNullOrWhiteSpace(_extOutputBox.Text))
        {
            var dir = Path.GetDirectoryName(archivePath) ?? "";
            var name = Path.GetFileNameWithoutExtension(archivePath);
            _extOutputBox.Text = Path.Combine(dir, name);
        }

        SetBusy(true, "Đang đọc cấu trúc Archive...");
        try
        {
            _cts = new CancellationTokenSource();
            var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
            var info = await SevenZipEngine.ListArchiveAsync(archivePath, pass, _cts.Token);

            _archGrid.Rows.Clear();
            long totalUnpacked = 0;
            foreach (var e in info.Entries)
            {
                totalUnpacked += e.Size;
                int idx = _archGrid.Rows.Add(
                    e.Path,
                    e.IsFolder ? "<DIR>" : FormatSize(e.Size),
                    e.IsFolder ? "" : FormatSize(e.PackedSize),
                    e.Modified,
                    e.Crc,
                    e.Method,
                    e.Encrypted ? "Yes" : "No");
                _archGrid.Rows[idx].Tag = e;
            }

            var ratio = totalUnpacked > 0 ? (info.PhysicalSize * 100.0 / totalUnpacked) : 0;
            _archInfoLabel.Text =
                $"Định dạng: {info.Type}  •  Mục: {info.Entries.Count}  •  Gốc: {FormatSize(totalUnpacked)}  •  Nén: {FormatSize(info.PhysicalSize)} ({ratio:F1}%)  •  Solid: {(info.Solid ? "Yes" : "No")}";
            _statusLabel.Text = $"Đã mở {Path.GetFileName(archivePath)} ({info.Entries.Count} mục).";
        }
        catch (Exception ex)
        {
            AppendLog("[ERR] " + ex.Message);
            _archInfoLabel.Text = "Không thể đọc Archive (kiểm tra lại mật khẩu hoặc định dạng tệp).";
            _statusLabel.Text = "Lỗi đọc Archive.";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task RunExtractAsync(bool selectedOnly)
    {
        if (_isBusy) return;
        var archive = _archPathBox.Text.Trim();
        var dest = _extOutputBox.Text.Trim();
        if (!File.Exists(archive) || string.IsNullOrWhiteSpace(dest))
        {
            MessageBox.Show("Vui lòng chọn tệp Archive và thư mục giải nén.", "7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (selectedOnly && _archGrid.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn ít nhất một mục trong danh sách.", "7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Directory.CreateDirectory(dest);
        var cmd = _extKeepPathsChk.Checked ? "x" : "e";
        var ovr = _extOverwriteBox.SelectedIndex switch { 1 => "-aos", 2 => "-aou", 3 => "-aot", _ => "-aoa" };

        var args = new List<string> { cmd, ovr, "-bsp1", "-bb1", "-sccUTF-8", "-y", $"-o{dest}" };
        if (!string.IsNullOrEmpty(_extPassBox.Text)) args.Add($"-p{_extPassBox.Text}");
        args.Add(archive);

        if (selectedOnly)
        {
            foreach (DataGridViewRow row in _archGrid.SelectedRows)
                if (row.Tag is ArchiveEntry entry) args.Add(entry.Path);
        }

        var res = await ExecuteEngineTaskAsync("Đang giải nén...", args);
        if (res is null) return;

        if (res.Success)
        {
            _statusLabel.Text = $"Giải nén hoàn tất tới: {dest}";
            MessageBox.Show($"Giải nén thành công!\n{dest}", "7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else
        {
            MessageBox.Show($"Giải nén có lỗi (ExitCode {res.ExitCode}). Kiểm tra mật khẩu hoặc xem Console.",
                "7-Zip Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task RunTestArchiveAsync()
    {
        if (_isBusy) return;
        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive))
        {
            MessageBox.Show("Vui lòng chọn tệp Archive để kiểm tra.", "7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var args = new List<string> { "t", "-bsp1", "-bb1", "-sccUTF-8", "-y" };
        if (!string.IsNullOrEmpty(_extPassBox.Text)) args.Add($"-p{_extPassBox.Text}");
        args.Add(archive);

        var res = await ExecuteEngineTaskAsync("Đang kiểm tra toàn vẹn Archive (Test)...", args);
        if (res is null) return;

        if (res.Success)
        {
            _statusLabel.Text = "Test Archive: Everything is Ok (Không có lỗi).";
            MessageBox.Show("Kiểm tra hoàn tất: Everything is Ok!\nTệp nén toàn vẹn, không phát hiện lỗi CRC/Header.",
                "7-Zip Test", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else
        {
            _statusLabel.Text = $"Test Archive thất bại (ExitCode {res.ExitCode}).";
            MessageBox.Show($"Phát hiện lỗi trong Archive (ExitCode {res.ExitCode})!\nXem Console để biết chi tiết.",
                "7-Zip Test Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task RunDeleteEntriesAsync()
    {
        if (_isBusy) return;
        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive) || _archGrid.SelectedRows.Count == 0) return;

        if (MessageBox.Show($"Xóa {_archGrid.SelectedRows.Count} mục đã chọn khỏi Archive?", "7-Zip",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        var args = new List<string> { "d", "-bsp1", "-sccUTF-8", "-y" };
        if (!string.IsNullOrEmpty(_extPassBox.Text)) args.Add($"-p{_extPassBox.Text}");
        args.Add(archive);
        foreach (DataGridViewRow row in _archGrid.SelectedRows)
            if (row.Tag is ArchiveEntry entry) args.Add(entry.Path);

        var res = await ExecuteEngineTaskAsync("Đang xóa mục khỏi Archive...", args);
        if (res is not null && res.Success)
            await OpenArchiveAsync(archive);
    }

    private async Task RunHashAsync(string[] paths)
    {
        if (_isBusy || paths.Length == 0) return;
        SetBusy(true, "Đang tính mã Hash bằng 7-Zip...");
        try
        {
            _cts = new CancellationTokenSource();
            var results = await SevenZipEngine.ComputeHashesAsync(
                paths,
                (pct, msg) => BeginInvoke(() => SetProgress(pct, msg)),
                line => BeginInvoke(() => AppendLog(line)),
                _cts.Token);

            _hashGrid.Rows.Clear();
            foreach (var r in results)
            {
                int idx = _hashGrid.Rows.Add(r.FileName, FormatSize(r.Size), r.Crc32, r.Sha1, r.Sha256, r.Blake2sp);
                _hashGrid.Rows[idx].Tag = Path.Combine(Path.GetDirectoryName(paths[0]) ?? "", r.FileName);
            }

            VerifyHashMatch();
            _statusLabel.Text = $"Đã tính Hash cho {results.Count} tệp.";
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = "Đã hủy tính Hash.";
        }
        catch (Exception ex)
        {
            AppendLog("[ERR] " + ex.Message);
            _statusLabel.Text = "Lỗi khi tính Hash.";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void VerifyHashMatch()
    {
        var target = _hashCompareBox.Text.Trim();
        if (string.IsNullOrEmpty(target))
        {
            _hashCompareResult.Text = "";
            return;
        }

        foreach (DataGridViewRow row in _hashGrid.Rows)
        {
            for (int col = 2; col < row.Cells.Count; col++)
            {
                var val = row.Cells[col].Value?.ToString()?.Trim();
                if (string.Equals(val, target, StringComparison.OrdinalIgnoreCase))
                {
                    _hashCompareResult.ForeColor = Green;
                    _hashCompareResult.Text = $"✓ KHỚP với tệp '{row.Cells[0].Value}' ({_hashGrid.Columns[col].HeaderText})";
                    return;
                }
            }
        }

        _hashCompareResult.ForeColor = Red;
        _hashCompareResult.Text = "✗ Không khớp với bất kỳ tệp nào trong bảng.";
    }

    private async Task CheckForUpdatesAsync(bool silent)
    {
        try
        {
            if (!silent) _statusLabel.Text = "Đang kiểm tra bản cập nhật mới từ GitHub...";
            var update = await AutoUpdater.CheckForUpdateAsync();
            if (update is null)
            {
                if (!silent)
                {
                    _statusLabel.Text = $"Bạn đang dùng phiên bản mới nhất (v{AutoUpdater.CurrentVersion.ToString(3)}).";
                    MessageBox.Show($"Bạn đang sử dụng phiên bản mới nhất (v{AutoUpdater.CurrentVersion.ToString(3)}).",
                        "Cập nhật WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            if (MessageBox.Show(
                $"Đã có phiên bản mới: {update.TagName} (hiện tại: v{AutoUpdater.CurrentVersion.ToString(3)}).\n\nTải về và tự động cập nhật ngay bây giờ?",
                "Cập nhật WinClean 7-Zip",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information) == DialogResult.Yes)
            {
                SetBusy(true, $"Đang tải bản cập nhật {update.TagName}...");
                _cts = new CancellationTokenSource();
                await AutoUpdater.DownloadAndApplyUpdateAsync(
                    update,
                    (pct, msg) => BeginInvoke(() => SetProgress(pct, msg)),
                    _cts.Token);
            }
        }
        catch (Exception ex)
        {
            if (!silent)
            {
                _statusLabel.Text = "Không thể kiểm tra cập nhật.";
                MessageBox.Show("Lỗi kiểm tra cập nhật:\n" + ex.Message, "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally
        {
            if (_isBusy) SetBusy(false);
        }
    }

    private async Task RunBenchmarkAsync()
    {
        if (_isBusy) return;
        SelectTab(3);
        AppendLog("=== Bắt đầu 7-Zip CPU Benchmark ===");
        var res = await ExecuteEngineTaskAsync("Đang chạy 7-Zip Benchmark...", ["b", "-mmt=on"]);
        if (res is not null && res.Success)
            _statusLabel.Text = "Benchmark hoàn tất.";
    }

    private async Task<CommandResult?> ExecuteEngineTaskAsync(string statusText, List<string> args)
    {
        SetBusy(true, statusText);
        AppendLog($"> 7z {string.Join(" ", args.Select(a => a.StartsWith("-p") ? "-p***" : a))}");
        try
        {
            _cts = new CancellationTokenSource();
            var res = await SevenZipEngine.RunAsync(
                args,
                (pct, msg) => BeginInvoke(() => SetProgress(pct, msg)),
                line => BeginInvoke(() => AppendLog(line)),
                _cts.Token);
            return res;
        }
        catch (OperationCanceledException)
        {
            AppendLog("[CANCELLED] Thao tác đã bị hủy bởi người dùng.");
            _statusLabel.Text = "Đã hủy.";
            return null;
        }
        catch (Exception ex)
        {
            AppendLog("[ERR] " + ex.Message);
            _statusLabel.Text = "Lỗi thực thi 7-Zip.";
            return null;
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetProgress(int pct, string msg)
    {
        _progressValue = Math.Clamp(pct, 0, 100);
        UpdateProgressBarVisual();
        _statusLabel.Text = msg;
    }

    private void UpdateProgressBarVisual()
    {
        _progressFill.Width = (int)(_progressTrack.ClientSize.Width * (_progressValue / 100.0));
        _progressPctLabel.Text = $"{_progressValue}%";
        _progressPctLabel.ForeColor = _progressValue > 0 ? TextPrimary : TextSecondary;
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _isBusy = busy;
        _cancelBtn.Enabled = busy;
        _cancelBtn.BackColor = busy ? Red : BtnNeutral;
        _cancelBtn.ForeColor = busy ? Color.White : TextSecondary;
        _compRunBtn.Enabled = !busy;
        _extAllBtn.Enabled = !busy;
        _extSelBtn.Enabled = !busy;
        _testArchBtn.Enabled = !busy;
        _delEntryBtn.Enabled = !busy;
        _hashRunBtn.Enabled = !busy;
        _benchBtn.Enabled = !busy;
        if (!busy)
        {
            _progressValue = 0;
            UpdateProgressBarVisual();
            _cts?.Dispose();
            _cts = null;
        }
        if (status is not null)
            _statusLabel.Text = status;
    }

    private void AppendLog(string line)
    {
        if (_logBox.TextLength > 200_000) _logBox.Clear();
        _logBox.AppendText(line + Environment.NewLine);
        _logBox.ScrollToCaret();
    }

    private static Panel MakeCardPanel(int height) => new()
    {
        Dock = DockStyle.Bottom,
        Height = height,
        BackColor = BgCard,
        Padding = new Padding(12, 8, 12, 8)
    };

    private static Panel WrapGrid(DataGridView grid)
    {
        var wrap = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BorderSubtle,
            Padding = new Padding(1)
        };
        wrap.Controls.Add(grid);
        return wrap;
    }

    private static DataGridView MakeGrid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = BgDark,
            GridColor = BorderSubtle,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
            EnableHeadersVisualStyles = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeight = 32,
            RowTemplate = { Height = 28 }
        };

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgCardAlt,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            SelectionBackColor = BgCardAlt,
            SelectionForeColor = TextPrimary,
            Padding = new Padding(6, 0, 6, 0)
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgDark,
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(40, 59, 130, 246),
            SelectionForeColor = Color.White,
            Padding = new Padding(6, 0, 6, 0)
        };
        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(20, 23, 30),
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(40, 59, 130, 246),
            SelectionForeColor = Color.White,
            Padding = new Padding(6, 0, 6, 0)
        };
        return grid;
    }

    private static TextBox MakeTextBox() => new()
    {
        BackColor = BgInput,
        ForeColor = TextPrimary,
        BorderStyle = BorderStyle.FixedSingle
    };

    private static ComboBox MakeCombo(string[] items, int selectedIndex)
    {
        var cb = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = BgInput,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat
        };
        cb.Items.AddRange(items);
        if (selectedIndex >= 0 && selectedIndex < items.Length)
            cb.SelectedIndex = selectedIndex;
        return cb;
    }

    private static Control DockCombo(ComboBox cb)
    {
        cb.Dock = DockStyle.Fill;
        cb.Margin = new Padding(0, 4, 10, 4);
        return cb;
    }

    private static CheckBox MakeCheck(string text, bool isChecked) => new()
    {
        Text = text,
        Checked = isChecked,
        AutoSize = true,
        ForeColor = TextPrimary,
        Margin = new Padding(0, 0, 14, 0)
    };

    private static Label MakeFieldLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        ForeColor = TextSecondary,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private static Button MakeButton(string text, Color back, int w, int h)
    {
        var btn = new Button
        {
            Text = text,
            Size = new Size(w, h),
            FlatStyle = FlatStyle.Flat,
            BackColor = back,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 0)
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double val = bytes;
        int idx = 0;
        while (val >= 1024 && idx < units.Length - 1)
        {
            val /= 1024;
            idx++;
        }
        return $"{val:F2} {units[idx]}";
    }
}
