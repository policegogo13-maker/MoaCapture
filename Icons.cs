using System.Drawing.Drawing2D;

namespace MoaCapture;

/// <summary>외부 이미지 없이 그리는 툴바 아이콘 (16 단위 좌표)</summary>
internal static class Icons
{
    private static readonly Dictionary<string, Image> Cache = new();

    /// <summary>프로그램에 넣어 둔 귀여운 아이콘(64px PNG)을 원하는 크기로</summary>
    private static Bitmap FromResource(string name, int size)
    {
        if (!Cache.TryGetValue(name, out var src))
        {
            using var s = typeof(Icons).Assembly.GetManifestResourceStream($"icons.{name}.png");
            src = s == null ? null : new Bitmap(Image.FromStream(s));
            Cache[name] = src;
        }
        if (src == null) return null;
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.DrawImage(src, new Rectangle(0, 0, size, size), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
        return bmp;
    }

    public static Bitmap Make(string name, int size, Color? tint = null)
    {
        var res = FromResource(name, size);
        if (res != null) return res;
        return Draw(name, size, tint);
    }

    private static Bitmap Draw(string name, int size, Color? tint)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(size / 16f, size / 16f);
        var c = tint ?? Color.FromArgb(50, 50, 55);
        var blue = Color.FromArgb(0, 120, 215);
        using var p = new Pen(c, 1.4f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var bp = new Pen(blue, 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var fill = new SolidBrush(c);
        using var bfill = new SolidBrush(blue);

        switch (name)
        {
            case "region":
                bp.DashStyle = DashStyle.Dash;
                g.DrawRectangle(bp, 2.5f, 3.5f, 11, 9);
                g.FillRectangle(bfill, 1.5f, 2.5f, 2.5f, 2.5f);
                g.FillRectangle(bfill, 12f, 11f, 2.5f, 2.5f);
                break;
            case "window":
                g.DrawRectangle(p, 1.5f, 2.5f, 13, 11);
                g.FillRectangle(bfill, 1.5f, 2.5f, 13, 3);
                break;
            case "full":
                g.DrawRectangle(p, 1.5f, 2f, 13, 9);
                g.DrawLine(p, 8, 11, 8, 13.5f);
                g.DrawLine(p, 5, 14, 11, 14);
                g.FillRectangle(bfill, 3, 3.5f, 10, 6);
                break;
            case "delay":
                g.DrawEllipse(p, 2, 2.5f, 12, 12);
                g.DrawLine(bp, 8, 8.5f, 8, 4.8f);
                g.DrawLine(bp, 8, 8.5f, 10.8f, 10);
                break;
            case "repeat":
                bp.DashStyle = DashStyle.Dash;
                g.DrawRectangle(bp, 1.5f, 1.5f, 9, 7);
                p.CustomEndCap = new AdjustableArrowCap(3, 3);
                g.DrawArc(p, 5, 5, 9, 9, 200, 250);
                break;
            case "copy":
                g.DrawRectangle(p, 2, 2, 8, 9);
                g.FillRectangle(Brushes.White, 6, 5, 8, 9);
                g.DrawRectangle(p, 6, 5, 8, 9);
                break;
            case "save":
                g.DrawRectangle(p, 2, 2, 12, 12);
                g.FillRectangle(fill, 4.5f, 2, 7, 4);
                g.DrawRectangle(p, 4, 9, 8, 5);
                break;
            case "saveas":
                g.DrawRectangle(p, 2, 2, 10, 12);
                g.FillRectangle(fill, 4, 2, 6, 3.5f);
                g.DrawLine(bp, 9, 14, 14.5f, 8.5f);
                break;
            case "folder":
                g.FillPolygon(new SolidBrush(Color.FromArgb(240, 190, 60)), new[] { new PointF(1.5f, 4), new PointF(6, 4), new PointF(7.5f, 5.5f), new PointF(14.5f, 5.5f), new PointF(14.5f, 13.5f), new PointF(1.5f, 13.5f) });
                break;
            case "open":
                g.DrawRectangle(p, 2, 2.5f, 12, 11);
                g.FillPolygon(new SolidBrush(Color.FromArgb(60, 170, 80)), new[] { new PointF(3, 12.5f), new PointF(7, 7), new PointF(10, 10.5f), new PointF(11.5f, 9), new PointF(13, 12.5f) });
                g.FillEllipse(new SolidBrush(Color.FromArgb(240, 190, 60)), 9.5f, 4, 3, 3);
                break;
            case "move":
                g.DrawLine(p, 8, 1.5f, 8, 14.5f);
                g.DrawLine(p, 1.5f, 8, 14.5f, 8);
                g.DrawLines(p, new PointF[] { new(6, 3.5f), new(8, 1.5f), new(10, 3.5f) });
                g.DrawLines(p, new PointF[] { new(6, 12.5f), new(8, 14.5f), new(10, 12.5f) });
                g.DrawLines(p, new PointF[] { new(3.5f, 6), new(1.5f, 8), new(3.5f, 10) });
                g.DrawLines(p, new PointF[] { new(12.5f, 6), new(14.5f, 8), new(12.5f, 10) });
                break;
            case "pen":
                g.DrawLine(new Pen(c, 2.6f), 3.5f, 12.5f, 12.5f, 3.5f);
                g.FillPolygon(new SolidBrush(Color.Red), new[] { new PointF(1.5f, 14.5f), new PointF(2.3f, 11.5f), new PointF(4.5f, 13.7f) });
                break;
            case "highlighter":
                g.FillRectangle(new SolidBrush(Color.FromArgb(150, 255, 220, 0)), 1, 9, 14, 5);
                g.DrawLine(new Pen(c, 3f), 5, 9, 12, 2);
                break;
            case "rect":
                g.DrawRectangle(new Pen(Color.Red, 1.8f), 2, 3.5f, 12, 9);
                break;
            case "ellipse":
                g.DrawEllipse(new Pen(Color.Red, 1.8f), 1.5f, 3, 13, 10);
                break;
            case "arrow":
                using (var ap = new Pen(Color.Red, 1.8f) { CustomEndCap = new AdjustableArrowCap(3.2f, 3.2f, true) })
                    g.DrawLine(ap, 2.5f, 13.5f, 13, 3);
                break;
            case "line":
                g.DrawLine(new Pen(Color.Red, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round }, 2.5f, 13.5f, 13.5f, 2.5f);
                break;
            case "text":
                using (var f = new Font("Malgun Gothic", 13f, FontStyle.Bold, GraphicsUnit.Pixel))
                    g.DrawString("T", f, fill, 2.5f, -0.5f);
                g.DrawLine(bp, 11.5f, 3, 11.5f, 14);
                break;
            case "number":
                g.FillEllipse(new SolidBrush(Color.Red), 1.5f, 1.5f, 13, 13);
                using (var f = new Font("Malgun Gothic", 9.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("1", f, Brushes.White, new RectangleF(1.5f, 2f, 13, 13), sf);
                break;
            case "mosaic":
                for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                {
                    int v = ((x * 7 + y * 13) % 5) * 35 + 60;
                    using var b = new SolidBrush(Color.FromArgb(v, v, v + 20));
                    g.FillRectangle(b, 1 + x * 3.5f, 1 + y * 3.5f, 3.5f, 3.5f);
                }
                break;
            case "crop":
                g.DrawLines(p, new PointF[] { new(4, 1), new(4, 12), new(15, 12) });
                g.DrawLines(p, new PointF[] { new(1, 4), new(12, 4), new(12, 15) });
                break;
            case "undo":
            case "redo":
                if (name == "redo") { g.TranslateTransform(16, 0); g.ScaleTransform(-1, 1); }
                p.CustomEndCap = new AdjustableArrowCap(3.5f, 3.5f, true);
                using (var path = new GraphicsPath())
                {
                    path.AddLine(5, 13, 9, 13);
                    path.AddArc(4.5f, 4, 9, 9, 90, -180);
                    path.AddLine(9, 4, 2.5f, 4);
                    g.DrawPath(p, path);
                }
                break;
            case "settings":
                for (int i = 0; i < 8; i++)
                {
                    var st = g.Save();
                    g.TranslateTransform(8, 8);
                    g.RotateTransform(i * 45);
                    g.FillRectangle(fill, -1.4f, -7.5f, 2.8f, 3.5f);
                    g.Restore(st);
                }
                g.FillEllipse(fill, 3, 3, 10, 10);
                g.FillEllipse(Brushes.White, 5.8f, 5.8f, 4.4f, 4.4f);
                break;
            case "fit":
                g.DrawRectangle(p, 1.5f, 1.5f, 13, 13);
                g.DrawLines(bp, new PointF[] { new(4, 7), new(4, 4), new(7, 4) });
                g.DrawLines(bp, new PointF[] { new(9, 12), new(12, 12), new(12, 9) });
                break;
            case "scroll":
                bp.DashStyle = DashStyle.Dash;
                g.DrawRectangle(bp, 2, 1.5f, 9, 13);
                using (var ap = new Pen(c, 1.5f) { CustomEndCap = new AdjustableArrowCap(3, 3, true) })
                    g.DrawLine(ap, 13.5f, 3, 13.5f, 14);
                break;
            case "merge":
                g.FillRectangle(bfill, 1.5f, 1.5f, 6, 5);
                g.FillRectangle(new SolidBrush(Color.FromArgb(60, 170, 80)), 8.5f, 1.5f, 6, 5);
                g.FillRectangle(new SolidBrush(Color.FromArgb(240, 170, 0)), 1.5f, 8.5f, 6, 5);
                g.FillRectangle(new SolidBrush(Color.FromArgb(220, 60, 60)), 8.5f, 8.5f, 6, 5);
                break;
            case "palette":
                g.FillEllipse(new SolidBrush(Color.FromArgb(235, 215, 180)), 1, 2, 14, 12);
                g.FillEllipse(Brushes.Red, 3.5f, 4.5f, 3, 3);
                g.FillEllipse(Brushes.RoyalBlue, 7.5f, 3.5f, 3, 3);
                g.FillEllipse(Brushes.ForestGreen, 10.5f, 6.5f, 3, 3);
                g.FillEllipse(Brushes.White, 5, 9.5f, 3, 3);
                break;
            case "callout":
                g.FillEllipse(fill, 1, 12, 3, 3);
                g.DrawLine(p, 2.5f, 13.5f, 6.5f, 7.5f);
                g.DrawRectangle(new Pen(Color.Red, 1.4f), 6.5f, 2.5f, 8, 6);
                break;
            case "eyedropper":
                g.DrawLine(new Pen(c, 2.2f), 3, 13, 10, 6);
                g.FillEllipse(fill, 9, 1.5f, 5.5f, 5.5f);
                g.FillEllipse(bfill, 1.5f, 12.5f, 2.5f, 2.5f);
                break;
            case "calibrate":
            case "dimension":
            {
                var col = name == "calibrate" ? blue : Color.Red;
                using var dp = new Pen(col, 1.4f) { CustomStartCap = new AdjustableArrowCap(2.6f, 2.6f, true), CustomEndCap = new AdjustableArrowCap(2.6f, 2.6f, true) };
                if (name == "calibrate") dp.DashStyle = DashStyle.Dash;
                g.DrawLine(dp, 2.5f, 9, 13.5f, 9);
                g.DrawLine(new Pen(col, 1.2f), 1.5f, 5.5f, 1.5f, 12.5f);
                g.DrawLine(new Pen(col, 1.2f), 14.5f, 5.5f, 14.5f, 12.5f);
                using var f = new Font("Malgun Gothic", 6.5f, FontStyle.Bold, GraphicsUnit.Pixel);
                g.DrawString(name == "calibrate" ? "1:?" : "m", f, new SolidBrush(col), 5, 0.5f);
                break;
            }
            case "scalebar":
                g.FillRectangle(Brushes.Black, 1.5f, 8, 3.25f, 3.5f);
                g.FillRectangle(Brushes.White, 4.75f, 8, 3.25f, 3.5f);
                g.FillRectangle(Brushes.Black, 8, 8, 3.25f, 3.5f);
                g.FillRectangle(Brushes.White, 11.25f, 8, 3.25f, 3.5f);
                g.DrawRectangle(new Pen(Color.Black, 0.8f), 1.5f, 8, 13, 3.5f);
                using (var f = new Font("Malgun Gothic", 5.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.DrawString("0", f, fill, 0, 1.5f);
                    g.DrawString("10", f, fill, 10, 1.5f);
                }
                break;
            case "update":
                g.FillEllipse(new SolidBrush(Color.FromArgb(30, 160, 80)), 1, 1, 14, 14);
                using (var wp = new Pen(Color.White, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLine(wp, 8, 4, 8, 11);
                    g.DrawLines(wp, new PointF[] { new(5, 8.5f), new(8, 11.5f), new(11, 8.5f) });
                }
                break;
            case "paste":
                g.DrawRectangle(p, 2.5f, 3, 11, 12);
                g.FillRectangle(fill, 5.5f, 1.5f, 5, 3);
                g.DrawLine(bp, 5, 8, 11, 8);
                g.DrawLine(bp, 5, 11, 9.5f, 11);
                break;
        }
        return bmp;
    }

    public static Bitmap ColorSwatch(Color col, int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        using var b = new SolidBrush(col);
        g.FillRectangle(b, 1, 1, size - 3, size - 3);
        g.DrawRectangle(Pens.DimGray, 1, 1, size - 3, size - 3);
        return bmp;
    }

    public static Icon AppIcon()
    {
        try
        {
            var ico = Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath);
            if (ico != null) return ico;
        }
        catch { }
        return SystemIcons.Application;
    }
}
