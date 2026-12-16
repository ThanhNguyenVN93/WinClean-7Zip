using System.Diagnostics;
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
    private readonly CheckBox _lowPriorityChk;
    private readonly CheckBox _shutdownAfterChk;

    // Tab 1: Compress
    private readonly DataGridView _compressGrid;
    private readonly TextBox _compOutputBox;
    private readonly ComboBox _compFormatBox;
    private readonly ComboBox _compLevelBox;
    private readonly ComboBox _compMethodBox;
    private readonly ComboBox _compSplitBox;
    private readonly ComboBox _compPresetBox;
    private readonly CheckBox _compSolidChk;
    private readonly CheckBox _compEncHeadersChk;
    private readonly CheckBox _compDeleteSrcChk;
    private readonly CheckBox _compSfxChk;
    private readonly CheckBox _compExcludeDevChk;
    private readonly TextBox _compExcludeBox;
    private readonly TextBox _compPassBox;
    private readonly Button _compRunBtn;

    // Tab 2: Extract / Browse / Test
    private readonly TextBox _archPathBox;
    private readonly TextBox _extOutputBox;
    private readonly TextBox _extPassBox;
    private readonly ComboBox _extOverwriteBox;
    private readonly CheckBox _extKeepPathsChk;
    private readonly Label _archInfoLabel;
    private readonly FlowLayoutPanel _breadcrumbPanel;
    private readonly TextBox _archFilterBox;
    private readonly DataGridView _archGrid;
    private readonly Button _openEntryBtn;
    private readonly Button _viewEntryBtn;
    private readonly Button _editEntryBtn;
    private readonly Button _newFolderBtn;
    private readonly Button _statsBtn;
    private readonly Button _backArchBtn;
    private readonly Button _extAllBtn;
    private readonly Button _extSmartBtn;
    private readonly Button _extSelBtn;
    private readonly Button _rescueBtn;
    private readonly Button _testArchBtn;
    private readonly Button _convert7zBtn;
    private readonly Button _delEntryBtn;
    private readonly CheckBox _extOpenDestChk;
    private readonly CheckBox _extDeleteArchChk;
    private readonly List<ArchiveEntry> _currentEntries = new();
    private readonly Stack<string> _archiveHistory = new();
    private ArchiveInfo? _currentArchiveInfo;
    private string _currentFolder = "";
    private int _sortColumn = 1;
    private bool _sortAscending = true;
    private Point? _dragStartPoint;
    private static readonly object ParentFolderTag = new();
    private static readonly HashSet<string> DangerousExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".msi", ".msp", ".scr", ".pif", ".com", ".hta", ".reg"
    };
    private readonly string _previewTempRoot = Path.Combine(
        Path.GetTempPath(),
        "WinClean7zPreview",
        Guid.NewGuid().ToString("N")[..8]);

    // Tab 3: Hash Check
    private readonly DataGridView _hashGrid;
    private readonly TextBox _hashCompareBox;
    private readonly Label _hashCompareResult;
    private readonly Button _hashRunBtn;

    // Tab 4: Log & Benchmark
    private readonly RichTextBox _logBox;
    private readonly Button _benchBtn;

    // Tab 5: Compare & Split/Combine
    private readonly TextBox _splitFileBox;
    private readonly ComboBox _splitSizeBox;
    private readonly Button _splitRunBtn;
    private readonly Button _combineRunBtn;
    private readonly TextBox _diffPathABox;
    private readonly TextBox _diffPathBBox;
    private readonly CheckBox _diffShowSameChk;
    private readonly Button _diffRunBtn;
    private readonly Button _batchExtBtn;
    private readonly Button _batchConvBtn;
    private readonly DataGridView _diffGrid;

    private int _activeTab;
    private int _progressValue;
    private CancellationTokenSource? _cts;
    private bool _isBusy;
    private bool _loadingPrefs;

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

        _lowPriorityChk = MakeCheck("Chạy nền (CPU thấp)", false);
        _lowPriorityChk.Dock = DockStyle.Right;
        _lowPriorityChk.Margin = new Padding(0, 5, 10, 0);

        _shutdownAfterChk = MakeCheck("Tắt máy khi xong", false);
        _shutdownAfterChk.Dock = DockStyle.Right;
        _shutdownAfterChk.Margin = new Padding(0, 5, 10, 0);

        bottomInner.Controls.Add(_statusLabel);
        bottomInner.Controls.Add(_lowPriorityChk);
        bottomInner.Controls.Add(_shutdownAfterChk);
        bottomInner.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 8 });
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
        _compPresetBox = MakeCombo([
            "Hồ sơ: Tùy chỉnh",
            "Siêu nén (7z Ultra + Solid)",
            "Tương thích tối đa (ZIP)",
            "Chia 25MB gửi Mail/Zalo",
            "Backup nhanh (Fastest)"
        ], 0);
        _compPresetBox.Width = 205;
        _compPresetBox.SelectedIndexChanged += (_, _) => ApplyCompressionPreset(_compPresetBox.SelectedIndex);
        _compSolidChk = MakeCheck("Solid (-ms)", true);
        _compEncHeadersChk = MakeCheck("Mã hóa tên tệp (-mhe)", true);
        _compDeleteSrcChk = MakeCheck("Xóa nguồn sau khi nén", false);
        _compSfxChk = MakeCheck("Tự giải nén (.exe SFX)", false);
        _compExcludeDevChk = MakeCheck("Loại trừ Dev (node_modules, .git, bin, obj)", false);
        _compExcludeBox = MakeTextBox();
        _compExcludeBox.PlaceholderText = "Loại trừ thêm (vd: *.log;*.tmp)...";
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
        _archFilterBox = MakeTextBox();
        _archFilterBox.PlaceholderText = "🔍 Lọc tệp/thư mục trong Archive...";
        _archFilterBox.TextChanged += (_, _) => PopulateArchiveGrid(_archFilterBox.Text);

        _breadcrumbPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 28,
            BackColor = BgCardAlt,
            Padding = new Padding(6, 2, 6, 2),
            WrapContents = false,
            AutoScroll = false
        };

        _archGrid = MakeGrid();
        var iconCol = new DataGridViewImageColumn
        {
            Name = "colIcon",
            HeaderText = "",
            Width = 26,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Resizable = DataGridViewTriState.False,
            ImageLayout = DataGridViewImageCellLayout.Normal
        };
        _archGrid.Columns.Add(iconCol);
        _archGrid.Columns.Add("colPath", "Tên / Đường dẫn");
        _archGrid.Columns.Add("colSize", "Kích thước");
        _archGrid.Columns.Add("colPacked", "Đã nén");
        _archGrid.Columns.Add("colMod", "Ngày sửa");
        _archGrid.Columns.Add("colCrc", "CRC");
        _archGrid.Columns.Add("colMethod", "Method");
        _archGrid.Columns.Add("colEnc", "Mã hóa");
        _archGrid.Columns[1].FillWeight = 36;
        _archGrid.Columns[2].FillWeight = 11;
        _archGrid.Columns[3].FillWeight = 11;
        _archGrid.Columns[4].FillWeight = 16;
        _archGrid.Columns[5].FillWeight = 10;
        _archGrid.Columns[6].FillWeight = 10;
        _archGrid.Columns[7].FillWeight = 8;
        _archGrid.Columns[7].MinimumWidth = 64;
        for (int c = 1; c < _archGrid.Columns.Count; c++)
            _archGrid.Columns[c].SortMode = DataGridViewColumnSortMode.Programmatic;

        _openEntryBtn = MakeButton("Mở tệp (Enter)", Accent, 118, 32);
        _viewEntryBtn = MakeButton("👁 Xem nhanh (F3)", BtnNeutral, 130, 32);
        _editEntryBtn = MakeButton("✎ Sửa (F4)", BtnNeutral, 96, 32);
        _newFolderBtn = MakeButton("📁+ Thư mục (F7)", BtnNeutral, 124, 32);
        _statsBtn = MakeButton("📊 Thống kê", BtnNeutral, 104, 32);
        _backArchBtn = MakeButton("⬅ Archive trước", BtnNeutral, 122, 32);
        _backArchBtn.Enabled = false;
        _extAllBtn = MakeButton("Giải nén Tất cả", Green, 118, 32);
        _extSmartBtn = MakeButton("⚡ Thông minh", Green, 112, 32);
        _extSelBtn = MakeButton("Giải nén Chọn", Accent, 116, 32);
        _rescueBtn = MakeButton("🚑 Cứu dữ liệu", Amber, 116, 32);
        _testArchBtn = MakeButton("✓ Test Lỗi", Amber, 96, 32);
        _convert7zBtn = MakeButton("🔄 Đổi .7z", BtnNeutral, 92, 32);
        _delEntryBtn = MakeButton("Xóa chọn", Red, 88, 32);
        _extOpenDestChk = MakeCheck("Mở thư mục sau giải nén", false);
        _extDeleteArchChk = MakeCheck("Xóa Archive sau giải nén", false);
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

        // --- TAB 5: COMPARE & SPLIT/COMBINE ---
        var pageTools = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
        _splitFileBox = MakeTextBox();
        _splitFileBox.PlaceholderText = "Chọn tệp lớn cần tách hoặc tệp .001 cần ghép...";
        _splitSizeBox = MakeCombo(["10 MB", "25 MB", "50 MB", "100 MB", "700 MB", "4096 MB"], 2);
        _splitSizeBox.DropDownStyle = ComboBoxStyle.DropDown;
        _splitRunBtn = MakeButton("✂ Tách tệp", Accent, 108, 28);
        _combineRunBtn = MakeButton("🔗 Ghép (.001)", Green, 122, 28);
        _diffPathABox = MakeTextBox();
        _diffPathABox.PlaceholderText = "Chọn Archive A (bản cũ)...";
        _diffPathBBox = MakeTextBox();
        _diffPathBBox.PlaceholderText = "Chọn Archive B (bản mới)...";
        _diffShowSameChk = MakeCheck("Hiện tệp giống nhau", false);
        _diffRunBtn = MakeButton("🔍 So sánh", Accent, 114, 28);
        _batchExtBtn = MakeButton("📦 Giải nén hàng loạt...", Green, 174, 28);
        _batchConvBtn = MakeButton("🔄 Đổi hàng loạt sang .7z...", Accent, 196, 28);
        _diffGrid = MakeGrid();
        _diffGrid.Columns.Add("colDiffState", "Trạng thái");
        _diffGrid.Columns.Add("colDiffPath", "Đường dẫn tệp");
        _diffGrid.Columns.Add("colSizeA", "Size A");
        _diffGrid.Columns.Add("colSizeB", "Size B");
        _diffGrid.Columns.Add("colCrcA", "CRC A");
        _diffGrid.Columns.Add("colCrcB", "CRC B");
        _diffGrid.Columns[0].FillWeight = 16;
        _diffGrid.Columns[1].FillWeight = 40;
        _diffGrid.Columns[2].FillWeight = 11;
        _diffGrid.Columns[3].FillWeight = 11;
        _diffGrid.Columns[4].FillWeight = 11;
        _diffGrid.Columns[5].FillWeight = 11;
        BuildToolsPage(pageTools);

        AddTab(tabBar, "Nén (Compress)", pageCompress, 0);
        AddTab(tabBar, "Giải nén & Test", pageExtract, 1);
        AddTab(tabBar, "Kiểm tra Hash", pageHash, 2);
        AddTab(tabBar, "Console & Benchmark", pageLog, 3);
        AddTab(tabBar, "So sánh & Tách/Ghép", pageTools, 4);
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

        LoadPrefs();
        WirePrefsAutoSave();
    }

    private void LoadPrefs()
    {
        _loadingPrefs = true;
        try
        {
            var p = ArchivePrefs.Load();
            _lowPriorityChk.Checked = p.LowPriority;
            _extOpenDestChk.Checked = p.OpenDestAfterExtract;
            _extKeepPathsChk.Checked = p.KeepPaths;
            if (p.OverwriteIndex >= 0 && p.OverwriteIndex < _extOverwriteBox.Items.Count)
                _extOverwriteBox.SelectedIndex = p.OverwriteIndex;
            if (p.CompFormatIndex >= 0 && p.CompFormatIndex < _compFormatBox.Items.Count)
                _compFormatBox.SelectedIndex = p.CompFormatIndex;
            if (p.CompLevelIndex >= 0 && p.CompLevelIndex < _compLevelBox.Items.Count)
                _compLevelBox.SelectedIndex = p.CompLevelIndex;
            if (p.CompMethodIndex >= 0 && p.CompMethodIndex < _compMethodBox.Items.Count)
                _compMethodBox.SelectedIndex = p.CompMethodIndex;
            _compSolidChk.Checked = p.CompSolid;
            _compEncHeadersChk.Checked = p.CompEncHeaders;
            _compSfxChk.Checked = p.CompSfx;
            _compExcludeDevChk.Checked = p.CompExcludeDev;
            _compExcludeBox.Text = p.CompExcludeExtra ?? "";
        }
        finally
        {
            _loadingPrefs = false;
        }
    }

    private void WirePrefsAutoSave()
    {
        _lowPriorityChk.CheckedChanged += (_, _) => SavePrefs();
        _extOpenDestChk.CheckedChanged += (_, _) => SavePrefs();
        _extKeepPathsChk.CheckedChanged += (_, _) => SavePrefs();
        _extOverwriteBox.SelectedIndexChanged += (_, _) => SavePrefs();
        _compFormatBox.SelectedIndexChanged += (_, _) => SavePrefs();
        _compLevelBox.SelectedIndexChanged += (_, _) => SavePrefs();
        _compMethodBox.SelectedIndexChanged += (_, _) => SavePrefs();
        _compSolidChk.CheckedChanged += (_, _) => SavePrefs();
        _compEncHeadersChk.CheckedChanged += (_, _) => SavePrefs();
        _compSfxChk.CheckedChanged += (_, _) =>
        {
            if (_compSfxChk.Checked && _compFormatBox.SelectedIndex != 0)
                _compFormatBox.SelectedIndex = 0;
            UpdateOutputExtension();
            SavePrefs();
        };
        _compExcludeDevChk.CheckedChanged += (_, _) => SavePrefs();
        _compExcludeBox.TextChanged += (_, _) => SavePrefs();
    }

    private void SavePrefs()
    {
        if (_loadingPrefs) return;
        new ArchivePrefs
        {
            LowPriority = _lowPriorityChk.Checked,
            OpenDestAfterExtract = _extOpenDestChk.Checked,
            KeepPaths = _extKeepPathsChk.Checked,
            OverwriteIndex = _extOverwriteBox.SelectedIndex,
            CompFormatIndex = _compFormatBox.SelectedIndex,
            CompLevelIndex = _compLevelBox.SelectedIndex,
            CompMethodIndex = _compMethodBox.SelectedIndex,
            CompSolid = _compSolidChk.Checked,
            CompEncHeaders = _compEncHeadersChk.Checked,
            CompSfx = _compSfxChk.Checked,
            CompExcludeDev = _compExcludeDevChk.Checked,
            CompExcludeExtra = _compExcludeBox.Text
        }.Save();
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
            UseMnemonic = false,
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
        toolRow.Controls.AddRange([addFilesBtn, addFolderBtn, removeBtn, clearBtn, _compPresetBox]);
        _compPresetBox.Margin = new Padding(12, 2, 0, 0);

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
        chkFlow.Controls.AddRange([_compEncHeadersChk, _compSolidChk, _compSfxChk, _compDeleteSrcChk]);
        layout.Controls.Add(chkFlow, 3, 2);
        layout.SetColumnSpan(chkFlow, 5);

        // Row 3: Run button + Exclude filters
        _compRunBtn.Margin = new Padding(0, 4, 0, 0);
        layout.Controls.Add(_compRunBtn, 0, 3);
        layout.SetColumnSpan(_compRunBtn, 2);
        _compRunBtn.Click += async (_, _) => await RunCompressAsync();

        var exclFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = BgCard,
            Padding = new Padding(6, 5, 0, 0),
            WrapContents = false
        };
        _compExcludeDevChk.Margin = new Padding(0, 5, 10, 0);
        _compExcludeBox.Width = 230;
        _compExcludeBox.Margin = new Padding(0, 2, 0, 0);
        exclFlow.Controls.AddRange([_compExcludeDevChk, _compExcludeBox]);
        layout.Controls.Add(exclFlow, 2, 3);
        layout.SetColumnSpan(exclFlow, 6);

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

        var actionCard = MakeCardPanel(118);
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
        actLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));

        actLayout.Controls.Add(MakeFieldLabel("Mật khẩu:"), 0, 0);
        var passWrap = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 5, 12, 5), BackColor = BgCard };
        _extPassBox.Dock = DockStyle.Fill;
        var passMgrBtn = MakeButton("🔑", BtnNeutral, 32, 24);
        passMgrBtn.Dock = DockStyle.Right;
        passMgrBtn.Margin = new Padding(4, 0, 0, 0);
        passMgrBtn.Click += (_, _) => OpenPasswordManagerDialog();
        passWrap.Controls.Add(_extPassBox);
        passWrap.Controls.Add(passMgrBtn);
        actLayout.Controls.Add(passWrap, 1, 0);

        actLayout.Controls.Add(MakeFieldLabel("Trùng tệp:"), 2, 0);
        actLayout.Controls.Add(DockCombo(_extOverwriteBox), 3, 0);

        _extKeepPathsChk.Margin = new Padding(8, 7, 0, 0);
        actLayout.Controls.Add(_extKeepPathsChk, 4, 0);

        var btnFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = BgCard, Padding = new Padding(0, 2, 0, 0), WrapContents = true };
        btnFlow.Controls.AddRange([_extAllBtn, _extSmartBtn, _extSelBtn, _rescueBtn, _testArchBtn, _convert7zBtn, _delEntryBtn, _extOpenDestChk, _extDeleteArchChk]);
        foreach (Control c in btnFlow.Controls)
        {
            if (c is Button b) b.Margin = new Padding(0, 0, 8, 4);
        }
        _extOpenDestChk.Margin = new Padding(4, 6, 12, 4);
        _extDeleteArchChk.Margin = new Padding(0, 6, 0, 4);
        actLayout.Controls.Add(btnFlow, 0, 1);
        actLayout.SetColumnSpan(btnFlow, 5);

        _extAllBtn.Click += async (_, _) => await RunExtractAsync(selectedOnly: false, smartExtract: false);
        _extSmartBtn.Click += async (_, _) => await RunExtractAsync(selectedOnly: false, smartExtract: true);
        _extSelBtn.Click += async (_, _) => await RunExtractAsync(selectedOnly: true, smartExtract: false);
        _rescueBtn.Click += async (_, _) => await RunRescueExtractAsync();
        _testArchBtn.Click += async (_, _) => await RunTestArchiveAsync();
        _convert7zBtn.Click += async (_, _) => await RunConvertTo7zAsync();
        _delEntryBtn.Click += async (_, _) => await RunDeleteEntriesAsync();

        actionCard.Controls.Add(actLayout);

        var browseBar = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = BgDark, Padding = new Padding(0, 2, 0, 4) };
        var browseLeft = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 750, BackColor = BgDark, WrapContents = false };
        _openEntryBtn.Height = 28;
        _viewEntryBtn.Height = 28;
        _editEntryBtn.Height = 28;
        _newFolderBtn.Height = 28;
        _statsBtn.Height = 28;
        _backArchBtn.Height = 28;
        browseLeft.Controls.AddRange([_openEntryBtn, _viewEntryBtn, _editEntryBtn, _newFolderBtn, _statsBtn, _backArchBtn]);

        _archFilterBox.Dock = DockStyle.Fill;
        var filterWrap = new Panel { Dock = DockStyle.Fill, BackColor = BgDark, Padding = new Padding(8, 2, 0, 2) };
        filterWrap.Controls.Add(_archFilterBox);

        browseBar.Controls.Add(filterWrap);
        browseBar.Controls.Add(browseLeft);

        _openEntryBtn.Click += async (_, _) => await OpenSelectedEntryAsync(quickView: false);
        _viewEntryBtn.Click += async (_, _) => await OpenSelectedEntryAsync(quickView: true);
        _editEntryBtn.Click += async (_, _) => await EditAndWatchEntryAsync();
        _newFolderBtn.Click += async (_, _) => await RunCreateFolderAsync();
        _statsBtn.Click += (_, _) =>
        {
            if (_currentEntries.Count == 0) return;
            using var dlg = new ArchiveStatsForm(Path.GetFileName(_archPathBox.Text), _currentEntries);
            dlg.ShowDialog(this);
        };
        _backArchBtn.Click += async (_, _) => await NavigateBackArchiveAsync();

        SetupArchiveGridInteractions();

        var gridWrap = WrapGrid(_archGrid);
        page.Controls.Add(gridWrap);
        page.Controls.Add(_breadcrumbPanel);
        page.Controls.Add(browseBar);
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

    private void BuildToolsPage(Panel page)
    {
        var splitCard = MakeCardPanel(86);
        splitCard.Dock = DockStyle.Top;
        var splitLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 2,
            BackColor = BgCard
        };
        splitLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        splitLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        splitLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        splitLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        splitLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116));
        splitLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
        splitLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        splitLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

        var splitTitle = new Label
        {
            Text = "✂ Tách / Ghép tệp lớn (không nén, giữ nguyên dữ liệu nhị phân .001, .002...)",
            Dock = DockStyle.Fill,
            ForeColor = Accent,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        splitLayout.Controls.Add(splitTitle, 0, 0);
        splitLayout.SetColumnSpan(splitTitle, 6);

        splitLayout.Controls.Add(MakeFieldLabel("Tệp nguồn:"), 0, 1);
        _splitFileBox.Dock = DockStyle.Fill;
        _splitFileBox.Margin = new Padding(0, 4, 8, 4);
        splitLayout.Controls.Add(_splitFileBox, 1, 1);

        var browseSplitBtn = MakeButton("Chọn tệp", BtnNeutral, 88, 28);
        browseSplitBtn.Dock = DockStyle.Fill;
        browseSplitBtn.Margin = new Padding(0, 3, 6, 3);
        browseSplitBtn.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "All files (*.*)|*.*" };
            if (dlg.ShowDialog() == DialogResult.OK)
                _splitFileBox.Text = dlg.FileName;
        };
        splitLayout.Controls.Add(browseSplitBtn, 2, 1);

        splitLayout.Controls.Add(DockCombo(_splitSizeBox), 3, 1);
        _splitRunBtn.Dock = DockStyle.Fill;
        _splitRunBtn.Margin = new Padding(0, 3, 6, 3);
        splitLayout.Controls.Add(_splitRunBtn, 4, 1);

        _combineRunBtn.Dock = DockStyle.Fill;
        _combineRunBtn.Margin = new Padding(0, 3, 0, 3);
        splitLayout.Controls.Add(_combineRunBtn, 5, 1);

        _splitRunBtn.Click += async (_, _) => await RunSplitFileAsync();
        _combineRunBtn.Click += async (_, _) => await RunCombineFileAsync();
        splitCard.Controls.Add(splitLayout);

        var diffCard = MakeCardPanel(112);
        diffCard.Dock = DockStyle.Top;
        var diffLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 3,
            BackColor = BgCard
        };
        diffLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        diffLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        diffLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        diffLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        diffLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        diffLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        diffLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

        var diffTitle = new Label
        {
            Text = "🔍 So sánh 2 Archive (Diff — tìm tệp thêm mới, bị xóa hoặc thay đổi CRC)",
            Dock = DockStyle.Fill,
            ForeColor = Accent,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        diffLayout.Controls.Add(diffTitle, 0, 0);
        diffLayout.SetColumnSpan(diffTitle, 4);

        diffLayout.Controls.Add(MakeFieldLabel("Archive A (cũ):"), 0, 1);
        _diffPathABox.Dock = DockStyle.Fill;
        _diffPathABox.Margin = new Padding(0, 4, 8, 4);
        diffLayout.Controls.Add(_diffPathABox, 1, 1);

        var browseABtn = MakeButton("Chọn A...", BtnNeutral, 96, 26);
        browseABtn.Dock = DockStyle.Fill;
        browseABtn.Margin = new Padding(0, 3, 6, 3);
        browseABtn.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Archives|*.7z;*.zip;*.rar;*.tar;*.gz;*.xz;*.iso|All files (*.*)|*.*" };
            if (dlg.ShowDialog() == DialogResult.OK) _diffPathABox.Text = dlg.FileName;
        };
        diffLayout.Controls.Add(browseABtn, 2, 1);

        _diffShowSameChk.Margin = new Padding(6, 7, 0, 0);
        diffLayout.Controls.Add(_diffShowSameChk, 3, 1);

        diffLayout.Controls.Add(MakeFieldLabel("Archive B (mới):"), 0, 2);
        _diffPathBBox.Dock = DockStyle.Fill;
        _diffPathBBox.Margin = new Padding(0, 4, 8, 4);
        diffLayout.Controls.Add(_diffPathBBox, 1, 2);

        var browseBBtn = MakeButton("Chọn B...", BtnNeutral, 96, 26);
        browseBBtn.Dock = DockStyle.Fill;
        browseBBtn.Margin = new Padding(0, 3, 6, 3);
        browseBBtn.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog { Filter = "Archives|*.7z;*.zip;*.rar;*.tar;*.gz;*.xz;*.iso|All files (*.*)|*.*" };
            if (dlg.ShowDialog() == DialogResult.OK) _diffPathBBox.Text = dlg.FileName;
        };
        diffLayout.Controls.Add(browseBBtn, 2, 2);

        _diffRunBtn.Dock = DockStyle.Fill;
        _diffRunBtn.Margin = new Padding(6, 3, 0, 3);
        _diffRunBtn.Click += async (_, _) => await RunCompareArchivesAsync();
        diffLayout.Controls.Add(_diffRunBtn, 3, 2);
        diffCard.Controls.Add(diffLayout);

        var batchCard = MakeCardPanel(46);
        batchCard.Dock = DockStyle.Top;
        var batchFlow = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = BgCard, WrapContents = false };
        var batchLbl = new Label
        {
            Text = "Xử lý hàng loạt nhiều Archive:",
            AutoSize = true,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Margin = new Padding(0, 6, 12, 0)
        };
        _batchExtBtn.Margin = new Padding(0, 1, 8, 0);
        _batchConvBtn.Margin = new Padding(0, 1, 0, 0);
        _batchExtBtn.Click += async (_, _) => await RunBatchExtractAsync();
        _batchConvBtn.Click += async (_, _) => await RunBatchConvertTo7zAsync();
        batchFlow.Controls.AddRange([batchLbl, _batchExtBtn, _batchConvBtn]);
        batchCard.Controls.Add(batchFlow);

        page.Controls.Add(WrapGrid(_diffGrid));
        page.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        page.Controls.Add(diffCard);
        page.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        page.Controls.Add(splitCard);
        page.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        page.Controls.Add(batchCard);
    }

    private async Task HandleDroppedFilesAsync(string[] files)
    {
        if (files.Length == 1 && File.Exists(files[0]) && ArchiveExtensions.Contains(Path.GetExtension(files[0])))
        {
            SelectTab(1);
            await OpenArchiveAsync(files[0]);
            return;
        }

        if (_activeTab == 1 && File.Exists(_archPathBox.Text.Trim()))
        {
            await AddFilesToOpenArchiveAsync(files);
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
        var ext = _compSfxChk.Checked
            ? "exe"
            : FormatToExt(_compFormatBox.SelectedItem?.ToString() ?? "7z");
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
        if (fmt == "7z")
        {
            args.Add(_compSolidChk.Checked ? "-ms=on" : "-ms=off");
            if (_compSfxChk.Checked)
            {
                var sfxPath = Path.Combine(Path.GetDirectoryName(SevenZipEngine.EnsureEngineExtracted())!, "7z.sfx");
                args.Add($"-sfx{sfxPath}");
            }
        }
        if (!string.IsNullOrWhiteSpace(split) && split != "Không chia") args.Add($"-v{split}");
        if (!string.IsNullOrEmpty(pass))
        {
            args.Add($"-p{pass}");
            if (fmt == "7z" && _compEncHeadersChk.Checked) args.Add("-mhe=on");
        }
        if (_compDeleteSrcChk.Checked) args.Add("-sdel");
        if (_compExcludeDevChk.Checked)
        {
            foreach (var ex in new[] { "node_modules", ".git", "bin", "obj", ".vs", "__pycache__" })
                args.Add($"-xr!{ex}");
        }
        if (!string.IsNullOrWhiteSpace(_compExcludeBox.Text))
        {
            foreach (var rawPat in _compExcludeBox.Text.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                args.Add($"-xr!{rawPat}");
        }

        args.Add(outPath);
        foreach (DataGridViewRow row in _compressGrid.Rows)
            args.Add((string)row.Tag!);

        var res = await ExecuteEngineTaskAsync("Đang nén dữ liệu...", args);
        if (res is null) return;

        if (res.Success)
        {
            _statusLabel.Text = $"Nén thành công: {Path.GetFileName(outPath)}";
            if (_shutdownAfterChk.Checked)
            {
                TriggerShutdownIfChecked();
            }
            else if (MessageBox.Show($"Nén hoàn tất!\n{outPath}\n\nMở Archive vừa tạo để kiểm tra?", "7-Zip",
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

    private void SetupArchiveGridInteractions()
    {
        var ctxMenu = new ContextMenuStrip();
        var miOpen = new ToolStripMenuItem("Mở tệp (Enter)");
        var miView = new ToolStripMenuItem("👁 Xem nhanh nội dung (F3)");
        var miEdit = new ToolStripMenuItem("✎ Sửa & Cập nhật (F4)");
        var miExtractSel = new ToolStripMenuItem("Giải nén mục chọn...");
        var miRename = new ToolStripMenuItem("Đổi tên (F2)...");
        var miCopyPath = new ToolStripMenuItem("Sao chép đường dẫn trong Archive");
        var miScanVirus = new ToolStripMenuItem("🛡 Quét Virus (Windows Defender)");
        var miProps = new ToolStripMenuItem("Thuộc tính (Alt+Enter)");
        var miDelete = new ToolStripMenuItem("Xóa mục chọn (Del)");

        miOpen.Click += async (_, _) => await OpenSelectedEntryAsync(quickView: false);
        miView.Click += async (_, _) => await OpenSelectedEntryAsync(quickView: true);
        miEdit.Click += async (_, _) => await EditAndWatchEntryAsync();
        miExtractSel.Click += async (_, _) => await RunExtractAsync(selectedOnly: true, smartExtract: false);
        miRename.Click += async (_, _) => await RunRenameEntryAsync();
        miCopyPath.Click += (_, _) =>
        {
            if (_archGrid.SelectedRows.Count > 0 && _archGrid.SelectedRows[0].Tag is ArchiveEntry entry)
                Clipboard.SetText(entry.Path);
        };
        miScanVirus.Click += async (_, _) => await ScanSelectedEntryWithDefenderAsync();
        miProps.Click += (_, _) => ShowSelectedProperties();
        miDelete.Click += async (_, _) => await RunDeleteEntriesAsync();

        ctxMenu.Items.AddRange([
            miOpen, miView, miEdit,
            new ToolStripSeparator(),
            miExtractSel, miRename, miCopyPath, miScanVirus, miProps,
            new ToolStripSeparator(),
            miDelete
        ]);
        ctxMenu.Opening += (_, e) =>
        {
            if (_archGrid.SelectedRows.Count == 0 ||
                (_archGrid.SelectedRows.Count == 1 && ReferenceEquals(_archGrid.SelectedRows[0].Tag, ParentFolderTag)))
            {
                e.Cancel = true;
                return;
            }
            bool isSingleEntry = _archGrid.SelectedRows.Count == 1
                && _archGrid.SelectedRows[0].Tag is ArchiveEntry;
            bool isSingleFile = isSingleEntry
                && _archGrid.SelectedRows[0].Tag is ArchiveEntry entry
                && !entry.IsFolder;
            miOpen.Enabled = isSingleFile && !_isBusy;
            miView.Enabled = isSingleFile && !_isBusy;
            miEdit.Enabled = isSingleFile && !_isBusy;
            miScanVirus.Enabled = isSingleFile && !_isBusy;
            miRename.Enabled = isSingleEntry && !_isBusy;
            miProps.Enabled = isSingleEntry;
            miExtractSel.Enabled = !_isBusy;
            miDelete.Enabled = !_isBusy;
        };

        _archGrid.ContextMenuStrip = ctxMenu;
        _archGrid.ColumnHeaderMouseClick += (_, e) =>
        {
            if (e.ColumnIndex < 1) return;
            if (_sortColumn == e.ColumnIndex)
                _sortAscending = !_sortAscending;
            else
            {
                _sortColumn = e.ColumnIndex;
                _sortAscending = true;
            }
            PopulateArchiveGrid(_archFilterBox.Text);
        };
        _archGrid.MouseDown += (_, e) =>
        {
            _dragStartPoint = e.Button == MouseButtons.Left ? e.Location : null;
        };
        _archGrid.MouseUp += (_, _) => _dragStartPoint = null;
        _archGrid.MouseMove += async (_, e) =>
        {
            if (_dragStartPoint is null || e.Button != MouseButtons.Left || _isBusy) return;
            var dragSize = SystemInformation.DragSize;
            if (Math.Abs(e.X - _dragStartPoint.Value.X) < dragSize.Width &&
                Math.Abs(e.Y - _dragStartPoint.Value.Y) < dragSize.Height)
                return;

            _dragStartPoint = null;
            await StartDragOutToExplorerAsync();
        };
        _archGrid.CellMouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && !_archGrid.Rows[e.RowIndex].Selected)
            {
                _archGrid.ClearSelection();
                _archGrid.Rows[e.RowIndex].Selected = true;
            }
        };
        _archGrid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex < 0) return;
            var tag = _archGrid.Rows[e.RowIndex].Tag;
            if (ReferenceEquals(tag, ParentFolderTag))
            {
                NavigateUpFolder();
                return;
            }
            if (tag is ArchiveEntry entry && entry.IsFolder)
            {
                _currentFolder = NormalizeArchivePath(entry.Path);
                _archFilterBox.Text = "";
                PopulateArchiveGrid("");
                return;
            }
            await OpenSelectedEntryAsync(quickView: false);
        };
        _archGrid.KeyDown += async (_, e) =>
        {
            if (e.Alt && e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                ShowSelectedProperties();
            }
            else if (e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (_archGrid.SelectedRows.Count > 0 && ReferenceEquals(_archGrid.SelectedRows[0].Tag, ParentFolderTag))
                {
                    NavigateUpFolder();
                    return;
                }
                await OpenSelectedEntryAsync(quickView: false);
            }
            else if (e.KeyCode == Keys.F2)
            {
                e.Handled = true;
                await RunRenameEntryAsync();
            }
            else if (e.KeyCode == Keys.F3)
            {
                e.Handled = true;
                await OpenSelectedEntryAsync(quickView: true);
            }
            else if (e.KeyCode == Keys.F4)
            {
                e.Handled = true;
                await EditAndWatchEntryAsync();
            }
            else if (e.KeyCode == Keys.F7)
            {
                e.Handled = true;
                await RunCreateFolderAsync();
            }
            else if (e.KeyCode == Keys.Delete)
            {
                e.Handled = true;
                await RunDeleteEntriesAsync();
            }
            else if (e.KeyCode == Keys.Back)
            {
                e.Handled = true;
                if (!string.IsNullOrEmpty(_currentFolder))
                    NavigateUpFolder();
                else if (_archiveHistory.Count > 0)
                    await NavigateBackArchiveAsync();
            }
        };
    }

    private async Task OpenArchiveAsync(string archivePath, bool clearHistory = true)
    {
        if (_isBusy || !File.Exists(archivePath)) return;
        if (clearHistory)
        {
            _archiveHistory.Clear();
            _backArchBtn.Enabled = false;
        }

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
            var savedQueue = new Queue<string>(PasswordStore.LoadAll());
            while (true)
            {
                try
                {
                    _cts = new CancellationTokenSource();
                    var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
                    var info = await SevenZipEngine.ListArchiveAsync(archivePath, pass, _cts.Token);

                    _currentArchiveInfo = info;
                    _currentEntries.Clear();
                    _currentEntries.AddRange(info.Entries);
                    _currentFolder = "";
                    _archFilterBox.Text = "";
                    PopulateArchiveGrid("");

                    long totalUnpacked = info.Entries.Sum(e => e.Size);
                    var ratio = totalUnpacked > 0 ? (info.PhysicalSize * 100.0 / totalUnpacked) : 0;
                    _archInfoLabel.Text =
                        $"Định dạng: {info.Type}  •  Mục: {info.Entries.Count}  •  Gốc: {FormatSize(totalUnpacked)}  •  Nén: {FormatSize(info.PhysicalSize)} ({ratio:F1}%)  •  Solid: {(info.Solid ? "Yes" : "No")}";
                    _statusLabel.Text = $"Đã mở {Path.GetFileName(archivePath)} ({info.Entries.Count} mục). Nhấn đúp hoặc F3 để đọc tệp.";
                    break;
                }
                catch (UnauthorizedAccessException)
                {
                    if (savedQueue.Count > 0)
                    {
                        _extPassBox.Text = savedQueue.Dequeue();
                        continue;
                    }
                    var entered = PromptPassword(
                        "Archive có mật khẩu",
                        $"Nhập mật khẩu để mở \"{Path.GetFileName(archivePath)}\":");
                    if (entered is null)
                    {
                        _archGrid.Rows.Clear();
                        _currentEntries.Clear();
                        UpdateBreadcrumb();
                        _archInfoLabel.Text = "Đã hủy nhập mật khẩu cho Archive được mã hóa.";
                        _statusLabel.Text = "Cần mật khẩu để mở Archive.";
                        break;
                    }
                    _extPassBox.Text = entered;
                }
            }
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

    private static string NormalizeArchivePath(string path) =>
        path.Replace('/', '\\').Trim('\\');

    private void NavigateUpFolder()
    {
        if (string.IsNullOrEmpty(_currentFolder)) return;
        int idx = _currentFolder.LastIndexOf('\\');
        _currentFolder = idx > 0 ? _currentFolder[..idx] : "";
        PopulateArchiveGrid(_archFilterBox.Text);
    }

    private IEnumerable<T> SortItems<T>(IEnumerable<T> items, Func<T, string> getName, Func<T, ArchiveEntry> getEntry)
    {
        IOrderedEnumerable<T> ordered = _sortColumn switch
        {
            2 => _sortAscending ? items.OrderBy(x => getEntry(x).Size) : items.OrderByDescending(x => getEntry(x).Size),
            3 => _sortAscending ? items.OrderBy(x => getEntry(x).PackedSize) : items.OrderByDescending(x => getEntry(x).PackedSize),
            4 => _sortAscending ? items.OrderBy(x => getEntry(x).Modified, StringComparer.OrdinalIgnoreCase) : items.OrderByDescending(x => getEntry(x).Modified, StringComparer.OrdinalIgnoreCase),
            5 => _sortAscending ? items.OrderBy(x => getEntry(x).Crc, StringComparer.OrdinalIgnoreCase) : items.OrderByDescending(x => getEntry(x).Crc, StringComparer.OrdinalIgnoreCase),
            6 => _sortAscending ? items.OrderBy(x => getEntry(x).Method, StringComparer.OrdinalIgnoreCase) : items.OrderByDescending(x => getEntry(x).Method, StringComparer.OrdinalIgnoreCase),
            7 => _sortAscending ? items.OrderBy(x => getEntry(x).Encrypted) : items.OrderByDescending(x => getEntry(x).Encrypted),
            _ => _sortAscending ? items.OrderBy(getName, StringComparer.OrdinalIgnoreCase) : items.OrderByDescending(getName, StringComparer.OrdinalIgnoreCase)
        };
        return ordered;
    }

    private void PopulateArchiveGrid(string filter)
    {
        UpdateBreadcrumb();
        _archGrid.SuspendLayout();
        _archGrid.Rows.Clear();
        var q = filter.Trim();
        var folderIcon = ShellIconHelper.GetFolderIcon();

        if (!string.IsNullOrEmpty(q))
        {
            var matched = _currentEntries.Where(e => e.Path.Contains(q, StringComparison.OrdinalIgnoreCase));
            foreach (var e in SortItems(matched, e => e.Path, e => e))
            {
                int idx = _archGrid.Rows.Add(
                    e.IsFolder ? folderIcon : ShellIconHelper.GetFileIcon(e.Path),
                    e.Path,
                    e.IsFolder ? "<DIR>" : FormatSize(e.Size),
                    e.IsFolder ? "" : FormatSize(e.PackedSize),
                    e.Modified,
                    e.Crc,
                    e.Method,
                    e.Encrypted ? "Yes" : "No");
                _archGrid.Rows[idx].Tag = e;
            }
            _archGrid.ResumeLayout();
            return;
        }

        if (!string.IsNullOrEmpty(_currentFolder))
        {
            int upIdx = _archGrid.Rows.Add(folderIcon, "..", "<DIR>", "", "", "", "", "");
            _archGrid.Rows[upIdx].Tag = ParentFolderTag;
        }

        var prefix = string.IsNullOrEmpty(_currentFolder) ? "" : _currentFolder + "\\";
        var folders = new Dictionary<string, ArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        var files = new List<(string Name, ArchiveEntry Entry)>();

        foreach (var e in _currentEntries)
        {
            var norm = NormalizeArchivePath(e.Path);
            if (string.IsNullOrEmpty(norm)) continue;
            if (!string.IsNullOrEmpty(prefix) && !norm.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;

            var rel = norm[prefix.Length..];
            if (string.IsNullOrEmpty(rel)) continue;

            int slash = rel.IndexOf('\\');
            if (slash >= 0)
            {
                var subName = rel[..slash];
                if (!folders.ContainsKey(subName))
                {
                    folders[subName] = new ArchiveEntry(
                        prefix + subName, 0, 0, e.Modified, "D", "", "", false, true);
                }
            }
            else if (e.IsFolder)
            {
                folders[rel] = e;
            }
            else
            {
                files.Add((rel, e));
            }
        }

        foreach (var kv in SortItems(folders, k => k.Key, k => k.Value))
        {
            var e = kv.Value;
            int idx = _archGrid.Rows.Add(folderIcon, kv.Key, "<DIR>", "", e.Modified, "", "", "");
            _archGrid.Rows[idx].Tag = e;
        }

        foreach (var (name, e) in SortItems(files, f => f.Name, f => f.Entry))
        {
            int idx = _archGrid.Rows.Add(
                ShellIconHelper.GetFileIcon(name),
                name,
                FormatSize(e.Size),
                FormatSize(e.PackedSize),
                e.Modified,
                e.Crc,
                e.Method,
                e.Encrypted ? "Yes" : "No");
            _archGrid.Rows[idx].Tag = e;
        }

        _archGrid.ResumeLayout();
    }

    private async Task OpenSelectedEntryAsync(bool quickView)
    {
        if (_isBusy || _archGrid.SelectedRows.Count == 0) return;
        if (_archGrid.SelectedRows[0].Tag is not ArchiveEntry entry) return;

        if (entry.IsFolder)
        {
            _currentFolder = NormalizeArchivePath(entry.Path);
            _archFilterBox.Text = "";
            PopulateArchiveGrid("");
            return;
        }

        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive)) return;

        if (entry.Encrypted && string.IsNullOrEmpty(_extPassBox.Text))
        {
            var saved = PasswordStore.LoadAll();
            if (saved.Count > 0)
            {
                _extPassBox.Text = saved[0];
            }
            else
            {
                var entered = PromptPassword(
                    "Tệp được mã hóa",
                    $"Nhập mật khẩu để đọc \"{Path.GetFileName(entry.Path)}\":");
                if (entered is null) return;
                _extPassBox.Text = entered;
            }
        }

        SetBusy(true, $"Đang trích xuất để đọc: {Path.GetFileName(entry.Path)}...");
        try
        {
            string? extractedPath = null;
            var savedQueue = new Queue<string>(PasswordStore.LoadAll().Where(p => p != _extPassBox.Text));
            while (true)
            {
                try
                {
                    _cts = new CancellationTokenSource();
                    var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
                    var sessionDir = Path.Combine(_previewTempRoot, Guid.NewGuid().ToString("N")[..6]);
                    extractedPath = await SevenZipEngine.ExtractSingleEntryToTempAsync(
                        archive, entry.Path, sessionDir, pass, _cts.Token);
                    break;
                }
                catch (UnauthorizedAccessException)
                {
                    if (savedQueue.Count > 0)
                    {
                        _extPassBox.Text = savedQueue.Dequeue();
                        continue;
                    }
                    var entered = PromptPassword(
                        "Sai mật khẩu",
                        $"Mật khẩu chưa đúng. Nhập lại mật khẩu cho \"{Path.GetFileName(entry.Path)}\":");
                    if (entered is null)
                    {
                        _statusLabel.Text = "Đã hủy mở tệp.";
                        return;
                    }
                    _extPassBox.Text = entered;
                }
            }

            if (extractedPath is null || !File.Exists(extractedPath))
            {
                MessageBox.Show("Không tìm thấy tệp sau khi trích xuất.", "WinClean 7-Zip",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!quickView && ArchiveExtensions.Contains(Path.GetExtension(extractedPath)))
            {
                _archiveHistory.Push(archive);
                _backArchBtn.Enabled = true;
                SetBusy(false);
                await OpenArchiveAsync(extractedPath, clearHistory: false);
                return;
            }

            if (quickView)
            {
                _statusLabel.Text = $"Đang xem: {entry.Path}";
                var viewer = new FileViewerForm(extractedPath, entry.Path);
                viewer.Show(this);
            }
            else
            {
                var ext = Path.GetExtension(extractedPath);
                if (DangerousExtensions.Contains(ext))
                {
                    var scan = await DefenderScanner.ScanFileAsync(extractedPath);
                    var warn = MessageBox.Show(
                        $"Tệp \"{Path.GetFileName(entry.Path)}\" là tệp thực thi/script ({ext}).\n\n{scan.Summary}\n\nBạn có chắc chắn muốn chạy tệp này không?\n(Nhấn No rồi dùng F3 để xem mã/hex an toàn)",
                        "Cảnh báo bảo mật — WinClean 7-Zip",
                        MessageBoxButtons.YesNo,
                        scan.IsClean ? MessageBoxIcon.Warning : MessageBoxIcon.Stop,
                        MessageBoxDefaultButton.Button2);
                    if (warn != DialogResult.Yes)
                    {
                        _statusLabel.Text = $"Đã chặn chạy tệp thực thi: {entry.Path}";
                        return;
                    }
                }
                _statusLabel.Text = $"Đã mở tệp: {entry.Path}";
                Process.Start(new ProcessStartInfo(extractedPath) { UseShellExecute = true });
            }
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = "Đã hủy mở tệp.";
        }
        catch (Exception ex)
        {
            AppendLog("[ERR] " + ex.Message);
            var hint = entry.Encrypted && string.IsNullOrEmpty(_extPassBox.Text)
                ? "\n\nTệp này có mật khẩu — vui lòng nhập mật khẩu vào ô 'Mật khẩu' rồi thử lại."
                : "";
            MessageBox.Show($"Không thể mở tệp \"{entry.Path}\":\n{ex.Message}{hint}",
                "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
            if (entry.Encrypted && string.IsNullOrEmpty(_extPassBox.Text))
                _extPassBox.Focus();
        }
        finally
        {
            if (_isBusy) SetBusy(false);
        }
    }

    private async Task EditAndWatchEntryAsync()
    {
        if (_isBusy || _archGrid.SelectedRows.Count == 0) return;
        if (_archGrid.SelectedRows[0].Tag is not ArchiveEntry entry || entry.IsFolder) return;

        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive)) return;

        if (entry.Encrypted && string.IsNullOrEmpty(_extPassBox.Text))
        {
            var entered = PromptPassword("Tệp được mã hóa", $"Nhập mật khẩu để sửa \"{Path.GetFileName(entry.Path)}\":");
            if (entered is null) return;
            _extPassBox.Text = entered;
        }

        SetBusy(true, $"Đang trích xuất để sửa: {Path.GetFileName(entry.Path)}...");
        string sessionDir = Path.Combine(_previewTempRoot, "edit_" + Guid.NewGuid().ToString("N")[..6]);
        string? extractedPath = null;
        try
        {
            _cts = new CancellationTokenSource();
            var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
            extractedPath = await SevenZipEngine.ExtractSingleEntryToTempAsync(
                archive, entry.Path, sessionDir, pass, _cts.Token);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể trích xuất tệp để sửa:\n{ex.Message}", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            SetBusy(false);
        }

        if (extractedPath is null || !File.Exists(extractedPath)) return;

        var initialWrite = File.GetLastWriteTimeUtc(extractedPath);
        var watcher = new FileSystemWatcher(Path.GetDirectoryName(extractedPath)!, Path.GetFileName(extractedPath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = true
        };
        bool prompted = false;
        var debounce = new System.Windows.Forms.Timer { Interval = 600 };
        debounce.Tick += async (_, _) =>
        {
            debounce.Stop();
            if (prompted || !File.Exists(extractedPath)) return;
            if (File.GetLastWriteTimeUtc(extractedPath) == initialWrite) return;

            prompted = true;
            watcher.EnableRaisingEvents = false;
            var ans = MessageBox.Show(
                $"Tệp \"{Path.GetFileName(entry.Path)}\" vừa được chỉnh sửa.\nBạn có muốn cập nhật lại vào Archive \"{Path.GetFileName(archive)}\" không?",
                "Cập nhật Archive (F4)",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (ans == DialogResult.Yes && !_isBusy)
            {
                SetBusy(true, $"Đang cập nhật {Path.GetFileName(entry.Path)} vào Archive...");
                try
                {
                    var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
                    var res = await SevenZipEngine.UpdateEntryFromTempAsync(archive, entry.Path, sessionDir, pass);
                    if (res.Success)
                    {
                        SetBusy(false);
                        await OpenArchiveAsync(archive, clearHistory: false);
                        _statusLabel.Text = $"Đã cập nhật \"{entry.Path}\" vào Archive.";
                    }
                    else
                    {
                        MessageBox.Show($"Cập nhật thất bại:\n{res.Error}", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                finally
                {
                    if (_isBusy) SetBusy(false);
                }
            }

            watcher.Dispose();
            debounce.Dispose();
        };
        watcher.Changed += (_, _) =>
        {
            if (!IsDisposed)
                BeginInvoke(() => { debounce.Stop(); debounce.Start(); });
        };

        try
        {
            Process.Start(new ProcessStartInfo(extractedPath) { UseShellExecute = true });
            _statusLabel.Text = $"Đang sửa \"{Path.GetFileName(entry.Path)}\" — lưu tệp để tự động cập nhật vào Archive.";
        }
        catch
        {
            Process.Start("notepad.exe", $"\"{extractedPath}\"");
        }
    }

    private async Task RunRenameEntryAsync()
    {
        if (_isBusy || _archGrid.SelectedRows.Count != 1) return;
        if (_archGrid.SelectedRows[0].Tag is not ArchiveEntry entry) return;

        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive)) return;

        var oldName = Path.GetFileName(NormalizeArchivePath(entry.Path));
        var newName = PromptTextInput("Đổi tên mục trong Archive", $"Nhập tên mới cho \"{oldName}\":", oldName);
        if (string.IsNullOrWhiteSpace(newName) || newName == oldName) return;

        var norm = NormalizeArchivePath(entry.Path);
        int lastSlash = norm.LastIndexOf('\\');
        var newPath = lastSlash >= 0 ? norm[..(lastSlash + 1)] + newName.Trim() : newName.Trim();

        SetBusy(true, $"Đang đổi tên {oldName} → {newName}...");
        try
        {
            var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
            var res = await SevenZipEngine.RenameEntryAsync(archive, entry.Path, newPath, pass);
            if (res.Success)
            {
                SetBusy(false);
                await OpenArchiveAsync(archive, clearHistory: false);
                _statusLabel.Text = $"Đã đổi tên thành \"{newPath}\".";
            }
            else
            {
                MessageBox.Show($"Không thể đổi tên:\n{res.Error}", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            if (_isBusy) SetBusy(false);
        }
    }

    private async Task AddFilesToOpenArchiveAsync(string[] files)
    {
        if (_isBusy || files.Length == 0) return;
        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive)) return;

        var destInfo = string.IsNullOrEmpty(_currentFolder) ? "thư mục gốc" : $"\"{_currentFolder}\"";
        if (MessageBox.Show(
            $"Thêm {files.Length} mục vừa thả vào {destInfo} trong Archive \"{Path.GetFileName(archive)}\"?",
            "Thêm vào Archive",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        var savedFolder = _currentFolder;
        var args = new List<string> { "a", "-bsp1", "-sccUTF-8", "-y" };
        if (!string.IsNullOrEmpty(_extPassBox.Text)) args.Add($"-p{_extPassBox.Text}");
        args.Add(archive);
        args.AddRange(files);

        var res = await ExecuteEngineTaskAsync("Đang thêm tệp vào Archive...", args);
        if (res is null || !res.Success) return;

        if (!string.IsNullOrEmpty(savedFolder))
        {
            var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
            foreach (var f in files)
            {
                var name = Path.GetFileName(f.TrimEnd('\\', '/'));
                if (!string.IsNullOrEmpty(name))
                    await SevenZipEngine.RenameEntryAsync(archive, name, $"{savedFolder}\\{name}", pass);
            }
        }

        await OpenArchiveAsync(archive, clearHistory: false);
        if (!string.IsNullOrEmpty(savedFolder))
        {
            _currentFolder = savedFolder;
            PopulateArchiveGrid("");
        }
    }

    private async Task RunCreateFolderAsync()
    {
        if (_isBusy) return;
        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive)) return;

        var name = PromptTextInput("Tạo thư mục mới (F7)", "Nhập tên thư mục mới:", "NewFolder");
        if (string.IsNullOrWhiteSpace(name)) return;

        var rel = string.IsNullOrEmpty(_currentFolder) ? name.Trim() : $"{_currentFolder}\\{name.Trim()}";
        SetBusy(true, $"Đang tạo thư mục {rel}...");
        try
        {
            var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
            var res = await SevenZipEngine.CreateFolderInArchiveAsync(archive, rel, pass);
            if (res.Success)
            {
                var savedFolder = _currentFolder;
                SetBusy(false);
                await OpenArchiveAsync(archive, clearHistory: false);
                _currentFolder = savedFolder;
                PopulateArchiveGrid("");
            }
            else
            {
                MessageBox.Show($"Không thể tạo thư mục:\n{res.Error}", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            if (_isBusy) SetBusy(false);
        }
    }

    private async Task RunRescueExtractAsync()
    {
        if (_isBusy) return;
        var archive = _archPathBox.Text.Trim();
        var dest = _extOutputBox.Text.Trim();
        if (!File.Exists(archive) || string.IsNullOrWhiteSpace(dest))
        {
            MessageBox.Show("Vui lòng chọn tệp Archive và thư mục đích.", "Cứu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Directory.CreateDirectory(dest);
        var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
        var args = new List<string> { "x", "-aoa", "-bsp1", "-bb1", "-sccUTF-8", "-y", $"-o{dest}" };
        if (!string.IsNullOrEmpty(pass)) args.Add($"-p{pass}");
        args.Add(archive);

        var res = await ExecuteEngineTaskAsync("Đang giải nén cứu dữ liệu...", args);
        if (res is null) return;

        if (res.Success)
        {
            _statusLabel.Text = $"Giải nén hoàn tất (không có lỗi) tới: {dest}";
            MessageBox.Show($"Tất cả tệp đều toàn vẹn và đã giải nén tới:\n{dest}", "Cứu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Fallback: extract file-by-file so intact entries are salvaged even if some are corrupted
        var fileEntries = _currentEntries.Where(e => !e.IsFolder).ToList();
        if (fileEntries.Count == 0)
        {
            MessageBox.Show("Archive bị hỏng header quá nặng, không thể liệt kê tệp.", "Cứu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        int ok = 0, fail = 0;
        SetBusy(true, $"Đang cứu từng tệp ({fileEntries.Count} tệp)...");
        try
        {
            _cts = new CancellationTokenSource();
            for (int i = 0; i < fileEntries.Count; i++)
            {
                _cts.Token.ThrowIfCancellationRequested();
                var entry = fileEntries[i];
                SetProgress((int)((i + 1) * 100.0 / fileEntries.Count), $"Cứu {i + 1}/{fileEntries.Count}: {Path.GetFileName(entry.Path)}");
                var singleArgs = new List<string> { "x", "-aoa", "-sccUTF-8", "-y", $"-o{dest}" };
                if (!string.IsNullOrEmpty(pass)) singleArgs.Add($"-p{pass}");
                singleArgs.Add(archive);
                singleArgs.Add(entry.Path);
                var r = await SevenZipEngine.RunAsync(singleArgs, cancellationToken: _cts.Token, lowPriority: _lowPriorityChk.Checked);
                if (r.Success) ok++;
                else fail++;
            }
            _statusLabel.Text = $"Cứu dữ liệu xong: {ok} tệp thành công, {fail} tệp hỏng.";
            MessageBox.Show(
                $"Hoàn tất cứu dữ liệu!\n• Đã cứu được: {ok} tệp\n• Tệp bị hỏng không thể đọc: {fail} tệp\n\nThư mục đích: {dest}",
                "Cứu dữ liệu Archive",
                MessageBoxButtons.OK,
                ok > 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = "Đã hủy cứu dữ liệu.";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task StartDragOutToExplorerAsync()
    {
        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive) || _archGrid.SelectedRows.Count == 0) return;

        var selected = _archGrid.SelectedRows
            .Cast<DataGridViewRow>()
            .Select(r => r.Tag)
            .OfType<ArchiveEntry>()
            .ToList();
        if (selected.Count == 0) return;

        long totalBytes = selected.Sum(e => e.Size);
        if (totalBytes > 150 * 1024 * 1024)
        {
            MessageBox.Show("Tổng dung lượng kéo-thả vượt quá 150 MB. Vui lòng dùng nút 'Giải nén Mục chọn'.",
                "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var dragDir = Path.Combine(_previewTempRoot, "drag_" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(dragDir);
        var args = new List<string> { "x", "-aoa", "-sccUTF-8", "-y", $"-o{dragDir}" };
        if (!string.IsNullOrEmpty(_extPassBox.Text)) args.Add($"-p{_extPassBox.Text}");
        args.Add(archive);
        foreach (var e in selected) args.Add(e.Path);

        Cursor = Cursors.WaitCursor;
        try
        {
            var res = await SevenZipEngine.RunAsync(args);
            if (!res.Success) return;

            var topPaths = Directory.GetFileSystemEntries(dragDir);
            if (topPaths.Length > 0)
            {
                var dataObj = new DataObject(DataFormats.FileDrop, topPaths);
                _archGrid.DoDragDrop(dataObj, DragDropEffects.Copy);
            }
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void ShowSelectedProperties()
    {
        if (_archGrid.SelectedRows.Count == 0 || _archGrid.SelectedRows[0].Tag is not ArchiveEntry e) return;
        var ratio = e.Size > 0 ? (e.PackedSize * 100.0 / e.Size) : 0;
        var info =
            $"Đường dẫn: {e.Path}\n" +
            $"Loại: {(e.IsFolder ? "Thư mục" : "Tệp")}\n" +
            $"Kích thước gốc: {FormatSize(e.Size)} ({e.Size:N0} bytes)\n" +
            $"Kích thước nén: {FormatSize(e.PackedSize)} ({ratio:F1}%)\n" +
            $"Ngày sửa: {e.Modified}\n" +
            $"Thuộc tính: {e.Attributes}\n" +
            $"CRC: {e.Crc}\n" +
            $"Phương thức: {e.Method}\n" +
            $"Mã hóa: {(e.Encrypted ? "Có" : "Không")}";
        MessageBox.Show(info, $"Thuộc tính — {Path.GetFileName(NormalizeArchivePath(e.Path))}",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private string? PromptTextInput(string title, string message, string defaultValue)
    {
        using var dlg = new Form
        {
            Text = title,
            Size = new Size(420, 155),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = BgCard,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f)
        };
        var lbl = new Label { Text = message, Location = new Point(16, 14), Size = new Size(372, 22), ForeColor = TextPrimary };
        var box = new TextBox
        {
            Text = defaultValue,
            Location = new Point(16, 42),
            Size = new Size(372, 26),
            BackColor = BgInput,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        var okBtn = MakeButton("Xác nhận", Accent, 100, 30);
        okBtn.Location = new Point(180, 78);
        okBtn.DialogResult = DialogResult.OK;
        var cancelBtn = MakeButton("Hủy", BtnNeutral, 100, 30);
        cancelBtn.Location = new Point(288, 78);
        cancelBtn.DialogResult = DialogResult.Cancel;
        dlg.Controls.AddRange([lbl, box, okBtn, cancelBtn]);
        dlg.AcceptButton = okBtn;
        dlg.CancelButton = cancelBtn;
        return dlg.ShowDialog(this) == DialogResult.OK ? box.Text : null;
    }

    private async Task NavigateBackArchiveAsync()
    {
        if (_isBusy || _archiveHistory.Count == 0) return;
        var prev = _archiveHistory.Pop();
        _backArchBtn.Enabled = _archiveHistory.Count > 0;
        await OpenArchiveAsync(prev, clearHistory: false);
    }

    private string? PromptPassword(string title, string message)
    {
        using var dlg = new Form
        {
            Text = title,
            Size = new Size(420, 195),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = BgCard,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f)
        };

        var lbl = new Label
        {
            Text = message,
            Location = new Point(16, 14),
            Size = new Size(372, 24),
            ForeColor = TextPrimary
        };

        var box = new TextBox
        {
            Location = new Point(16, 44),
            Size = new Size(372, 26),
            BackColor = BgInput,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            UseSystemPasswordChar = true
        };

        var showChk = new CheckBox
        {
            Text = "Hiện mật khẩu",
            Location = new Point(16, 76),
            AutoSize = true,
            ForeColor = TextSecondary
        };
        showChk.CheckedChanged += (_, _) => box.UseSystemPasswordChar = !showChk.Checked;

        var saveChk = new CheckBox
        {
            Text = "Lưu mật khẩu này (DPAPI)",
            Location = new Point(145, 76),
            AutoSize = true,
            ForeColor = TextSecondary
        };

        var okBtn = MakeButton("Xác nhận", Accent, 100, 30);
        okBtn.Location = new Point(180, 114);
        okBtn.DialogResult = DialogResult.OK;

        var cancelBtn = MakeButton("Hủy", BtnNeutral, 100, 30);
        cancelBtn.Location = new Point(288, 114);
        cancelBtn.DialogResult = DialogResult.Cancel;

        dlg.Controls.AddRange([lbl, box, showChk, saveChk, okBtn, cancelBtn]);
        dlg.AcceptButton = okBtn;
        dlg.CancelButton = cancelBtn;

        if (dlg.ShowDialog(this) != DialogResult.OK)
            return null;

        if (saveChk.Checked && !string.IsNullOrEmpty(box.Text))
            PasswordStore.AddPassword(box.Text);
        return box.Text;
    }

    private void ApplyCompressionPreset(int presetIdx)
    {
        switch (presetIdx)
        {
            case 1: // Siêu nén 7z Ultra + Solid
                _compFormatBox.SelectedIndex = 0; // 7z
                _compLevelBox.SelectedIndex = 5;  // 9 - Ultra
                _compMethodBox.SelectedIndex = 1; // LZMA2
                _compSplitBox.SelectedIndex = 0;
                _compSolidChk.Checked = true;
                break;
            case 2: // Tương thích ZIP
                _compFormatBox.SelectedIndex = 1; // zip
                _compLevelBox.SelectedIndex = 3;  // 5 - Normal
                _compMethodBox.SelectedIndex = 3; // Deflate
                _compSplitBox.SelectedIndex = 0;
                break;
            case 3: // Chia 25MB gửi Mail/Zalo
                _compFormatBox.SelectedIndex = 0; // 7z
                _compLevelBox.SelectedIndex = 3;  // 5 - Normal
                _compMethodBox.SelectedIndex = 1; // LZMA2
                _compSplitBox.Text = "25m";
                _compSolidChk.Checked = true;
                break;
            case 4: // Backup nhanh
                _compFormatBox.SelectedIndex = 0; // 7z
                _compLevelBox.SelectedIndex = 1;  // 1 - Fastest
                _compMethodBox.SelectedIndex = 1; // LZMA2
                _compSplitBox.SelectedIndex = 0;
                _compSolidChk.Checked = false;
                break;
        }
    }

    private void UpdateBreadcrumb()
    {
        _breadcrumbPanel.Controls.Clear();
        var archiveName = string.IsNullOrWhiteSpace(_archPathBox.Text)
            ? "(Chưa mở Archive)"
            : Path.GetFileName(_archPathBox.Text);

        var rootBtn = new LinkLabel
        {
            Text = $"📦 {archiveName}",
            AutoSize = true,
            LinkColor = Accent,
            ActiveLinkColor = Color.White,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            Margin = new Padding(0, 3, 2, 0)
        };
        rootBtn.Click += (_, _) =>
        {
            _currentFolder = "";
            _archFilterBox.Text = "";
            PopulateArchiveGrid("");
        };
        _breadcrumbPanel.Controls.Add(rootBtn);

        if (string.IsNullOrEmpty(_currentFolder)) return;

        var parts = _currentFolder.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        var accum = "";
        foreach (var part in parts)
        {
            accum = string.IsNullOrEmpty(accum) ? part : accum + "\\" + part;
            var targetFolder = accum;

            _breadcrumbPanel.Controls.Add(new Label
            {
                Text = "›",
                AutoSize = true,
                ForeColor = TextSecondary,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(2, 1, 2, 0)
            });

            var segBtn = new LinkLabel
            {
                Text = part,
                AutoSize = true,
                LinkColor = TextPrimary,
                ActiveLinkColor = Accent,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Font = new Font("Segoe UI", 8.8f),
                Margin = new Padding(0, 3, 2, 0)
            };
            segBtn.Click += (_, _) =>
            {
                _currentFolder = targetFolder;
                _archFilterBox.Text = "";
                PopulateArchiveGrid("");
            };
            _breadcrumbPanel.Controls.Add(segBtn);
        }
    }

    private void OpenPasswordManagerDialog()
    {
        using var dlg = new Form
        {
            Text = "Quản lý mật khẩu đã lưu (DPAPI)",
            Size = new Size(440, 330),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = BgCard,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f)
        };

        var list = new ListBox
        {
            Location = new Point(14, 14),
            Size = new Size(396, 180),
            BackColor = BgInput,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        var saved = PasswordStore.LoadAll();
        foreach (var p in saved) list.Items.Add(p);

        var addBox = new TextBox
        {
            Location = new Point(14, 204),
            Size = new Size(292, 26),
            BackColor = BgInput,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Nhập mật khẩu mới cần lưu..."
        };
        var addBtn = MakeButton("+ Thêm", Accent, 96, 26);
        addBtn.Location = new Point(314, 204);
        addBtn.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(addBox.Text) && !list.Items.Contains(addBox.Text))
            {
                list.Items.Insert(0, addBox.Text);
                PasswordStore.SaveAll(list.Items.Cast<string>());
                addBox.Clear();
            }
        };

        var useBtn = MakeButton("Dùng ngay", Green, 104, 30);
        useBtn.Location = new Point(14, 244);
        useBtn.Click += (_, _) =>
        {
            if (list.SelectedItem is string s)
            {
                _extPassBox.Text = s;
                dlg.Close();
            }
        };

        var delBtn = MakeButton("Xóa chọn", Red, 96, 30);
        delBtn.Location = new Point(126, 244);
        delBtn.Click += (_, _) =>
        {
            if (list.SelectedIndex >= 0)
            {
                list.Items.RemoveAt(list.SelectedIndex);
                PasswordStore.SaveAll(list.Items.Cast<string>());
            }
        };

        var closeBtn = MakeButton("Đóng", BtnNeutral, 96, 30);
        closeBtn.Location = new Point(314, 244);
        closeBtn.Click += (_, _) => dlg.Close();

        dlg.Controls.AddRange([list, addBox, addBtn, useBtn, delBtn, closeBtn]);
        dlg.ShowDialog(this);
    }

    private async Task ScanSelectedEntryWithDefenderAsync()
    {
        if (_isBusy || _archGrid.SelectedRows.Count == 0) return;
        if (_archGrid.SelectedRows[0].Tag is not ArchiveEntry entry || entry.IsFolder) return;

        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive)) return;

        SetBusy(true, $"Đang trích xuất & quét Virus: {Path.GetFileName(entry.Path)}...");
        try
        {
            var pass = string.IsNullOrEmpty(_extPassBox.Text) ? null : _extPassBox.Text;
            var scanDir = Path.Combine(_previewTempRoot, "scan_" + Guid.NewGuid().ToString("N")[..6]);
            var extracted = await SevenZipEngine.ExtractSingleEntryToTempAsync(archive, entry.Path, scanDir, pass);
            if (extracted is null || !File.Exists(extracted))
            {
                MessageBox.Show("Không thể trích xuất tệp để quét.", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var res = await DefenderScanner.ScanFileAsync(extracted);
            MessageBox.Show(
                $"Tệp: {entry.Path}\n\n{res.Summary}",
                "Quét Virus — Windows Defender",
                MessageBoxButtons.OK,
                res.IsClean ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            _statusLabel.Text = res.Summary;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi quét Virus:\n{ex.Message}", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (_isBusy) SetBusy(false);
        }
    }

    private async Task RunConvertTo7zAsync()
    {
        if (_isBusy) return;
        var archive = _archPathBox.Text.Trim();
        if (!File.Exists(archive)) return;

        if (Path.GetExtension(archive).Equals(".7z", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Tệp hiện tại đã ở định dạng .7z rồi.", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var out7z = Path.Combine(
            Path.GetDirectoryName(archive) ?? "",
            Path.GetFileNameWithoutExtension(archive) + ".7z");

        if (MessageBox.Show(
            $"Chuyển đổi \"{Path.GetFileName(archive)}\" sang \"{Path.GetFileName(out7z)}\" (LZMA2)?",
            "Chuyển đổi sang .7z",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        var tempDir = Path.Combine(_previewTempRoot, "conv_" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(tempDir);

        var extArgs = new List<string> { "x", "-aoa", "-bsp1", "-sccUTF-8", "-y", $"-o{tempDir}" };
        if (!string.IsNullOrEmpty(_extPassBox.Text)) extArgs.Add($"-p{_extPassBox.Text}");
        extArgs.Add(archive);

        var extRes = await ExecuteEngineTaskAsync("Đang giải nén tạm để chuyển đổi...", extArgs);
        if (extRes is null || !extRes.Success)
        {
            MessageBox.Show("Giải nén tạm thất bại. Kiểm tra mật khẩu hoặc Console.", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var compArgs = new List<string> { "a", "-t7z", "-mx=7", "-m0=LZMA2", "-ms=on", "-mmt=on", "-bsp1", "-sccUTF-8", "-y", out7z, Path.Combine(tempDir, "*") };
        if (!string.IsNullOrEmpty(_extPassBox.Text))
        {
            compArgs.Add($"-p{_extPassBox.Text}");
            compArgs.Add("-mhe=on");
        }

        var compRes = await ExecuteEngineTaskAsync("Đang đóng gói sang .7z...", compArgs);
        if (compRes is not null && compRes.Success && File.Exists(out7z))
        {
            _statusLabel.Text = $"Đã chuyển đổi thành công: {out7z}";
            await OpenArchiveAsync(out7z);
            MessageBox.Show($"Đã chuyển đổi xong!\n{out7z}", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else
        {
            MessageBox.Show("Đóng gói .7z thất bại. Xem Console để biết chi tiết.", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task RunExtractAsync(bool selectedOnly, bool smartExtract = false)
    {
        if (_isBusy) return;
        var archive = _archPathBox.Text.Trim();
        var dest = _extOutputBox.Text.Trim();
        if (!File.Exists(archive))
        {
            MessageBox.Show("Vui lòng chọn tệp Archive.", "7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (smartExtract && _currentArchiveInfo is not null)
        {
            var parentDir = Path.GetDirectoryName(archive) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            dest = SevenZipEngine.ComputeSmartExtractTarget(_currentArchiveInfo, archive, parentDir);
            _extOutputBox.Text = dest;
        }
        if (string.IsNullOrWhiteSpace(dest))
        {
            MessageBox.Show("Vui lòng chọn thư mục giải nén.", "7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (selectedOnly && _archGrid.SelectedRows.Count == 0)
        {
            MessageBox.Show("Vui lòng chọn ít nhất một mục trong danh sách.", "7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Directory.CreateDirectory(dest);
        var cmd = (smartExtract || _extKeepPathsChk.Checked) ? "x" : "e";
        var ovr = _extOverwriteBox.SelectedIndex switch { 1 => "-aos", 2 => "-aou", 3 => "-aot", _ => "-aoa" };

        var args = new List<string> { cmd, ovr, "-bsp1", "-bb1", "-sccUTF-8", "-y", $"-o{dest}" };
        if (!string.IsNullOrEmpty(_extPassBox.Text)) args.Add($"-p{_extPassBox.Text}");
        args.Add(archive);

        if (selectedOnly)
        {
            foreach (DataGridViewRow row in _archGrid.SelectedRows)
                if (row.Tag is ArchiveEntry entry) args.Add(entry.Path);
        }

        var res = await ExecuteEngineTaskAsync(smartExtract ? "Đang giải nén thông minh..." : "Đang giải nén...", args);
        if (res is null) return;

        if (res.Success)
        {
            _statusLabel.Text = $"Giải nén hoàn tất tới: {dest}";
            if (_extDeleteArchChk.Checked)
            {
                try { File.Delete(archive); } catch { }
            }
            if (_extOpenDestChk.Checked)
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dest}\"") { UseShellExecute = true });
            }
            else if (!_shutdownAfterChk.Checked)
            {
                MessageBox.Show($"Giải nén thành công!\n{dest}", "7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            TriggerShutdownIfChecked();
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

    private async Task RunSplitFileAsync()
    {
        if (_isBusy) return;
        var src = _splitFileBox.Text.Trim();
        if (!File.Exists(src))
        {
            MessageBox.Show("Vui lòng chọn tệp nguồn cần tách.", "Tách tệp", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var sizeText = _splitSizeBox.Text.Trim().ToUpperInvariant().Replace("MB", "").Trim();
        if (!long.TryParse(sizeText, out long mb) || mb <= 0)
        {
            MessageBox.Show("Kích thước mỗi phần (MB) không hợp lệ.", "Tách tệp", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        long chunkSize = mb * 1024L * 1024L;

        SetBusy(true, $"Đang tách tệp {Path.GetFileName(src)}...");
        try
        {
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            long totalLen = new FileInfo(src).Length;
            int parts = await Task.Run(async () =>
            {
                var buf = new byte[1024 * 1024];
                long totalRead = 0;
                int partIdx = 1;
                using var fs = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read, buf.Length, useAsync: true);
                while (totalRead < totalLen)
                {
                    ct.ThrowIfCancellationRequested();
                    var partPath = $"{src}.{partIdx:D3}";
                    long partWritten = 0;
                    using (var outFs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, buf.Length, useAsync: true))
                    {
                        while (partWritten < chunkSize)
                        {
                            int toRead = (int)Math.Min(buf.Length, chunkSize - partWritten);
                            int n = await fs.ReadAsync(buf.AsMemory(0, toRead), ct);
                            if (n <= 0) break;
                            await outFs.WriteAsync(buf.AsMemory(0, n), ct);
                            partWritten += n;
                            totalRead += n;
                            int pct = totalLen > 0 ? (int)(totalRead * 100 / totalLen) : 100;
                            BeginInvoke(() => SetProgress(pct, $"Đang tách phần .{partIdx:D3} ({pct}%)"));
                        }
                    }
                    partIdx++;
                }
                return partIdx - 1;
            }, ct);

            _statusLabel.Text = $"Đã tách xong thành {parts} phần (.001..{parts:D3}).";
            MessageBox.Show($"Đã tách tệp thành {parts} phần!\n{src}.001 ...", "Tách tệp", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = "Đã hủy tách tệp.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi tách tệp:\n{ex.Message}", "Tách tệp", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task RunCombineFileAsync()
    {
        if (_isBusy) return;
        var firstPart = _splitFileBox.Text.Trim();
        if (!File.Exists(firstPart) || !firstPart.EndsWith(".001", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Vui lòng chọn tệp phần đầu tiên có đuôi .001.", "Ghép tệp", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var basePath = firstPart[..^4];
        var parts = new List<string>();
        for (int i = 1; ; i++)
        {
            var p = $"{basePath}.{i:D3}";
            if (!File.Exists(p)) break;
            parts.Add(p);
        }

        var outPath = File.Exists(basePath)
            ? Path.Combine(Path.GetDirectoryName(basePath) ?? "", Path.GetFileNameWithoutExtension(basePath) + "_combined" + Path.GetExtension(basePath))
            : basePath;

        SetBusy(true, $"Đang ghép {parts.Count} phần...");
        try
        {
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            long totalLen = parts.Sum(p => new FileInfo(p).Length);

            await Task.Run(async () =>
            {
                var buf = new byte[1024 * 1024];
                long written = 0;
                using var outFs = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.None, buf.Length, useAsync: true);
                for (int i = 0; i < parts.Count; i++)
                {
                    using var inFs = new FileStream(parts[i], FileMode.Open, FileAccess.Read, FileShare.Read, buf.Length, useAsync: true);
                    int n;
                    while ((n = await inFs.ReadAsync(buf, ct)) > 0)
                    {
                        await outFs.WriteAsync(buf.AsMemory(0, n), ct);
                        written += n;
                        int pct = totalLen > 0 ? (int)(written * 100 / totalLen) : 100;
                        BeginInvoke(() => SetProgress(pct, $"Đang ghép phần {i + 1}/{parts.Count} ({pct}%)"));
                    }
                }
            }, ct);

            _statusLabel.Text = $"Ghép tệp hoàn tất: {outPath}";
            MessageBox.Show($"Đã ghép {parts.Count} phần thành:\n{outPath}", "Ghép tệp", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = "Đã hủy ghép tệp.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi ghép tệp:\n{ex.Message}", "Ghép tệp", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task RunCompareArchivesAsync()
    {
        if (_isBusy) return;
        var pathA = _diffPathABox.Text.Trim();
        var pathB = _diffPathBBox.Text.Trim();
        if (!File.Exists(pathA) || !File.Exists(pathB))
        {
            MessageBox.Show("Vui lòng chọn đầy đủ Archive A và Archive B.", "So sánh Archive", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SetBusy(true, "Đang đọc và so sánh 2 Archive...");
        try
        {
            _cts = new CancellationTokenSource();
            var infoA = await SevenZipEngine.ListArchiveAsync(pathA, cancellationToken: _cts.Token);
            var infoB = await SevenZipEngine.ListArchiveAsync(pathB, cancellationToken: _cts.Token);

            var mapA = infoA.Entries.Where(e => !e.IsFolder)
                .ToDictionary(e => NormalizeArchivePath(e.Path), e => e, StringComparer.OrdinalIgnoreCase);
            var mapB = infoB.Entries.Where(e => !e.IsFolder)
                .ToDictionary(e => NormalizeArchivePath(e.Path), e => e, StringComparer.OrdinalIgnoreCase);

            var allKeys = mapA.Keys.Union(mapB.Keys, StringComparer.OrdinalIgnoreCase)
                .OrderBy(k => k, StringComparer.OrdinalIgnoreCase);

            _diffGrid.SuspendLayout();
            _diffGrid.Rows.Clear();
            int added = 0, removed = 0, changed = 0, same = 0;

            foreach (var k in allKeys)
            {
                bool inA = mapA.TryGetValue(k, out var a);
                bool inB = mapB.TryGetValue(k, out var b);

                if (!inA && inB)
                {
                    added++;
                    int idx = _diffGrid.Rows.Add("➕ Mới (chỉ B)", k, "--", FormatSize(b!.Size), "--", b.Crc);
                    _diffGrid.Rows[idx].DefaultCellStyle.ForeColor = Green;
                }
                else if (inA && !inB)
                {
                    removed++;
                    int idx = _diffGrid.Rows.Add("➖ Đã xóa (chỉ A)", k, FormatSize(a!.Size), "--", a.Crc, "--");
                    _diffGrid.Rows[idx].DefaultCellStyle.ForeColor = Color.FromArgb(248, 113, 113);
                }
                else if (inA && inB)
                {
                    bool diff = a!.Size != b!.Size || !string.Equals(a.Crc, b.Crc, StringComparison.OrdinalIgnoreCase);
                    if (diff)
                    {
                        changed++;
                        int idx = _diffGrid.Rows.Add("✏ Đã sửa", k, FormatSize(a.Size), FormatSize(b.Size), a.Crc, b.Crc);
                        _diffGrid.Rows[idx].DefaultCellStyle.ForeColor = Color.FromArgb(251, 191, 36);
                    }
                    else
                    {
                        same++;
                        if (_diffShowSameChk.Checked)
                        {
                            int idx = _diffGrid.Rows.Add("✔ Giống nhau", k, FormatSize(a.Size), FormatSize(b.Size), a.Crc, b.Crc);
                            _diffGrid.Rows[idx].DefaultCellStyle.ForeColor = TextSecondary;
                        }
                    }
                }
            }
            _diffGrid.ResumeLayout();

            _statusLabel.Text = $"So sánh xong: +{added} mới, -{removed} xóa, ~{changed} sửa, {same} giống nhau.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi so sánh Archive:\n{ex.Message}", "So sánh Archive", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetBusy(false);
        }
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
                _cts.Token,
                lowPriority: _lowPriorityChk.Checked);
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

    private void TriggerShutdownIfChecked()
    {
        if (!_shutdownAfterChk.Checked) return;
        Process.Start(new ProcessStartInfo("shutdown", "/s /t 30 /c \"WinClean 7-Zip đã hoàn tất tác vụ.\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false
        });
        if (MessageBox.Show(
            "Tác vụ đã hoàn tất. Máy tính sẽ tắt sau 30 giây.\nNhấn Cancel để hủy tắt máy.",
            "Hẹn giờ tắt máy — WinClean 7-Zip",
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Warning) == DialogResult.Cancel)
        {
            Process.Start(new ProcessStartInfo("shutdown", "/a")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            });
            _shutdownAfterChk.Checked = false;
        }
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _isBusy = busy;
        _cancelBtn.Enabled = busy;
        _cancelBtn.BackColor = busy ? Red : BtnNeutral;
        _cancelBtn.ForeColor = busy ? Color.White : TextSecondary;
        _compRunBtn.Enabled = !busy;
        _openEntryBtn.Enabled = !busy;
        _viewEntryBtn.Enabled = !busy;
        _editEntryBtn.Enabled = !busy;
        _newFolderBtn.Enabled = !busy;
        _statsBtn.Enabled = !busy;
        _backArchBtn.Enabled = !busy && _archiveHistory.Count > 0;
        _extAllBtn.Enabled = !busy;
        _extSmartBtn.Enabled = !busy;
        _extSelBtn.Enabled = !busy;
        _rescueBtn.Enabled = !busy;
        _testArchBtn.Enabled = !busy;
        _convert7zBtn.Enabled = !busy;
        _delEntryBtn.Enabled = !busy;
        _hashRunBtn.Enabled = !busy;
        _benchBtn.Enabled = !busy;
        _splitRunBtn.Enabled = !busy;
        _combineRunBtn.Enabled = !busy;
        _diffRunBtn.Enabled = !busy;
        _batchExtBtn.Enabled = !busy;
        _batchConvBtn.Enabled = !busy;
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

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        SavePrefs();
        try
        {
            if (Directory.Exists(_previewTempRoot))
                Directory.Delete(_previewTempRoot, recursive: true);
        }
        catch { }
        base.OnFormClosed(e);
    }

    private async Task RunBatchExtractAsync()
    {
        if (_isBusy) return;
        using var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Title = "Chọn nhiều tệp Archive để giải nén vào thư mục riêng",
            Filter = "Archives|*.7z;*.zip;*.rar;*.tar;*.gz;*.xz;*.iso;*.cab|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.FileNames.Length == 0) return;

        int ok = 0, fail = 0;
        SetBusy(true, $"Đang giải nén hàng loạt ({dlg.FileNames.Length} tệp)...");
        try
        {
            _cts = new CancellationTokenSource();
            for (int i = 0; i < dlg.FileNames.Length; i++)
            {
                _cts.Token.ThrowIfCancellationRequested();
                var arch = dlg.FileNames[i];
                var parent = Path.GetDirectoryName(arch) ?? Environment.CurrentDirectory;
                var outDir = Path.Combine(parent, Path.GetFileNameWithoutExtension(arch));
                Directory.CreateDirectory(outDir);
                SetProgress((int)((i + 1) * 100.0 / dlg.FileNames.Length), $"Giải nén {i + 1}/{dlg.FileNames.Length}: {Path.GetFileName(arch)}");

                var args = new List<string> { "x", "-aoa", "-sccUTF-8", "-y", $"-o{outDir}", arch };
                var res = await SevenZipEngine.RunAsync(args, cancellationToken: _cts.Token, lowPriority: _lowPriorityChk.Checked);
                if (res.Success) ok++;
                else fail++;
            }
            _statusLabel.Text = $"Giải nén hàng loạt xong: {ok} thành công, {fail} lỗi.";
            MessageBox.Show($"Hoàn tất giải nén hàng loạt!\n• Thành công: {ok}\n• Lỗi: {fail}",
                "Giải nén hàng loạt", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = "Đã hủy giải nén hàng loạt.";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task RunBatchConvertTo7zAsync()
    {
        if (_isBusy) return;
        using var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Title = "Chọn nhiều Archive (.zip/.rar/.tar...) để đổi sang .7z",
            Filter = "Archives|*.zip;*.rar;*.tar;*.gz;*.tgz;*.bz2;*.xz;*.cab|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK || dlg.FileNames.Length == 0) return;

        int ok = 0, fail = 0;
        SetBusy(true, $"Đang chuyển đổi hàng loạt ({dlg.FileNames.Length} tệp)...");
        try
        {
            _cts = new CancellationTokenSource();
            for (int i = 0; i < dlg.FileNames.Length; i++)
            {
                _cts.Token.ThrowIfCancellationRequested();
                var arch = dlg.FileNames[i];
                var out7z = Path.Combine(Path.GetDirectoryName(arch) ?? "", Path.GetFileNameWithoutExtension(arch) + ".7z");
                var tempDir = Path.Combine(_previewTempRoot, "bconv_" + Guid.NewGuid().ToString("N")[..6]);
                Directory.CreateDirectory(tempDir);
                SetProgress((int)((i + 1) * 100.0 / dlg.FileNames.Length), $"Chuyển đổi {i + 1}/{dlg.FileNames.Length}: {Path.GetFileName(arch)}");

                var extRes = await SevenZipEngine.RunAsync(["x", "-aoa", "-sccUTF-8", "-y", $"-o{tempDir}", arch],
                    cancellationToken: _cts.Token, lowPriority: _lowPriorityChk.Checked);
                if (!extRes.Success) { fail++; continue; }

                var compRes = await SevenZipEngine.RunAsync(
                    ["a", "-t7z", "-mx=7", "-m0=LZMA2", "-ms=on", "-mmt=on", "-sccUTF-8", "-y", out7z, Path.Combine(tempDir, "*")],
                    cancellationToken: _cts.Token, lowPriority: _lowPriorityChk.Checked);
                if (compRes.Success) ok++;
                else fail++;
            }
            _statusLabel.Text = $"Chuyển đổi hàng loạt xong: {ok} thành công, {fail} lỗi.";
            MessageBox.Show($"Hoàn tất đổi sang .7z!\n• Thành công: {ok}\n• Lỗi: {fail}",
                "Đổi hàng loạt sang .7z", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = "Đã hủy chuyển đổi hàng loạt.";
        }
        finally
        {
            SetBusy(false);
        }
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

        typeof(DataGridView)
            .GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(grid, true);

        var selectionBg = Color.FromArgb(30, 52, 88);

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
            SelectionBackColor = selectionBg,
            SelectionForeColor = Color.White,
            Padding = new Padding(6, 0, 6, 0)
        };
        grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(20, 23, 30),
            ForeColor = TextPrimary,
            SelectionBackColor = selectionBg,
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
            UseMnemonic = false,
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
