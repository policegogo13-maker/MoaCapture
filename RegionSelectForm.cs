using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace MoaCapture;

public enum SelectMode { Region, Window }

/// <summary>정지된 화면 위에서 영역/창을 고르는 전체화면 오버레이</summary>
internal class RegionSelectForm : Form
{
    private readonly Bitmap _screen;   // 원본 (오버레이 좌표 = 비트맵 좌표)
    private readonly Bitmap _dim;      // 어둡게 한 사본
    private readonly Rectangle _vs;
    private readonly SelectMode _mode;
    private readonly List<Rectangle> _windows;
    private readonly float _s;

    private Point _cursor = new(-1000, -1000);
    private Point _start;
    private bool _mouseDown, _dragging;
    private Rectangle _sel, _hoverWin;
    private readonly List<Rectangle> _lastDirty = new();

    private const int Mag = 8, MagSrc = 15;  // 돋보기: 15px → 8배

    public Rectangle Result { get; private set; }
    /// <summary>C 키로 찍은 색들</summary>
    public List<Color> PickedColors { get; } = new();
    public string CustomHint { get; set; }
    private string _flash;

    public RegionSelectForm(Bitmap screen, Rectangle virtualScreen, SelectMode mode, List<Rectangle> windowsScreenCoords)
    {
        _vs = virtualScreen;
        _mode = mode;
        _screen = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(_screen))
            g.DrawImage(screen, new Rectangle(0, 0, screen.Width, screen.Height), 0, 0, screen.Width, screen.Height, GraphicsUnit.Pixel);
        _dim = (Bitmap)_screen.Clone();
        using (var g = Graphics.FromImage(_dim))
        using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
            g.FillRectangle(b, 0, 0, _dim.Width, _dim.Height);

