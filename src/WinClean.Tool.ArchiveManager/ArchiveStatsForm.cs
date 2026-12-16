using System.Runtime.InteropServices;

namespace WinClean.Tool.ArchiveManager;

public sealed class ArchiveStatsForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(16, 18, 24);
    private static readonly Color BgCard = Color.FromArgb(26, 30, 40);
    private static readonly Color BgCardAlt = Color.FromArgb(33, 38, 50);
    private static readonly Color BorderSubtle = Color.FromArgb(48, 56, 74);
    private static readonly Color Accent = Color.FromArgb(59, 130, 246);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 246);
    private static readonly Color TextSecondary = Color.FromArgb(156, 163, 175);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public ArchiveStatsForm(string archiveName, List<ArchiveEntry> entries)
    {
        Text = $"Thống kê dung lượng: {archiveName} — WinClean 7-Zip";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Size = new Size(840, 560);
        MinimumSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);
        KeyPreview = true;

        HandleCreated += (_, _) =>
        {
            int dark = 1;
            _ = DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
        };
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };

        var files = entries.Where(e => !e.IsFolder).ToList();
        long totalSize = files.Sum(f => f.Size);
        long totalPacked = files.Sum(f => f.PackedSize);
        double overallRatio = totalSize > 0 ? totalPacked * 100.0 / totalSize : 0;

        var summaryLbl = new Label
        {
            Dock = DockStyle.Top,
            Height = 38,
            BackColor = BgCard,
            ForeColor = Accent,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Padding = new Padding(14, 0, 14, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            Text = $"Tổng tệp: {files.Count:N0}  •  Gốc: {FormatSize(totalSize)}  •  Đã nén: {FormatSize(totalPacked)}  •  Tỷ lệ nén: {overallRatio:F1}%"
        };

        var tabs = new TabControl { Dock = DockStyle.Fill };

        // Tab 1: By Extension
        var extPage = new TabPage("Theo loại tệp (Extension)") { BackColor = BgDark };
        var extGrid = MakeStatsGrid();
        extGrid.Columns.Add("colExt", "Đuôi tệp");
        extGrid.Columns.Add("colCount", "Số lượng");
        extGrid.Columns.Add("colSize", "Dung lượng gốc");
        extGrid.Columns.Add("colPacked", "Đã nén");
        extGrid.Columns.Add("colPct", "Chiếm %");
        extGrid.Columns[0].FillWeight = 22;
        extGrid.Columns[1].FillWeight = 14;
        extGrid.Columns[2].FillWeight = 24;
        extGrid.Columns[3].FillWeight = 22;
        extGrid.Columns[4].FillWeight = 18;

        var byExt = files
            .GroupBy(f =>
            {
                var ext = Path.GetExtension(f.Path);
                return string.IsNullOrEmpty(ext) ? "(Không có đuôi)" : ext.ToLowerInvariant();
            })
            .Select(g => new
            {
                Ext = g.Key,
                Count = g.Count(),
                Size = g.Sum(x => x.Size),
                Packed = g.Sum(x => x.PackedSize)
            })
            .OrderByDescending(x => x.Size);

        foreach (var item in byExt)
        {
            double pct = totalSize > 0 ? item.Size * 100.0 / totalSize : 0;
            extGrid.Rows.Add(item.Ext, item.Count.ToString("N0"), FormatSize(item.Size), FormatSize(item.Packed), $"{pct:F1}%");
        }
        extPage.Controls.Add(extGrid);

        // Tab 2: By Top-level Folder
        var dirPage = new TabPage("Theo thư mục gốc") { BackColor = BgDark };
        var dirGrid = MakeStatsGrid();
        dirGrid.Columns.Add("colDir", "Thư mục");
        dirGrid.Columns.Add("colCount", "Số tệp");
        dirGrid.Columns.Add("colSize", "Dung lượng gốc");
        dirGrid.Columns.Add("colPacked", "Đã nén");
        dirGrid.Columns.Add("colPct", "Chiếm %");
        dirGrid.Columns[0].FillWeight = 34;
        dirGrid.Columns[1].FillWeight = 12;
        dirGrid.Columns[2].FillWeight = 20;
        dirGrid.Columns[3].FillWeight = 20;
        dirGrid.Columns[4].FillWeight = 14;

        var byDir = files
            .GroupBy(f =>
            {
                var norm = f.Path.Replace('/', '\\').Trim('\\');
                int slash = norm.IndexOf('\\');
                return slash >= 0 ? norm[..slash] : "(Thư mục gốc)";
            })
            .Select(g => new
            {
                Dir = g.Key,
                Count = g.Count(),
                Size = g.Sum(x => x.Size),
                Packed = g.Sum(x => x.PackedSize)
            })
            .OrderByDescending(x => x.Size);

        foreach (var item in byDir)
        {
            double pct = totalSize > 0 ? item.Size * 100.0 / totalSize : 0;
            dirGrid.Rows.Add(item.Dir, item.Count.ToString("N0"), FormatSize(item.Size), FormatSize(item.Packed), $"{pct:F1}%");
        }
        dirPage.Controls.Add(dirGrid);

        // Tab 3: Top 50 Largest Files
        var topPage = new TabPage("Top tệp nặng nhất") { BackColor = BgDark };
        var topGrid = MakeStatsGrid();
        topGrid.Columns.Add("colPath", "Đường dẫn tệp");
        topGrid.Columns.Add("colSize", "Kích thước gốc");
        topGrid.Columns.Add("colPacked", "Đã nén");
        topGrid.Columns.Add("colPct", "Chiếm %");
        topGrid.Columns[0].FillWeight = 50;
        topGrid.Columns[1].FillWeight = 18;
        topGrid.Columns[2].FillWeight = 18;
        topGrid.Columns[3].FillWeight = 14;

        foreach (var f in files.OrderByDescending(x => x.Size).Take(50))
        {
            double pct = totalSize > 0 ? f.Size * 100.0 / totalSize : 0;
            topGrid.Rows.Add(f.Path, FormatSize(f.Size), FormatSize(f.PackedSize), $"{pct:F1}%");
        }
        topPage.Controls.Add(topGrid);

        tabs.TabPages.AddRange([extPage, dirPage, topPage]);

        Controls.Add(tabs);
        Controls.Add(summaryLbl);
    }

    private static DataGridView MakeStatsGrid()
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
            ColumnHeadersHeight = 30,
            RowTemplate = { Height = 26 }
        };
        typeof(DataGridView)
            .GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(grid, true);

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgCardAlt,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            SelectionBackColor = BgCardAlt,
            SelectionForeColor = TextPrimary
        };
        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgDark,
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(30, 52, 88),
            SelectionForeColor = Color.White
        };
        return grid;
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
