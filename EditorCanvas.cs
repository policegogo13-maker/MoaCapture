using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace MoaCapture;

public enum EditTool { Move, Pen, Highlighter, Rectangle, Ellipse, Arrow, Line, Text, Number, Mosaic, Crop,
    Callout, Eyedropper, Calibrate, Dimension, ScaleBar }

/// <summary>스크롤 가능한 영역 안에 캔버스를 가운데 배치</summary>
internal class CanvasHost : Panel
{
    public EditorCanvas Canvas { get; }
    public string HintText { get; set; } = "";

    public CanvasHost()
    {
        AutoScroll = true;
        BackColor = Theme.Canvas;
        DoubleBuffered = true;
        Canvas = new EditorCanvas { Location = new Point(12, 12) };
        Controls.Add(Canvas);
        Canvas.SizeChanged += (_, _) => { Recenter(); Invalidate(); };
        Canvas.LocationChanged += (_, _) => Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Recenter();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Canvas.Image != null && Canvas.Width > 0)
        {
            // 이미지 둘레의 부드러운 그림자
            var r = Canvas.Bounds;
            for (int i = 1; i <= 6; i++)
            {
                using var p = new Pen(Color.FromArgb(22 - i * 3, 40, 70, 110));
                e.Graphics.DrawRectangle(p, r.X - i, r.Y - i + 2, r.Width + i * 2 - 1, r.Height + i * 2 - 1);
            }
            return;
        }
        if (string.IsNullOrEmpty(HintText)) return;
        TextRenderer.DrawText(e.Graphics, HintText, Font, ClientRectangle, Theme.SubText,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    public void Recenter()
    {
        int m = 12;
        int x = Math.Max(m, (ClientSize.Width - Canvas.Width) / 2);
        int y = Math.Max(m, (ClientSize.Height - Canvas.Height) / 2);
        Canvas.Location = new Point(x + AutoScrollPosition.X, y + AutoScrollPosition.Y);
        AutoScrollMinSize = new Size(Canvas.Width + m * 2, Canvas.Height + m * 2);
    }

    /// <summary>창 크기에 맞춰 축소 (100% 초과 확대는 하지 않음)</summary>
    public void FitZoom()
    {
        if (Canvas.Image == null || ClientSize.Width < 80 || ClientSize.Height < 80) return;
        float zw = (ClientSize.Width - 30f) / Canvas.Image.Width;
        float zh = (ClientSize.Height - 30f) / Canvas.Image.Height;
        Canvas.Zoom = Math.Max(0.05f, Math.Min(1f, Math.Min(zw, zh)));
    }
}

internal class EditorCanvas : Control
{
    private Bitmap _image;
    private float _zoom = 1f;
    private readonly List<(Bitmap bmp, bool number)> _undo = new();
    private readonly List<(Bitmap bmp, bool number)> _redo = new();
    private const int MaxUndo = 30;

    private bool _down;
    private Point _p0, _p1;                 // 이미지 좌표
    private readonly List<Point> _path = new();
    private Point _panMouse, _panScroll;

    private TextBox _textBox;
    private Point _textPos;

    public EditTool Tool { get; set; } = EditTool.Pen;
    public Color DrawColor { get; set; } = Color.Red;
    public int LineWidth { get; set; } = 3;
    public float FontSize { get; set; } = 22;
    public int NextNumber { get; set; } = 1;
    public bool Modified { get; private set; }

    /// <summary>축척: 실제 1 단위당 픽셀 (0 = 미지정)</summary>
    public double PxPerUnit { get; set; }
    public string Unit { get; set; } = "m";

    /// <summary>축척 설정 선을 그었을 때 (선 길이 px)</summary>
    public event Action<double> CalibrateLineDrawn;
    public event Action<Color> ColorPicked;
    public event Action NeedCalibration;

    private Point? _calloutTarget;

    public event EventHandler ImageEdited;
    public event EventHandler ZoomChanged;

    public EditorCanvas()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Size = Size.Empty;
    }

    public Bitmap Image => _image;

