using System.Drawing.Imaging;

namespace MoaCapture;

internal static class CaptureService
{
    public static Rectangle VirtualScreen => SystemInformation.VirtualScreen;

    /// <summary>화면 좌표의 사각형을 캡처 (32bpp 불투명)</summary>
    public static Bitmap CaptureScreen(Rectangle r)
    {
        using var raw = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(raw))
            g.CopyFromScreen(r.Location, Point.Empty, r.Size, CopyPixelOperation.SourceCopy | CopyPixelOperation.CaptureBlt);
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