        var client = new Rectangle(Point.Empty, _vs.Size);
        _windows = windowsScreenCoords
            .Select(r => { r.Offset(-_vs.X, -_vs.Y); r.Intersect(client); return r; })
            .Where(r => r.Width > 2 && r.Height > 2).ToList();

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        Cursor = Cursors.Cross;
        Bounds = _vs;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        _s = DeviceDpi / 96f;
        Font = new Font("Malgun Gothic", 9f);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_DPICHANGED) { m.Result = IntPtr.Zero; return; } // 모니터 DPI 가 달라도 크기 유지
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds = _vs;
        Activate();
        Native.SetForegroundWindow(Handle);
        _cursor = PointToClient(Cursor.Position);
        UpdateHover();
        Invalidate();
    }

    private Rectangle Highlight => _dragging ? _sel : _hoverWin;

    private void UpdateHover()
    {
        _hoverWin = Rectangle.Empty;
        if (_mode != SelectMode.Window || _dragging) return;
        foreach (var r in _windows)
            if (r.Contains(_cursor)) { _hoverWin = r; break; }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            if (_dragging) { _dragging = false; _mouseDown = false; _sel = Rectangle.Empty; RefreshDirty(); }
            else Cancel();
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        _mouseDown = true;
        _start = e.Location;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        _cursor = e.Location;
        if (_mouseDown && !_dragging &&
            (Math.Abs(e.X - _start.X) > 3 || Math.Abs(e.Y - _start.Y) > 3))
            _dragging = true;
        if (_dragging)
            _sel = Rectangle.FromLTRB(Math.Min(_start.X, e.X), Math.Min(_start.Y, e.Y),
                                      Math.Max(_start.X, e.X) + 1, Math.Max(_start.Y, e.Y) + 1);
        UpdateHover();
        RefreshDirty();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || !_mouseDown) return;
        _mouseDown = false;
        if (_dragging)
        {
            _dragging = false;
            if (_sel.Width >= 2 && _sel.Height >= 2) { Finish(_sel); return; }
            _sel = Rectangle.Empty;
        }
        else if (_mode == SelectMode.Window && !_hoverWin.IsEmpty)
        {
            Finish(_hoverWin);
            return;
        }
        RefreshDirty();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { Cancel(); return; }
        if (e.KeyCode == Keys.Enter && !Highlight.IsEmpty) { Finish(Highlight); return; }
        if (e.KeyCode == Keys.C && _cursor.X >= 0 && _cursor.Y >= 0 && _cursor.X < _screen.Width && _cursor.Y < _screen.Height)
        {
            var px = _screen.GetPixel(_cursor.X, _cursor.Y);
            var c = Color.FromArgb(255, px.R, px.G, px.B);
            PickedColors.Add(c);
            string hex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            try { Clipboard.SetText(hex); } catch { }
            _flash = $"색 복사됨 {hex}  ·  팔레트에 추가 ({PickedColors.Count}개)";
            var ir = HintRect(); ir.Inflate((int)(200 * _s), 0); Invalidate(ir);
            return;
        }
        // 방향키로 커서 1px 이동 (정밀 선택)
        int dx = e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : 0;
        int dy = e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.Down ? 1 : 0;
        if (dx != 0 || dy != 0)
        {
            if (e.Shift) { dx *= 10; dy *= 10; }
            Cursor.Position = new Point(Cursor.Position.X + dx, Cursor.Position.Y + dy);
        }
        base.OnKeyDown(e);
    }

    private void Finish(Rectangle r)
    {
        Result = r;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void Cancel()
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }

    // ---------- 그리기 ----------

    private Rectangle MagnifierRect()
    {
        int size = MagSrc * Mag;
        int boxH = size + (int)(40 * _s);
        int x = _cursor.X + (int)(20 * _s), y = _cursor.Y + (int)(20 * _s);
        var scr = Screen.FromPoint(new Point(_cursor.X + _vs.X, _cursor.Y + _vs.Y)).Bounds;
        scr.Offset(-_vs.X, -_vs.Y);
        if (x + size > scr.Right) x = _cursor.X - (int)(20 * _s) - size;
        if (y + boxH > scr.Bottom) y = _cursor.Y - (int)(20 * _s) - boxH;
        return new Rectangle(x, y, size, boxH);
    }

    private Rectangle LabelRect(Rectangle hl)
    {
        var sz = TextRenderer.MeasureText(LabelText(hl), Font);
        int h = sz.Height + 6;
        int y = hl.Top - h - 4;
        if (y < 0) y = hl.Top + 4;
        return new Rectangle(hl.Left, y, sz.Width + 12, h);
    }

    private static string LabelText(Rectangle hl) => $"{hl.Width} × {hl.Height}";

    private List<Rectangle> ComputeDirty()
    {
        var list = new List<Rectangle>();
        var hl = Highlight;
        if (!hl.IsEmpty)
        {
            var r = hl; r.Inflate(4, 4); list.Add(r);
            var lr = LabelRect(hl); lr.Inflate(2, 2); list.Add(lr);
        }
        if (!_dragging && _mode == SelectMode.Region)
        {
            list.Add(new Rectangle(0, _cursor.Y - 1, Width, 3));
            list.Add(new Rectangle(_cursor.X - 1, 0, 3, Height));
        }
        var m = MagnifierRect(); m.Inflate(4, 4); list.Add(m);
        var hr = HintRect(); hr.Inflate((int)(200 * _s), 0); list.Add(hr);
        return list;
    }

    private void RefreshDirty()
    {
        var now = ComputeDirty();
        foreach (var r in _lastDirty) Invalidate(r);
        foreach (var r in now) Invalidate(r);
        _lastDirty.Clear();
        _lastDirty.AddRange(now);
    }

    private string HintText => _flash ?? CustomHint ?? (_mode == SelectMode.Window
        ? "창 위에서 클릭: 창 캡처   ·   드래그: 영역 지정   ·   C: 색 복사   ·   ESC: 취소"
        : "드래그해서 영역 지정   ·   방향키: 1px 이동   ·   C: 색 복사   ·   ESC: 취소");

    private Rectangle HintRect()
    {
        var scr = Screen.FromPoint(new Point(_cursor.X + _vs.X, _cursor.Y + _vs.Y)).Bounds;
        scr.Offset(-_vs.X, -_vs.Y);
        var sz = TextRenderer.MeasureText(HintText, Font);
        int w = sz.Width + (int)(28 * _s), h = sz.Height + (int)(14 * _s);
        return new Rectangle(scr.Left + (scr.Width - w) / 2, scr.Top + (int)(24 * _s), w, h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var clip = e.ClipRectangle;
        g.CompositingMode = CompositingMode.SourceCopy;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(_dim, clip, clip, GraphicsUnit.Pixel);

        var hl = Highlight;
        if (!hl.IsEmpty)
        {
            var r = Rectangle.Intersect(hl, clip);
            if (!r.IsEmpty) g.DrawImage(_screen, r, r, GraphicsUnit.Pixel);
        }
        g.CompositingMode = CompositingMode.SourceOver;
        g.PixelOffsetMode = PixelOffsetMode.Default;

        // 힌트
        var hr = HintRect();
        if (hr.IntersectsWith(clip) && !hr.Contains(_cursor))
        {
            using var hb = new SolidBrush(Color.FromArgb(200, 20, 20, 20));
            g.FillRectangle(hb, hr);
            TextRenderer.DrawText(g, HintText, Font, hr, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // 십자선
        if (!_dragging && _mode == SelectMode.Region)
        {
            using var cp = new Pen(Color.FromArgb(160, 0, 170, 255), 1);
            g.DrawLine(cp, 0, _cursor.Y, Width, _cursor.Y);
            g.DrawLine(cp, _cursor.X, 0, _cursor.X, Height);
        }

        if (!hl.IsEmpty)
        {
            using var bp = new Pen(Color.FromArgb(0, 150, 255), 2);
            g.DrawRectangle(bp, hl.X, hl.Y, hl.Width - 1, hl.Height - 1);
            var lr = LabelRect(hl);
            using var lb = new SolidBrush(Color.FromArgb(0, 120, 215));
            g.FillRectangle(lb, lr);
            TextRenderer.DrawText(g, LabelText(hl), Font, lr, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        DrawMagnifier(g);
    }

    private void DrawMagnifier(Graphics g)
    {
        if (_cursor.X < 0 || _cursor.Y < 0 || _cursor.X >= _screen.Width || _cursor.Y >= _screen.Height) return;
        var box = MagnifierRect();
        int size = MagSrc * Mag;
        var imgRect = new Rectangle(box.X, box.Y, size, size);
        var src = new Rectangle(_cursor.X - MagSrc / 2, _cursor.Y - MagSrc / 2, MagSrc, MagSrc);

        g.FillRectangle(Brushes.Black, box);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(_screen, imgRect, src, GraphicsUnit.Pixel);
        g.PixelOffsetMode = PixelOffsetMode.Default;

        int c = MagSrc / 2 * Mag;
        using (var p = new Pen(Color.FromArgb(150, 0, 170, 255), Mag))
        {
            g.DrawLine(p, box.X, box.Y + c + Mag / 2, box.X + size, box.Y + c + Mag / 2);
            g.DrawLine(p, box.X + c + Mag / 2, box.Y, box.X + c + Mag / 2, box.Y + size);
        }
        g.DrawRectangle(Pens.White, box.X + c, box.Y + c, Mag, Mag);
        g.DrawRectangle(Pens.White, box.X, box.Y, box.Width - 1, box.Height - 1);

        var px = _screen.GetPixel(_cursor.X, _cursor.Y);
        var screenPt = new Point(_cursor.X + _vs.X, _cursor.Y + _vs.Y);
        string t = $"X {screenPt.X}, Y {screenPt.Y}\nRGB({px.R},{px.G},{px.B})  #{px.R:X2}{px.G:X2}{px.B:X2}";
        var tr = new Rectangle(box.X + 4, box.Y + size + 2, box.Width - 8, box.Height - size - 4);
        TextRenderer.DrawText(g, t, Font, tr, Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _screen.Dispose(); _dim.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>지연 캡처 카운트다운 (포커스를 빼앗지 않아 열린 메뉴가 닫히지 않음)</summary>
internal class CountdownForm : Form
{
    private int _n;
    public CountdownForm(int n)
    {
        _n = n;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(30, 30, 30);
        Opacity = 0.85;
        float s = DeviceDpi / 96f;
        Size = new Size((int)(90 * s), (int)(90 * s));
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(wa.Right - Width - (int)(20 * s), wa.Bottom - Height - (int)(20 * s));
        Font = new Font("Malgun Gothic", 28f, FontStyle.Bold);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 /*NOACTIVATE*/ | 0x80 /*TOOLWINDOW*/ | 0x20 /*TRANSPARENT*/;
            return cp;
        }
    }

    public int Number { get => _n; set { _n = value; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        TextRenderer.DrawText(e.Graphics, _n.ToString(), Font, ClientRectangle, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