    public float Zoom
    {
        get => _zoom;
        set
        {
            CommitText();
            _zoom = Math.Max(0.05f, Math.Min(8f, value));
            UpdateSize();
            Invalidate();
            ZoomChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;

    /// <summary>새 이미지를 표시 (소유권을 가져감)</summary>
    public void SetImage(Bitmap bmp)
    {
        CancelText();
        _image?.Dispose();
        ClearStack(_undo);
        ClearStack(_redo);
        _image = bmp;
        Modified = false;
        NextNumber = 1;
        UpdateSize();
        Invalidate();
    }

    public void MarkSaved() => Modified = false;

    private static void ClearStack(List<(Bitmap bmp, bool number)> s)
    {
        foreach (var x in s) x.bmp.Dispose();
        s.Clear();
    }

    private void UpdateSize()
    {
        Size = _image == null ? Size.Empty
            : new Size(Math.Max(1, (int)Math.Round(_image.Width * _zoom)), Math.Max(1, (int)Math.Round(_image.Height * _zoom)));
        (Parent as CanvasHost)?.Recenter();
    }

    private Point ToImage(Point p) => new((int)Math.Floor(p.X / _zoom), (int)Math.Floor(p.Y / _zoom));

    private static Rectangle Norm(Point a, Point b) =>
        Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    private void PushUndo(bool number = false)
    {
        _undo.Add(((Bitmap)_image.Clone(), number));
        if (_undo.Count > MaxUndo) { _undo[0].bmp.Dispose(); _undo.RemoveAt(0); }
        ClearStack(_redo);
    }

    private void Changed()
    {
        Modified = true;
        Invalidate();
        ImageEdited?.Invoke(this, EventArgs.Empty);
    }

    public void Undo()
    {
        CommitText();
        if (_undo.Count == 0) return;
        var (bmp, num) = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add((_image, num));
        _image = bmp;
        if (num && NextNumber > 1) NextNumber--;
        UpdateSize();
        Changed();
    }

    public void Redo()
    {
        CommitText();
        if (_redo.Count == 0) return;
        var (bmp, num) = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add((_image, num));
        _image = bmp;
        if (num) NextNumber++;
        UpdateSize();
        Changed();
    }

    // ---------- 마우스 ----------

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (_image == null || e.Button != MouseButtons.Left) return;
        CommitText();
        var p = ToImage(e.Location);

        switch (Tool)
        {
            case EditTool.Move:
                if (Parent is CanvasHost host)
                {
                    _panMouse = Cursor.Position;
                    _panScroll = new Point(-host.AutoScrollPosition.X, -host.AutoScrollPosition.Y);
                    _down = true;
                    Cursor = Cursors.SizeAll;
                }
                return;
            case EditTool.Text:
                StartText(p);
                return;
            case EditTool.Eyedropper:
                if (p.X >= 0 && p.Y >= 0 && p.X < _image.Width && p.Y < _image.Height)
                {
                    var px = _image.GetPixel(p.X, p.Y);
                    ColorPicked?.Invoke(Color.FromArgb(255, px.R, px.G, px.B));
                }
                return;
            case EditTool.ScaleBar:
                if (PxPerUnit <= 0) { NeedCalibration?.Invoke(); return; }
                PushUndo();
                using (var g = Graphics.FromImage(_image)) DrawScaleBar(g, p);
                Changed();
                return;
            case EditTool.Number:
                PushUndo(true);
                using (var g = Graphics.FromImage(_image)) DrawNumber(g, p, NextNumber);
                NextNumber++;
                Changed();
                return;
        }
        _down = true;
        _p0 = _p1 = p;
        _path.Clear();
        _path.Add(p);
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = Tool switch
        {
            EditTool.Move => _down ? Cursors.SizeAll : Cursors.Hand,
            EditTool.Text => Cursors.IBeam,
            EditTool.Eyedropper or EditTool.ScaleBar or EditTool.Number => Cursors.Hand,
            _ => Cursors.Cross
        };
        if (!_down || _image == null) return;
        if (Tool == EditTool.Move)
        {
            if (Parent is CanvasHost host)
            {
                var cur = Cursor.Position;
                host.AutoScrollPosition = new Point(_panScroll.X - (cur.X - _panMouse.X), _panScroll.Y - (cur.Y - _panMouse.Y));
            }
            return;
        }
        var p = ToImage(e.Location);
        if (Control.ModifierKeys.HasFlag(Keys.Shift)) p = Constrain(_p0, p);
        _p1 = p;
        if (Tool is EditTool.Pen or EditTool.Highlighter)
        {
            if (Tool == EditTool.Highlighter && _path.Count > 0 && Control.ModifierKeys.HasFlag(Keys.Shift))
            {
                // Shift: 형광펜 직선
                _path.RemoveRange(1, _path.Count - 1);
            }
            _path.Add(p);
        }
        Invalidate();
    }

    /// <summary>Shift: 정사각형/정원, 직선은 45도 단위</summary>
    private Point Constrain(Point a, Point b)
    {
        int dx = b.X - a.X, dy = b.Y - a.Y;
        if (Tool is EditTool.Rectangle or EditTool.Ellipse or EditTool.Mosaic or EditTool.Crop)
        {
            int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
            return new Point(a.X + Math.Sign(dx == 0 ? 1 : dx) * d, a.Y + Math.Sign(dy == 0 ? 1 : dy) * d);
        }
        if (Tool is EditTool.Arrow or EditTool.Line or EditTool.Highlighter or EditTool.Dimension or EditTool.Calibrate or EditTool.Callout)
        {
            double ang = Math.Atan2(dy, dx);
            double snap = Math.Round(ang / (Math.PI / 4)) * (Math.PI / 4);
            double len = Math.Sqrt(dx * dx + dy * dy);
            return new Point(a.X + (int)Math.Round(Math.Cos(snap) * len), a.Y + (int)Math.Round(Math.Sin(snap) * len));
        }
        return b;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_down || e.Button != MouseButtons.Left) return;
        _down = false;
        Capture = false;
        if (Tool == EditTool.Move || _image == null) { Cursor = Cursors.Hand; return; }

        var r = Norm(_p0, _p1);
        bool tiny = r.Width < 2 && r.Height < 2;
        switch (Tool)
        {
            case EditTool.Crop:
                r.Intersect(new Rectangle(Point.Empty, _image.Size));
                if (r.Width >= 2 && r.Height >= 2)
                {
                    _undo.Add((_image, false));
                    ClearStack(_redo);
                    var cropped = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(cropped))
                        g.DrawImage(_image, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
                    _image = cropped;
                    UpdateSize();
                    Changed();
                }
                else Invalidate();
                return;
            case EditTool.Mosaic:
                if (!tiny) { PushUndo(); Pixelate(r); Changed(); }
                else Invalidate();
                return;
            case EditTool.Rectangle or EditTool.Ellipse or EditTool.Arrow or EditTool.Line or EditTool.Dimension:
                if (tiny) { Invalidate(); return; }
                break;
            case EditTool.Calibrate:
                Invalidate();
                if (!tiny) CalibrateLineDrawn?.Invoke(Dist(_p0, _p1));
                return;
            case EditTool.Callout:
                Invalidate();
                var target = _p0;
                var at = tiny ? new Point(_p0.X + 50, _p0.Y - 40) : _p1;
                StartText(at, target);
                return;
        }
        PushUndo();
        using (var g = Graphics.FromImage(_image)) DrawShape(g);
        Changed();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Control.ModifierKeys.HasFlag(Keys.Control))
        {
            Zoom = e.Delta > 0 ? Zoom * 1.2f : Zoom / 1.2f;
            if (e is HandledMouseEventArgs h) h.Handled = true;
            return;
        }
        base.OnMouseWheel(e);
    }

    // ---------- 그리기 ----------

    private Pen MakePen()
    {
        var pen = new Pen(DrawColor, LineWidth) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        if (Tool == EditTool.Highlighter)
        {
            pen.Color = Color.FromArgb(110, DrawColor);
            pen.Width = Math.Max(14, LineWidth * 5);
            pen.StartCap = pen.EndCap = LineCap.Flat;
        }
        if (Tool == EditTool.Arrow)
        {
            float cap = Math.Max(4f, 12f / LineWidth);
            pen.CustomEndCap = new AdjustableArrowCap(cap * 0.75f, cap, true);
        }
        return pen;
    }

    private static double Dist(Point a, Point b) => Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));

    private static string FormatNum(double v) =>
        v >= 100 ? v.ToString("#,0") : v >= 10 ? v.ToString("0.#") : v.ToString("0.##");

    private string LengthLabel(double px) =>
        PxPerUnit > 0 ? $"{FormatNum(px / PxPerUnit)} {Unit}" : $"{px:0} px";

    private static void FillRounded(Graphics g, Brush b, Pen p, RectangleF r, float rad)
    {
        using var path = new GraphicsPath();
        float d = rad * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        g.FillPath(b, path);
        if (p != null) g.DrawPath(p, path);
    }

    /// <summary>흰 테두리가 있는 글자 (어떤 배경에서도 읽히게)</summary>
    private static void DrawHaloText(Graphics g, string text, Font f, Color c, PointF center)
    {
        var sz = g.MeasureString(text, f, PointF.Empty, StringFormat.GenericTypographic);
        var origin = new PointF(center.X - sz.Width / 2, center.Y - sz.Height / 2);
        using var path = new GraphicsPath();
        path.AddString(text, f.FontFamily, (int)f.Style, f.Size, origin, StringFormat.GenericTypographic);
        using var halo = new Pen(Color.White, Math.Max(3f, f.Size / 5f)) { LineJoin = LineJoin.Round };
        g.DrawPath(halo, path);
        using var b = new SolidBrush(c);
        g.FillPath(b, path);
    }

    private void DrawDimension(Graphics g, Point a, Point b, bool calibrate)
    {
        var col = calibrate ? Color.FromArgb(0, 150, 255) : DrawColor;
        float w = Math.Max(1.5f, LineWidth * 0.8f);
        using var pen = new Pen(col, w);
        if (calibrate) pen.DashStyle = DashStyle.Dash;
        float cap = Math.Max(3f, 10f / w);
        pen.CustomStartCap = new AdjustableArrowCap(cap * 0.7f, cap, true);
        pen.CustomEndCap = new AdjustableArrowCap(cap * 0.7f, cap, true);
        g.DrawLine(pen, a, b);

        // 양 끝 보조선(수직 눈금)
        double len = Dist(a, b);
        if (len < 1) return;
        float nx = (float)(-(b.Y - a.Y) / len), ny = (float)((b.X - a.X) / len);
        float t = Math.Max(6f, w * 4);
        using (var tp = new Pen(col, Math.Max(1f, w * 0.7f)))
        {
            g.DrawLine(tp, a.X - nx * t, a.Y - ny * t, a.X + nx * t, a.Y + ny * t);
            g.DrawLine(tp, b.X - nx * t, b.Y - ny * t, b.X + nx * t, b.Y + ny * t);
        }

        string label = calibrate ? "기준선 " + $"{len:0} px" : LengthLabel(len);
        using var f = new Font("Malgun Gothic", Math.Max(10f, FontSize * 0.8f), FontStyle.Bold, GraphicsUnit.Pixel);
        var sz = g.MeasureString(label, f, PointF.Empty, StringFormat.GenericTypographic);
        var mid = new PointF((a.X + b.X) / 2f, (a.Y + b.Y) / 2f);
        var box = new RectangleF(mid.X - sz.Width / 2 - 5, mid.Y - sz.Height / 2 - 3, sz.Width + 10, sz.Height + 6);
        using (var bg = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
        using (var bp = new Pen(col, 1f))
            FillRounded(g, bg, bp, box, 4);
        using var tb = new SolidBrush(col);
        g.DrawString(label, f, tb, box.X + 5, box.Y + 3, StringFormat.GenericTypographic);
    }

    /// <summary>스케일바: 0 ─ 절반 ─ 전체 (흑백 4칸)</summary>
    private void DrawScaleBar(Graphics g, Point p)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        double target = _image.Width * 0.2 / PxPerUnit;
        double pow = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(target, 1e-9))));
        double nice = pow;
        foreach (var m in new[] { 1, 2, 2.5, 5, 10 })
            if (m * pow <= target) nice = m * pow;
        float total = (float)(nice * PxPerUnit);
        float h = Math.Max(6f, FontSize * 0.4f);
        float seg = total / 4;
        for (int i = 0; i < 4; i++)
        {
            var r = new RectangleF(p.X + seg * i, p.Y - h / 2, seg, h);
            g.FillRectangle(i % 2 == 0 ? Brushes.Black : Brushes.White, r);
        }
        using (var bp = new Pen(Color.Black, Math.Max(1f, h / 6))) g.DrawRectangle(bp, p.X, p.Y - h / 2, total, h);
        using var f = new Font("Malgun Gothic", Math.Max(10f, FontSize * 0.7f), FontStyle.Bold, GraphicsUnit.Pixel);
        float ty = p.Y - h / 2 - f.Size * 0.85f;
        DrawHaloText(g, "0", f, Color.Black, new PointF(p.X, ty));
        DrawHaloText(g, FormatNum(nice / 2), f, Color.Black, new PointF(p.X + total / 2, ty));
        DrawHaloText(g, $"{FormatNum(nice)} {Unit}", f, Color.Black, new PointF(p.X + total, ty));
    }

    private void DrawShape(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = MakePen();
        var r = Norm(_p0, _p1);
        switch (Tool)
        {
            case EditTool.Pen:
            case EditTool.Highlighter:
                if (_path.Count > 1) g.DrawLines(pen, _path.ToArray());
                else if (Tool == EditTool.Pen)
                {
                    using var b = new SolidBrush(DrawColor);
                    g.FillEllipse(b, _p0.X - LineWidth / 2f, _p0.Y - LineWidth / 2f, LineWidth, LineWidth);
                }
                break;
            case EditTool.Rectangle: g.DrawRectangle(pen, r); break;
            case EditTool.Ellipse: g.DrawEllipse(pen, r); break;
            case EditTool.Arrow:
            case EditTool.Line: g.DrawLine(pen, _p0, _p1); break;
            case EditTool.Dimension: DrawDimension(g, _p0, _p1, false); break;
            case EditTool.Calibrate: DrawDimension(g, _p0, _p1, true); break;
            case EditTool.Callout:
                g.DrawLine(pen, _p0, _p1);
                using (var b = new SolidBrush(DrawColor))
                    g.FillEllipse(b, _p0.X - LineWidth * 1.5f, _p0.Y - LineWidth * 1.5f, LineWidth * 3, LineWidth * 3);
                break;
        }
    }

    private void DrawNumber(Graphics g, Point c, int n)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        float rad = Math.Max(12f, FontSize * 0.75f);
        using (var b = new SolidBrush(DrawColor)) g.FillEllipse(b, c.X - rad, c.Y - rad, rad * 2, rad * 2);
        using (var p = new Pen(Color.White, Math.Max(2f, rad / 8f))) g.DrawEllipse(p, c.X - rad, c.Y - rad, rad * 2, rad * 2);
        using var f = new Font("Malgun Gothic", rad * (n >= 10 ? 0.95f : 1.15f), FontStyle.Bold, GraphicsUnit.Pixel);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var txt = DrawColor.GetBrightness() > 0.7f ? Brushes.Black : Brushes.White;
        g.DrawString(n.ToString(), f, txt, new RectangleF(c.X - rad, c.Y - rad + rad * 0.06f, rad * 2, rad * 2), sf);
    }

    private void Pixelate(Rectangle r)
    {
        r.Intersect(new Rectangle(Point.Empty, _image.Size));
        if (r.Width < 1 || r.Height < 1) return;
        int block = Math.Max(6, Math.Min(r.Width, r.Height) / 12);
        block = Math.Min(block, 16);
        int sw = Math.Max(1, r.Width / block), sh = Math.Max(1, r.Height / block);
        using var small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb);
        using (var gs = Graphics.FromImage(small))
        {
            gs.InterpolationMode = InterpolationMode.HighQualityBilinear;
            gs.DrawImage(_image, new Rectangle(0, 0, sw, sh), r, GraphicsUnit.Pixel);
        }
        using var g = Graphics.FromImage(_image);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.CompositingMode = CompositingMode.SourceCopy;
        g.DrawImage(small, r, new Rectangle(0, 0, sw, sh), GraphicsUnit.Pixel);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (_image == null) return;
        g.InterpolationMode = _zoom >= 1f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(_image, new Rectangle(0, 0, Width, Height), 0, 0, _image.Width, _image.Height, GraphicsUnit.Pixel);
        g.PixelOffsetMode = PixelOffsetMode.Default;

        if (!_down || Tool == EditTool.Move) return;
        var state = g.Save();
        g.ScaleTransform(_zoom, _zoom);
        var r = Norm(_p0, _p1);
        if (Tool is EditTool.Crop or EditTool.Mosaic)
        {
            if (Tool == EditTool.Crop)
            {
                using var dim = new SolidBrush(Color.FromArgb(130, 0, 0, 0));
                using var region = new Region(new Rectangle(Point.Empty, _image.Size));
                region.Exclude(r);
                g.FillRegion(dim, region);
            }
            using var dp = new Pen(Color.White, 1.5f / _zoom) { DashStyle = DashStyle.Dash };
            g.DrawRectangle(dp, r);
            g.Restore(state);
            var label = $"{r.Width} × {r.Height}";
            TextRenderer.DrawText(g, label, Font, new Point((int)(r.X * _zoom) + 4, (int)(r.Y * _zoom) + 4), Color.White, Color.FromArgb(0, 120, 215));
            return;
        }
        DrawShape(g);
        g.Restore(state);
    }

    // ---------- 텍스트 ----------

    private Font TextFont(float scale) => new("Malgun Gothic", Math.Max(6f, FontSize * scale), FontStyle.Bold, GraphicsUnit.Pixel);

    private void StartText(Point p, Point? calloutTarget = null)
    {
        _textPos = p;
        _calloutTarget = calloutTarget;
        _textBox = new TextBox
        {
            Multiline = true,
            BorderStyle = BorderStyle.FixedSingle,
            Font = TextFont(_zoom),
            ForeColor = DrawColor,
            BackColor = DrawColor.GetBrightness() > 0.8f ? Color.DimGray : Color.White,
            Location = new Point((int)(p.X * _zoom), (int)(p.Y * _zoom)),
            WordWrap = false,
            AcceptsReturn = true
        };
        ResizeTextBox();
        _textBox.TextChanged += (_, _) => ResizeTextBox();
        _textBox.KeyDown += (_, ke) =>
        {
            if (ke.KeyCode == Keys.Escape) { ke.SuppressKeyPress = true; CancelText(); }
            else if (ke.KeyCode == Keys.Enter && !ke.Shift) { ke.SuppressKeyPress = true; CommitText(); }
        };
        var tb = _textBox;
        tb.LostFocus += (_, _) =>
        {
            if (IsHandleCreated) BeginInvoke(new Action(() => { if (_textBox == tb) CommitText(); }));
        };
        Controls.Add(_textBox);
        _textBox.Focus();
    }

    private void ResizeTextBox()
    {
        if (_textBox == null) return;
        var t = string.IsNullOrEmpty(_textBox.Text) ? "가" : _textBox.Text + "가";
        var sz = TextRenderer.MeasureText(t, _textBox.Font);
        _textBox.Size = new Size(sz.Width + 10, sz.Height + 8);
    }

    public void CommitText()
    {
        var tb = _textBox;
        if (tb == null) return;
        _textBox = null;
        var text = tb.Text;
        Controls.Remove(tb);
        tb.Dispose();
        if (string.IsNullOrWhiteSpace(text) || _image == null) return;
        PushUndo();
        if (_calloutTarget is Point target)
        {
            _calloutTarget = null;
            using var g2 = Graphics.FromImage(_image);
            DrawCallout(g2, target, _textPos, text);
            Changed();
            return;
        }
        using (var g = Graphics.FromImage(_image))
        using (var f = TextFont(1f))
        using (var b = new SolidBrush(DrawColor))
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.DrawString(text, f, b, _textPos.X + 1, _textPos.Y + 2, StringFormat.GenericTypographic);
        }
        Changed();
    }

    /// <summary>말풍선: 대상 점 ● ── [글상자]</summary>
    private void DrawCallout(Graphics g, Point target, Point at, string text)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var f = TextFont(1f);
        var sz = g.MeasureString(text, f, PointF.Empty, StringFormat.GenericTypographic);
        float pad = Math.Max(6f, FontSize * 0.35f);
        float bw = sz.Width + pad * 2, bh = sz.Height + pad * 2;
        float bx = at.X >= target.X ? at.X : at.X - bw;
        var box = new RectangleF(bx, at.Y - bh / 2, bw, bh);
        float lw = Math.Max(1.5f, LineWidth * 0.8f);
        using (var lp = new Pen(DrawColor, lw))
            g.DrawLine(lp, target, new PointF(at.X >= target.X ? box.Left : box.Right, at.Y));
        using (var db = new SolidBrush(DrawColor))
        {
            float r = Math.Max(3f, lw * 2);
            g.FillEllipse(db, target.X - r, target.Y - r, r * 2, r * 2);
        }
        using (var bg = new SolidBrush(Color.White))
        using (var bp = new Pen(DrawColor, Math.Max(1.5f, lw)))
            FillRounded(g, bg, bp, box, Math.Min(10f, bh / 3));
        using var tb = new SolidBrush(DrawColor.GetBrightness() > 0.85f ? Color.Black : DrawColor);
        g.DrawString(text, f, tb, box.X + pad, box.Y + pad, StringFormat.GenericTypographic);
    }

    private void CancelText()
    {
        _calloutTarget = null;
        var tb = _textBox;
        if (tb == null) return;
        _textBox = null;
        Controls.Remove(tb);
        tb.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _image?.Dispose();
            ClearStack(_undo);
            ClearStack(_redo);
        }
        base.Dispose(disposing);
    }
}
