using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace MoaCapture;

/// <summary>여러 장을 격자로 한 장에 합치기</summary>
internal class MergeForm : Form
{
    private readonly List<HistoryEntry> _items;
    private readonly NumericUpDown _cols = new() { Minimum = 1, Maximum = 10, Width = 70 };
    private readonly NumericUpDown _cellW = new() { Minimum = 200, Maximum = 4000, Increment = 100, Width = 90 };
    private readonly NumericUpDown _gap = new() { Minimum = 0, Maximum = 200, Width = 70 };
    private readonly ComboBox _bg = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
    private readonly ComboBox _order = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
    private readonly ComboBox _caption = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly CheckBox _sameH = new() { Text = "한 줄의 높이를 맞추기 (사진 정리에 좋음)", AutoSize = true };

    public MergeForm(List<HistoryEntry> items)
    {
        _items = items;
        Text = $"{items.Count}장 합치기";
        Font = new Font("Malgun Gothic", 9f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ShowInTaskbar = false;

        _cols.Value = Math.Max(1, Math.Min(10, (int)Math.Ceiling(Math.Sqrt(items.Count))));
        _cellW.Value = 800;
        _gap.Value = 16;
        _bg.Items.AddRange(new object[] { "흰색", "검정", "연회색" });
        _bg.SelectedIndex = 0;
        _order.Items.AddRange(new object[] { "오래된 것부터", "최근 것부터" });
        _order.SelectedIndex = 0;
        _caption.Items.AddRange(new object[] { "없음", "메모", "날짜·시간", "메모 (없으면 날짜·시간)", "번호 (1, 2, 3…)" });
        _caption.SelectedIndex = 0;

        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Padding = new Padding(14) };
        void Row(string label, Control c)
        {
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 12, 3) });
            t.Controls.Add(c);
        }
        Row("열 개수", _cols);
        Row("한 칸 너비 (px)", _cellW);
        Row("간격 (px)", _gap);
        Row("배경", _bg);
        Row("순서", _order);
        Row("설명 글", _caption);
        t.Controls.Add(_sameH);
        t.SetColumnSpan(_sameH, 2);
        var ok = new Button { Text = "합치기", DialogResult = DialogResult.OK, Width = 90 };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Width = 90 };
        var b = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        b.Controls.Add(cancel);
        b.Controls.Add(ok);
        t.Controls.Add(b);
        t.SetColumnSpan(b, 2);
        Controls.Add(t);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    public Bitmap BuildImage()
    {
        var items = _order.SelectedIndex == 0
            ? _items.OrderBy(e => e.CreatedAt).ToList()
            : _items.OrderByDescending(e => e.CreatedAt).ToList();
        int cols = (int)_cols.Value, cellW = (int)_cellW.Value, gap = (int)_gap.Value;
        var bgColor = _bg.SelectedIndex switch { 1 => Color.Black, 2 => Color.FromArgb(240, 240, 240), _ => Color.White };
        var textColor = _bg.SelectedIndex == 1 ? Color.White : Color.FromArgb(40, 40, 40);
        int capMode = _caption.SelectedIndex;
        float fontPx = Math.Max(13f, Math.Min(36f, cellW / 32f));
        using var font = new Font("Malgun Gothic", fontPx, FontStyle.Regular, GraphicsUnit.Pixel);
        int capH = capMode == 0 ? 0 : (int)(fontPx * 1.9f);
        var ko = new CultureInfo("ko-KR");

        var bmps = items.Select(e => HistoryStore.LoadBitmap(e.FullPath)).ToList();
        try
        {
            // 각 칸의 크기 계산
            var sizes = new List<Size>();
            for (int i = 0; i < bmps.Count; i++)
            {
                var bm = bmps[i];
                if (bm == null) { sizes.Add(new Size(cellW, cellW / 2)); continue; }
                float s = (float)cellW / bm.Width;
                sizes.Add(new Size(cellW, Math.Max(1, (int)(bm.Height * s))));
            }
            int rows = (int)Math.Ceiling(bmps.Count / (double)cols);
            var rowH = new int[rows];
            for (int i = 0; i < bmps.Count; i++) rowH[i / cols] = Math.Max(rowH[i / cols], sizes[i].Height);

            if (_sameH.Checked)
            {
                // 한 줄 안에서 같은 높이로 (너비는 비율대로) 맞추고, 줄 전체를 칸 너비 × 열 수에 맞춤
                int rowWidth = cols * cellW + (cols - 1) * gap;
                for (int r = 0; r < rows; r++)
                {
                    var idx = Enumerable.Range(r * cols, Math.Min(cols, bmps.Count - r * cols)).ToList();
                    double sumRatio = idx.Sum(i => bmps[i] == null ? 2.0 : (double)bmps[i].Width / bmps[i].Height);
                    int h = (int)((rowWidth - (idx.Count - 1) * gap) / sumRatio);
                    if (idx.Count < cols && r > 0) h = Math.Min(h, rowH[r - 1]); // 마지막 줄이 너무 커지지 않게
                    foreach (var i in idx)
                    {
                        double ratio = bmps[i] == null ? 2.0 : (double)bmps[i].Width / bmps[i].Height;
                        sizes[i] = new Size(Math.Max(1, (int)(h * ratio)), h);
                    }
                    rowH[r] = h;
                }
            }

            int width = cols * cellW + (cols + 1) * gap;
            int height = rowH.Sum() + rows * capH + (rows + 1) * gap;
            var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(result);
            g.Clear(bgColor);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            int y = gap;
            for (int r = 0; r < rows; r++)
            {
                int x = gap;
                for (int c = 0; c < cols; c++)
                {
                    int i = r * cols + c;
                    if (i >= bmps.Count) break;
                    var sz = sizes[i];
                    var dest = new Rectangle(x, y, sz.Width, sz.Height);
                    if (bmps[i] != null)
                        g.DrawImage(bmps[i], dest, 0, 0, bmps[i].Width, bmps[i].Height, GraphicsUnit.Pixel);
                    if (capMode != 0)
                    {
                        var e = items[i];
                        string time = e.CreatedAt.ToString("yyyy.M.d tt h:mm", ko);
                        string cap = capMode switch
                        {
                            1 => e.Memo,
                            2 => time,
                            3 => string.IsNullOrWhiteSpace(e.Memo) ? time : e.Memo,
                            _ => (i + 1).ToString()
                        };
                        var capRect = new Rectangle(x, y + rowH[r], sz.Width, capH);
                        TextRenderer.DrawText(g, cap ?? "", font, capRect, textColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    }
                    x += sz.Width + gap;
                }
                y += rowH[r] + capH + gap;
            }
            return result;
        }
        finally
        {
            foreach (var b in bmps) b?.Dispose();
        }
    }
}

