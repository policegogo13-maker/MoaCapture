using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MoaCapture;

/// <summary>
/// 편집 도구에 맞는 마우스 커서.
/// 펜·형광펜·스포이드는 도구 모양 자체(끝이 찍히는 자리 = 커서 위치, 지금 색이 끝에 보임),
/// 나머지는 십자선 + 오른쪽 아래에 도구 아이콘.
/// </summary>
internal static class ToolCursors
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }

    [DllImport("user32.dll")] private static extern IntPtr CreateIconIndirect(ref ICONINFO info);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr h);

    private static readonly Dictionary<string, Cursor> Cache = new();
    private static readonly List<IntPtr> Handles = new();
    private static Cursor _current;
    private static string _currentKey = "";

    /// <summary>도구 커서 (만들 수 없으면 null → 기본 커서 사용)</summary>
    public static Cursor Get(EditTool tool, Color color, int dpi)
    {
        int size = Math.Max(32, (int)Math.Round(32 * dpi / 96f));
        string key = tool switch
        {
            EditTool.Pen or EditTool.Highlighter or EditTool.Eyedropper => $"{tool}|{color.ToArgb()}|{size}",
            _ => $"{tool}|{size}"
        };
        if (Cache.TryGetValue(key, out var c)) { _current = c; _currentKey = key; return c; }
        try
        {
            c = tool switch
            {
                EditTool.Pen => Make(size, (g, s) => DrawPen(g, s, color), 0, 0, Tip(size)),
                EditTool.Highlighter => Make(size, (g, s) => DrawHighlighter(g, s, color), 0, 0, Tip(size)),
                EditTool.Eyedropper => Make(size, (g, s) => DrawDropper(g, s), 0, 0, Tip(size)),
                _ => CrossWithBadge(tool, size)
            };
        }
        catch { c = null; }
        // 색 바뀔 때마다 새로 만들어지므로 너무 쌓이지 않게 정리
        if (Cache.Count > 60)
        {
            // 지금 쓰는 커서는 남기고 나머지 핸들 정리
            Cache.Clear();
            var keep = _current?.Handle ?? IntPtr.Zero;
            foreach (var h in Handles) if (h != keep) DestroyIcon(h);
            Handles.RemoveAll(h => h != keep);
            if (_current != null) Cache[_currentKey] = _current;
        }
        Cache[key] = c;
        _current = c; _currentKey = key;
        return c;
    }

    private static Point Tip(int size) => new((int)Math.Round(TipX * size / 32f), (int)Math.Round(TipY * size / 32f));

    /// <summary>hx, hy: 핫스폿 위치 (0=왼쪽/위, 1=오른쪽/아래)</summary>
    private static Cursor Make(int size, Action<Graphics, float> draw, float hx, float hy, Point? hotspot = null)
    {
        using var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);
            draw(g, size / 32f);
        }
        var hot = hotspot ?? new Point((int)Math.Round(hx * (size - 1)), (int)Math.Round(hy * (size - 1)));
        return FromBitmap(bmp, hot);
    }

    private static Cursor FromBitmap(Bitmap bmp, Point hot)
    {
        IntPtr color = bmp.GetHbitmap(Color.FromArgb(0, 0, 0, 0));
        using var maskBmp = new Bitmap(bmp.Width, bmp.Height);
        IntPtr mask = maskBmp.GetHbitmap();
        try
        {
            var info = new ICONINFO { fIcon = false, xHotspot = hot.X, yHotspot = hot.Y, hbmMask = mask, hbmColor = color };
            IntPtr h = CreateIconIndirect(ref info);
            if (h == IntPtr.Zero) return null;
            // Cursor(IntPtr) 는 핸들을 지우지 않으므로 따로 기억했다가 정리할 때 지움
            Handles.Add(h);
            return new Cursor(h);
        }
        finally
        {
            DeleteObject(color);
            DeleteObject(mask);
        }
    }

    // 모든 그림은 32×32 기준, 끝(찍히는 곳)이 왼쪽 아래 (TipX,TipY)
    private const float TipX = 3, TipY = 29;
    private static PointF[] Rot(float s, params (float x, float y)[] pts)
    {
        // 왼쪽 아래 끝을 기준으로 -45도 (오른쪽 위로 뻗음)
        const double a = -Math.PI / 4;
        float cx = TipX, cy = TipY;
        return pts.Select(p =>
        {
            double x = p.x, y = p.y;
            return new PointF((float)((cx + x * Math.Cos(a) - y * Math.Sin(a)) * s),
                              (float)((cy + x * Math.Sin(a) + y * Math.Cos(a)) * s));
        }).ToArray();
    }

    private static void Fill(Graphics g, PointF[] pts, Color fill, float s, Color? outline = null)
    {
        using var b = new SolidBrush(fill);
        g.FillPolygon(b, pts);
        using var p = new Pen(outline ?? Color.FromArgb(60, 60, 70), 1.2f * s) { LineJoin = LineJoin.Round };
        g.DrawPolygon(p, pts);
    }

    private static void DrawPen(Graphics g, float s, Color col)
    {
        // 끝(색) → 나무 → 몸통(노랑) → 지우개(분홍), x 축이 연필 방향
        Fill(g, Rot(s, (0, 0), (8, -3.2f), (8, 3.2f)), Color.FromArgb(255, 236, 200), s);              // 나무
        Fill(g, Rot(s, (0, 0), (3.2f, -1.3f), (3.2f, 1.3f)), Color.FromArgb(255, col), s, Color.FromArgb(255, col)); // 심 (지금 색)
        Fill(g, Rot(s, (8, -3.2f), (30, -3.2f), (30, 3.2f), (8, 3.2f)), Color.FromArgb(255, 214, 90), s); // 몸통
        Fill(g, Rot(s, (30, -3.2f), (35, -3.2f), (35, 3.2f), (30, 3.2f)), Color.FromArgb(255, 160, 190), s); // 지우개
    }

    private static void DrawHighlighter(Graphics g, float s, Color col)
    {
        // 납작한 끝(지금 색, 반투명 느낌) + 굵은 몸통
        Fill(g, Rot(s, (0, -2.5f), (6, -4.5f), (6, 4.5f), (0, 2.5f)), Color.FromArgb(255, col), s);
        Fill(g, Rot(s, (6, -5.5f), (12, -6), (12, 6), (6, 5.5f)), Color.FromArgb(70, 70, 80), s);
        Fill(g, Rot(s, (12, -6), (31, -6), (31, 6), (12, 6)), Blend(col, Color.White, 0.55f), s);
        using var band = new SolidBrush(Color.FromArgb(255, col));
        g.FillPolygon(band, Rot(s, (23, -6), (26, -6), (26, 6), (23, 6)));
    }

    private static void DrawDropper(Graphics g, float s)
    {
        Fill(g, Rot(s, (0, 0), (5, -1.6f), (22, -2.8f), (22, 2.8f), (5, 1.6f)), Color.FromArgb(225, 242, 255), s);
        Fill(g, Rot(s, (22, -5.5f), (26, -5.5f), (26, 5.5f), (22, 5.5f)), Color.FromArgb(120, 130, 150), s);
        Fill(g, Rot(s, (26, -4.5f), (34, -4.5f), (34, 4.5f), (26, 4.5f)), Color.FromArgb(190, 170, 240), s);
    }

    private static Color Blend(Color a, Color b, float t) => Color.FromArgb(255,
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    private static readonly Dictionary<EditTool, string> Badge = new()
    {
        [EditTool.Rectangle] = "rect", [EditTool.Ellipse] = "ellipse", [EditTool.Arrow] = "arrow",
        [EditTool.Line] = "line", [EditTool.Number] = "number", [EditTool.Mosaic] = "mosaic",
        [EditTool.Crop] = "crop", [EditTool.Callout] = "callout", [EditTool.Calibrate] = "calibrate",
        [EditTool.Dimension] = "dimension", [EditTool.ScaleBar] = "scalebar",
    };

    private static Cursor CrossWithBadge(EditTool tool, int size)
    {
        if (!Badge.TryGetValue(tool, out var name)) return null;
        int big = size * 3 / 2;                 // 십자선 + 아이콘이 들어갈 크기
        float s = size / 32f;
        int c = (int)(12 * s);                  // 십자선 중심 (핫스폿)
        using var bmp = new Bitmap(big, big, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.None;
            g.Clear(Color.Transparent);
            int arm = (int)(10 * s), gap = (int)(2 * s);
            using (var white = new Pen(Color.White, 3 * s))
            using (var dark = new Pen(Color.FromArgb(40, 40, 50), 1 * s))
            {
                foreach (var pen in new[] { white, dark })
                {
                    g.DrawLine(pen, c - arm, c, c - gap, c); g.DrawLine(pen, c + gap, c, c + arm, c);
                    g.DrawLine(pen, c, c - arm, c, c - gap); g.DrawLine(pen, c, c + gap, c, c + arm);
                }
            }
            var icon = Icons.Make(name, (int)(18 * s));
            if (icon != null)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int x = (int)(17 * s), y = (int)(17 * s);
                using var bg = new SolidBrush(Color.FromArgb(235, 255, 255, 255));
                g.FillEllipse(bg, x - 2 * s, y - 2 * s, icon.Width + 4 * s, icon.Height + 4 * s);
                g.DrawImage(icon, x, y, icon.Width, icon.Height);
            }
        }
        return FromBitmap(bmp, new Point(c, c));
    }
}
