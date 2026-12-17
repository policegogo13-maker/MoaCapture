using System.Drawing.Imaging;

namespace MoaCapture;

internal static class CaptureService
{
    public static Rectangle VirtualScreen => SystemInformation.VirtualScreen;

    /// <summary>화면 좌표의 사각형을 캡처 (32bpp 불투명)</summary>
    public static Bitmap CaptureScreen(Rectangle r)
    {
        // Graphics.CopyFromScreen 은 SourceCopy|CaptureBlt 조합을 거부하므로 BitBlt 를 직접 호출
        // (CAPTUREBLT: 반투명 창·툴팁도 함께 찍힘)
        using var raw = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
        IntPtr screenDc = Native.GetDC(IntPtr.Zero);
        try
        {
            using var g = Graphics.FromImage(raw);
            IntPtr dst = g.GetHdc();
            try
            {
                if (!Native.BitBlt(dst, 0, 0, r.Width, r.Height, screenDc, r.X, r.Y, Native.SRCCOPY | Native.CAPTUREBLT))
                    Native.BitBlt(dst, 0, 0, r.Width, r.Height, screenDc, r.X, r.Y, Native.SRCCOPY);
            }
            finally { g.ReleaseHdc(dst); }
        }
        finally { Native.ReleaseDC(IntPtr.Zero, screenDc); }
        return To32(raw, new Rectangle(Point.Empty, raw.Size));
    }

    public static Bitmap Crop(Bitmap src, Rectangle r)
    {
        r.Intersect(new Rectangle(Point.Empty, src.Size));
        if (r.Width < 1 || r.Height < 1) return null;
        return To32(src, r);
    }

    private static Bitmap To32(Image src, Rectangle r)
    {
        var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
        g.DrawImage(src, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
        return bmp;
    }

    public static void CopyToClipboard(Bitmap bmp)
    {
        try
        {
            var copy = (Bitmap)bmp.Clone();
            var data = new DataObject();
            data.SetData(DataFormats.Bitmap, true, copy);
            var ms = new MemoryStream();
            copy.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            data.SetData("PNG", false, ms);
            Clipboard.SetDataObject(data, true, 5, 100);
        }
        catch { }
    }
}