/// <summary>프로젝트 목록 관리 (추가 · 이름 바꾸기 · 삭제)</summary>
internal class ProjectManagerForm : Form
{
    private readonly ListBox _list = new() { Width = 260, Height = 220, IntegralHeight = false };
    private readonly AppSettings _settings;
    private readonly HistoryStore _store;
    public bool Changed { get; private set; }

    public ProjectManagerForm(AppSettings settings, HistoryStore store)
    {
        _settings = settings;
        _store = store;
        Text = "프로젝트 관리";
        Font = new Font("Malgun Gothic", 9f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ShowInTaskbar = false;

        var add = new Button { Text = "추가…", Width = 110 };
        var ren = new Button { Text = "이름 바꾸기…", Width = 110 };
        var del = new Button { Text = "목록에서 삭제", Width = 110 };
        var close = new Button { Text = "닫기", Width = 110, DialogResult = DialogResult.OK };
        var side = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
        side.Controls.AddRange(new Control[] { add, ren, del, new Label { Height = 20 }, close });
        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Padding = new Padding(12) };
        t.Controls.Add(_list);
        t.Controls.Add(side);
        var note = new Label
        {
            Text = "캡처할 때 위쪽 [프로젝트]에서 고른 이름이 붙습니다.\n목록에서 삭제해도 캡처 파일은 지워지지 않습니다.",
            AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 8, 3, 3)
        };
        t.Controls.Add(note);
        t.SetColumnSpan(note, 2);
        Controls.Add(t);
        AcceptButton = close;
        CancelButton = close;

        Reload();
        add.Click += (_, _) =>
        {
            var name = Prompt.Show(this, "프로젝트 추가", "프로젝트 이름 (예: ○○근린공원 설계공모)", "")?.Trim();
            if (string.IsNullOrEmpty(name) || _settings.Projects.Contains(name)) return;
            _settings.Projects.Add(name);
            Changed = true;
            Reload(name);
        };
        ren.Click += (_, _) =>
        {
            if (_list.SelectedItem is not string old) return;
            var name = Prompt.Show(this, "이름 바꾸기", "새 이름 (이 프로젝트의 캡처들도 함께 바뀝니다)", old)?.Trim();
            if (string.IsNullOrEmpty(name) || name == old || _settings.Projects.Contains(name)) return;
            _settings.Projects[_settings.Projects.IndexOf(old)] = name;
            foreach (var e in _store.Entries.Where(e => e.Project == old)) e.Project = name;
            if (_settings.CurrentProject == old) _settings.CurrentProject = name;
            _store.Save();
            Changed = true;
            Reload(name);
        };
        del.Click += (_, _) =>
        {
            if (_list.SelectedItem is not string name) return;
            int n = _store.Entries.Count(e => e.Project == name);
            var ans = n == 0 ? DialogResult.No : MessageBox.Show(this,
                $"'{name}' 프로젝트가 붙은 캡처가 {n}개 있습니다.\n캡처에서도 프로젝트 이름을 지울까요?\n(아니요: 캡처에는 이름을 남겨 둠)",
                Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (ans == DialogResult.Cancel) return;
            if (ans == DialogResult.Yes)
            {
                foreach (var e in _store.Entries.Where(e => e.Project == name)) e.Project = "";
                _store.Save();
            }
            _settings.Projects.Remove(name);
            if (_settings.CurrentProject == name) _settings.CurrentProject = "";
            Changed = true;
            Reload();
        };
    }

    private void Reload(string select = null)
    {
        _list.Items.Clear();
        foreach (var p in _settings.Projects) _list.Items.Add(p);
        if (select != null) _list.SelectedItem = select;
    }
}
