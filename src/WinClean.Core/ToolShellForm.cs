namespace WinClean.Core;

public class ToolShellForm : Form
{
    public static readonly Color BgDark = Color.FromArgb(18, 20, 26);
    public static readonly Color BgCard = Color.FromArgb(30, 34, 44);
    public static readonly Color Accent = Color.FromArgb(59, 130, 246);
    public static readonly Color TextPrimary = Color.FromArgb(243, 244, 246);
    public static readonly Color TextSecondary = Color.FromArgb(156, 163, 175);

    protected readonly Panel TopBar;
    protected readonly Label StatusLabel;
    protected readonly ListView MainList;

    public ToolShellForm(string title, string subtitle)
    {
        Text = $"WinClean - {title}";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Size = new Size(920, 580);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);

        TopBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 58,
            BackColor = BgCard,
            Padding = new Padding(14, 10, 14, 10)
        };

        var titleLbl = new Label
        {
            Text = title,
            Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
            ForeColor = TextPrimary,
            Location = new Point(14, 8),
            AutoSize = true
        };

        var subLbl = new Label
        {
            Text = subtitle,
            Font = new Font("Segoe UI", 8.5f),
            ForeColor = TextSecondary,
            Location = new Point(14, 32),
            AutoSize = true
        };

        TopBar.Controls.Add(titleLbl);
        TopBar.Controls.Add(subLbl);

        var bottomBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 32,
            BackColor = BgCard,
            Padding = new Padding(14, 6, 14, 6)
        };

        StatusLabel = new Label
        {
            Text = "Ready",
            Dock = DockStyle.Fill,
            ForeColor = TextSecondary,
            TextAlign = ContentAlignment.MiddleLeft
        };
        bottomBar.Controls.Add(StatusLabel);

        MainList = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            BackColor = BgDark,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.None
        };
        MainList.SizeChanged += (_, _) =>
        {
            if (MainList.Columns.Count > 0)
            {
                int used = 24;
                for (int i = 0; i < MainList.Columns.Count - 1; i++)
                    used += MainList.Columns[i].Width;
                MainList.Columns[^1].Width = Math.Max(150, MainList.ClientSize.Width - used);
            }
        };

        int sortCol = -1;
        bool sortAsc = true;
        MainList.ColumnClick += (_, e) =>
        {
            if (e.Column == sortCol) sortAsc = !sortAsc;
            else { sortCol = e.Column; sortAsc = true; }
            MainList.ListViewItemSorter = new ColumnComparer(sortCol, sortAsc);
            MainList.Sort();
        };

        Controls.Add(MainList);
        Controls.Add(bottomBar);
        Controls.Add(TopBar);
    }

    protected Button AddTopButton(string text, int x, Color? backColor = null)
    {
        var btn = new Button
        {
            Text = text,
            Location = new Point(x, 14),
            Size = new Size(110, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor ?? Accent,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        btn.FlatAppearance.BorderSize = 0;
        TopBar.Controls.Add(btn);
        return btn;
    }

    protected static string FormatSize(long bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double val = bytes;
        int idx = 0;
        while (val >= 1024 && idx < units.Length - 1)
        {
            val /= 1024;
            idx++;
        }
        return $"{val:F2} {units[idx]}";
    }

    private sealed class ColumnComparer(int col, bool asc) : System.Collections.IComparer
    {
        public int Compare(object? x, object? y)
        {
            if (x is not ListViewItem a || y is not ListViewItem b) return 0;
            var sa = col < a.SubItems.Count ? a.SubItems[col].Text : "";
            var sb = col < b.SubItems.Count ? b.SubItems[col].Text : "";
            int res = string.Compare(sa, sb, StringComparison.OrdinalIgnoreCase);
            return asc ? res : -res;
        }
    }
}
