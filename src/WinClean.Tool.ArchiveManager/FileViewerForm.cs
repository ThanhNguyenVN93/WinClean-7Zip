using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace WinClean.Tool.ArchiveManager;

public sealed class FileViewerForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(16, 18, 24);
    private static readonly Color BgCard = Color.FromArgb(26, 30, 40);
    private static readonly Color BgInput = Color.FromArgb(20, 23, 31);
    private static readonly Color BorderSubtle = Color.FromArgb(48, 56, 74);
    private static readonly Color Accent = Color.FromArgb(59, 130, 246);
    private static readonly Color Green = Color.FromArgb(16, 185, 129);
    private static readonly Color BtnNeutral = Color.FromArgb(51, 59, 77);
    private static readonly Color TextPrimary = Color.FromArgb(243, 244, 246);
    private static readonly Color TextSecondary = Color.FromArgb(156, 163, 175);

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".ico"
    };

    private const int MaxTextBytes = 4 * 1024 * 1024;
    private const int MaxHexBytes = 256 * 1024;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    private readonly string _filePath;
    private readonly string _entryPath;
    private readonly ComboBox _modeBox;
    private readonly ComboBox _encodingBox;
    private readonly CheckBox _wrapChk;
    private readonly TextBox _searchBox;
    private readonly RichTextBox _textBox;
    private readonly PictureBox _pictureBox;
    private readonly DataGridView _csvGrid;
    private readonly Label _infoLabel;
    private string _sha256Text = "";
    private int _lastSearchIndex;

    public FileViewerForm(string filePath, string entryPath)
    {
        _filePath = filePath;
        _entryPath = entryPath;

        var fileName = Path.GetFileName(entryPath);
        var fi = new FileInfo(filePath);
        Text = $"Xem tệp: {fileName} — WinClean 7-Zip";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Size = new Size(920, 640);
        MinimumSize = new Size(680, 440);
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

        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = BgCard,
            Padding = new Padding(10, 8, 10, 8)
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = BgCard,
            WrapContents = false
        };

        _modeBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = BgInput,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Width = 96,
            Margin = new Padding(0, 1, 8, 0)
        };
        var ext = Path.GetExtension(filePath);
        bool isImg = ImageExtensions.Contains(ext);
        bool isCsv = ext.Equals(".csv", StringComparison.OrdinalIgnoreCase) || ext.Equals(".tsv", StringComparison.OrdinalIgnoreCase);
        if (isImg)
            _modeBox.Items.AddRange(["Ảnh", "Text", "Hex"]);
        else if (isCsv)
            _modeBox.Items.AddRange(["Bảng CSV", "Text", "Hex"]);
        else
            _modeBox.Items.AddRange(["Text", "Hex"]);

        _encodingBox = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = BgInput,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Width = 115,
            Margin = new Padding(0, 1, 8, 0)
        };
        _encodingBox.Items.AddRange(["UTF-8", "UTF-16 LE", "ANSI / Default"]);
        _encodingBox.SelectedIndex = 0;

        _wrapChk = new CheckBox
        {
            Text = "Xuống dòng",
            Checked = false,
            AutoSize = true,
            ForeColor = TextPrimary,
            Margin = new Padding(2, 5, 10, 0)
        };

        _searchBox = new TextBox
        {
            BackColor = BgInput,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            Width = 165,
            PlaceholderText = "Tìm trong tệp (Ctrl+F)...",
            Margin = new Padding(0, 2, 6, 0)
        };
        var findBtn = MakeButton("Tìm tiếp", BtnNeutral, 74, 26);
        var openExtBtn = MakeButton("Mở bằng App mặc định", Accent, 152, 26);
        var saveBtn = MakeButton("Lưu ra ngoài...", Green, 108, 26);

        flow.Controls.AddRange([_modeBox, _encodingBox, _wrapChk, _searchBox, findBtn, openExtBtn, saveBtn]);
        topBar.Controls.Add(flow);

        var bottomBar = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            BackColor = BgCard,
            Padding = new Padding(12, 0, 12, 0)
        };
        _infoLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = TextSecondary,
            Font = new Font("Segoe UI", 8.5f),
            TextAlign = ContentAlignment.MiddleLeft,
            Text = $"{entryPath}  •  {fi.Length:N0} bytes"
        };
        bottomBar.Controls.Add(_infoLabel);

        var contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = BorderSubtle,
            Padding = new Padding(1)
        };

        _textBox = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            WordWrap = false,
            BackColor = BgInput,
            ForeColor = Color.FromArgb(229, 231, 235),
            BorderStyle = BorderStyle.None,
            Font = new Font("Consolas", 10f),
            DetectUrls = false
        };

        _pictureBox = new PictureBox
        {
            Dock = DockStyle.Fill,
            BackColor = BgDark,
            SizeMode = PictureBoxSizeMode.Zoom,
            Visible = false
        };

        _csvGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            Visible = false,
            BackgroundColor = BgDark,
            GridColor = BorderSubtle,
            BorderStyle = BorderStyle.None,
            EnableHeadersVisualStyles = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells
        };
        _csvGrid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgCard,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold)
        };
        _csvGrid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = BgDark,
            ForeColor = TextPrimary,
            SelectionBackColor = Color.FromArgb(30, 52, 88),
            SelectionForeColor = Color.White
        };

        contentHost.Controls.Add(_textBox);
        contentHost.Controls.Add(_pictureBox);
        contentHost.Controls.Add(_csvGrid);

        Controls.Add(contentHost);
        Controls.Add(bottomBar);
        Controls.Add(topBar);

        _modeBox.SelectedIndexChanged += (_, _) => RenderContent();
        _encodingBox.SelectedIndexChanged += (_, _) => RenderContent();
        _wrapChk.CheckedChanged += (_, _) => _textBox.WordWrap = _wrapChk.Checked;
        findBtn.Click += (_, _) => FindNext();
        _searchBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                FindNext();
            }
        };
        openExtBtn.Click += (_, _) => OpenWithDefaultApp();
        saveBtn.Click += (_, _) => SaveCopyToDisk();

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
            }
            else if (e.Control && e.KeyCode == Keys.F)
            {
                _searchBox.Focus();
                _searchBox.SelectAll();
                e.Handled = true;
            }
        };

        // Pick best initial mode
        if (isImg)
            _modeBox.SelectedItem = "Ảnh";
        else if (isCsv)
            _modeBox.SelectedItem = "Bảng CSV";
        else if (LooksLikeBinary(filePath))
            _modeBox.SelectedItem = "Hex";
        else
            _modeBox.SelectedItem = "Text";

        _ = ComputeSha256Async();
    }

    private async Task ComputeSha256Async()
    {
        try
        {
            var hash = await Task.Run(() =>
            {
                using var fs = File.OpenRead(_filePath);
                return Convert.ToHexString(SHA256.HashData(fs));
            });
            _sha256Text = hash;
            if (!IsDisposed)
                BeginInvoke(() =>
                {
                    if (!_infoLabel.Text.Contains("SHA256:", StringComparison.Ordinal))
                        _infoLabel.Text += $"  •  SHA256: {hash}";
                });
        }
        catch { }
    }

    private void RenderContent()
    {
        var mode = _modeBox.SelectedItem?.ToString() ?? "Text";
        bool isTextMode = mode == "Text";
        _encodingBox.Enabled = isTextMode || mode == "Bảng CSV";
        _wrapChk.Enabled = isTextMode;
        _searchBox.Enabled = mode is "Text" or "Hex";

        if (mode == "Bảng CSV")
        {
            _textBox.Visible = false;
            _pictureBox.Visible = false;
            _csvGrid.Visible = true;
            RenderCsvGrid();
            return;
        }

        _csvGrid.Visible = false;

        if (mode == "Ảnh")
        {
            _textBox.Visible = false;
            _pictureBox.Visible = true;
            try
            {
                _pictureBox.Image?.Dispose();
                var bytes = File.ReadAllBytes(_filePath);
                using var ms = new MemoryStream(bytes);
                using var tempImg = Image.FromStream(ms);
                _pictureBox.Image = new Bitmap(tempImg);
                _infoLabel.Text = $"{_entryPath}  •  {_pictureBox.Image.Width}x{_pictureBox.Image.Height} px  •  {bytes.Length:N0} bytes"
                    + (string.IsNullOrEmpty(_sha256Text) ? "" : $"  •  SHA256: {_sha256Text}");
            }
            catch (Exception ex)
            {
                _pictureBox.Visible = false;
                _textBox.Visible = true;
                _textBox.Text = $"Không thể hiển thị ảnh: {ex.Message}";
            }
            return;
        }

        _pictureBox.Visible = false;
        _textBox.Visible = true;
        _lastSearchIndex = 0;

        try
        {
            var fi = new FileInfo(_filePath);
            if (mode == "Hex")
            {
                int toRead = (int)Math.Min(fi.Length, MaxHexBytes);
                var buf = new byte[toRead];
                using (var fs = File.OpenRead(_filePath))
                {
                    int read = 0;
                    while (read < toRead)
                    {
                        int n = fs.Read(buf, read, toRead - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    toRead = read;
                }

                _textBox.Text = FormatHexDump(buf, toRead);
                _infoLabel.Text = fi.Length > MaxHexBytes
                    ? $"{_entryPath}  •  Hiển thị {MaxHexBytes:N0} / {fi.Length:N0} bytes đầu (Hex)"
                    : $"{_entryPath}  •  {fi.Length:N0} bytes (Hex)";
            }
            else
            {
                Encoding enc = _encodingBox.SelectedIndex switch
                {
                    1 => Encoding.Unicode,
                    2 => Encoding.Default,
                    _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
                };

                int toRead = (int)Math.Min(fi.Length, MaxTextBytes);
                var buf = new byte[toRead];
                using (var fs = File.OpenRead(_filePath))
                {
                    int read = 0;
                    while (read < toRead)
                    {
                        int n = fs.Read(buf, read, toRead - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    toRead = read;
                }

                var rawText = enc.GetString(buf, 0, toRead);
                var ext = Path.GetExtension(_filePath);
                if (fi.Length <= MaxTextBytes)
                    rawText = TryFormatStructuredText(rawText, ext);

                _textBox.Text = rawText;
                _infoLabel.Text = (fi.Length > MaxTextBytes
                    ? $"{_entryPath}  •  Hiển thị {MaxTextBytes / (1024 * 1024)} MB đầu / {fi.Length:N0} bytes"
                    : $"{_entryPath}  •  {fi.Length:N0} bytes  •  {_encodingBox.SelectedItem}")
                    + (string.IsNullOrEmpty(_sha256Text) ? "" : $"  •  SHA256: {_sha256Text}");
            }
        }
        catch (Exception ex)
        {
            _textBox.Text = $"Lỗi đọc tệp: {ex.Message}";
        }
    }

    private static string TryFormatStructuredText(string text, string ext)
    {
        try
        {
            if (ext.Equals(".json", StringComparison.OrdinalIgnoreCase))
            {
                using var doc = JsonDocument.Parse(text);
                return JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true });
            }
            if (ext.Equals(".xml", StringComparison.OrdinalIgnoreCase) || ext.Equals(".config", StringComparison.OrdinalIgnoreCase))
            {
                var xdoc = XDocument.Parse(text);
                return xdoc.ToString();
            }
        }
        catch { }
        return text;
    }

    private void RenderCsvGrid()
    {
        _csvGrid.SuspendLayout();
        _csvGrid.Rows.Clear();
        _csvGrid.Columns.Clear();
        try
        {
            Encoding enc = _encodingBox.SelectedIndex switch
            {
                1 => Encoding.Unicode,
                2 => Encoding.Default,
                _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
            };
            char sep = Path.GetExtension(_filePath).Equals(".tsv", StringComparison.OrdinalIgnoreCase) ? '\t' : ',';
            var lines = File.ReadLines(_filePath, enc).Take(5000).ToList();
            if (lines.Count == 0) return;

            var headers = ParseCsvLine(lines[0], sep);
            for (int c = 0; c < headers.Count; c++)
                _csvGrid.Columns.Add($"c{c}", string.IsNullOrWhiteSpace(headers[c]) ? $"Col {c + 1}" : headers[c]);

            for (int r = 1; r < lines.Count; r++)
            {
                var cells = ParseCsvLine(lines[r], sep);
                while (cells.Count < headers.Count) cells.Add("");
                _csvGrid.Rows.Add(cells.Take(headers.Count).ToArray<object>());
            }
            _infoLabel.Text = $"{_entryPath}  •  {lines.Count - 1} dòng CSV"
                + (string.IsNullOrEmpty(_sha256Text) ? "" : $"  •  SHA256: {_sha256Text}");
        }
        catch (Exception ex)
        {
            _csvGrid.Visible = false;
            _textBox.Visible = true;
            _textBox.Text = $"Lỗi đọc CSV: {ex.Message}";
        }
        finally
        {
            _csvGrid.ResumeLayout();
        }
    }

    private static List<string> ParseCsvLine(string line, char sep)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == sep && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(ch);
            }
        }
        result.Add(sb.ToString());
        return result;
    }

    private void FindNext()
    {
        var query = _searchBox.Text;
        if (string.IsNullOrEmpty(query) || !_textBox.Visible || _textBox.TextLength == 0)
            return;

        int idx = _textBox.Find(query, _lastSearchIndex, RichTextBoxFinds.None);
        if (idx < 0 && _lastSearchIndex > 0)
            idx = _textBox.Find(query, 0, RichTextBoxFinds.None);

        if (idx >= 0)
        {
            _textBox.Select(idx, query.Length);
            _textBox.ScrollToCaret();
            _lastSearchIndex = idx + query.Length;
        }
        else
        {
            MessageBox.Show($"Không tìm thấy \"{query}\".", "Tìm kiếm", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void OpenWithDefaultApp()
    {
        try
        {
            Process.Start(new ProcessStartInfo(_filePath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể mở tệp bằng ứng dụng mặc định:\n{ex.Message}",
                "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SaveCopyToDisk()
    {
        using var dlg = new SaveFileDialog
        {
            FileName = Path.GetFileName(_entryPath),
            Filter = "All files (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            File.Copy(_filePath, dlg.FileName, overwrite: true);
            MessageBox.Show($"Đã lưu tệp tới:\n{dlg.FileName}", "WinClean 7-Zip", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private static bool LooksLikeBinary(string path)
    {
        try
        {
            var buf = new byte[8192];
            using var fs = File.OpenRead(path);
            int n = fs.Read(buf, 0, buf.Length);
            if (n == 0) return false;
            // UTF-16 BOM check
            if (n >= 2 && ((buf[0] == 0xFF && buf[1] == 0xFE) || (buf[0] == 0xFE && buf[1] == 0xFF)))
                return false;
            for (int i = 0; i < n; i++)
            {
                if (buf[i] == 0) return true;
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    private static string FormatHexDump(byte[] data, int length)
    {
        var sb = new StringBuilder(length * 4);
        for (int offset = 0; offset < length; offset += 16)
        {
            sb.Append(offset.ToString("X8")).Append("  ");
            int lineLen = Math.Min(16, length - offset);
            for (int i = 0; i < 16; i++)
            {
                if (i < lineLen)
                    sb.Append(data[offset + i].ToString("X2")).Append(' ');
                else
                    sb.Append("   ");
                if (i == 7) sb.Append(' ');
            }
            sb.Append(" |");
            for (int i = 0; i < lineLen; i++)
            {
                byte b = data[offset + i];
                sb.Append(b is >= 32 and <= 126 ? (char)b : '.');
            }
            sb.AppendLine("|");
        }
        return sb.ToString();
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
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 1, 6, 0)
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _pictureBox.Image?.Dispose();
        base.Dispose(disposing);
    }
}
