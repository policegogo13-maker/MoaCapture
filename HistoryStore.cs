using System.Drawing.Imaging;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MoaCapture;

public class HistoryEntry
{
    public string Id { get; set; } = "";
    public string RelPath { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string Kind { get; set; } = "";
    public string Memo { get; set; } = "";
    public bool Favorite { get; set; }
    public string Project { get; set; } = "";
    /// <summary>축척: 실제 길이 1 단위당 픽셀 수 (0 = 미지정)</summary>
    public double ScalePx { get; set; }
    public string ScaleUnit { get; set; } = "m";

    [JsonIgnore] public string FullPath { get; set; } = "";
}

/// <summary>캡처 히스토리: 저장 폴더/history.json 에 목록, .thumbs 에 썸네일</summary>
public class HistoryStore
{
    public const int ThumbW = 192, ThumbH = 120;

    public string Root { get; }
    public List<HistoryEntry> Entries { get; private set; } = new();

    private string IndexPath => Path.Combine(Root, "history.json");
    private string ThumbDir => Path.Combine(Root, ".thumbs");

    public HistoryStore(string root)
    {
        Root = root;
        Directory.CreateDirectory(Root);
        Load();
    }

    private void Load()
    {
        try
        {
            if (File.Exists(IndexPath))
                Entries = JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(IndexPath)) ?? new();
        }
        catch
        {
            // 목록 파일이 깨졌으면 백업해 두고 새로 시작
            try { File.Copy(IndexPath, IndexPath + ".bak", true); } catch { }
            Entries = new();
        }
        foreach (var e in Entries) e.FullPath = Path.Combine(Root, e.RelPath);
        int before = Entries.Count;
        Entries.RemoveAll(e => !File.Exists(e.FullPath)); // 탐색기에서 지운 파일은 목록에서도 제거
        Entries.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
        if (before != Entries.Count) Save();
    }

    public void Save()
    {
        try
        {
            var tmp = IndexPath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Entries, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, IndexPath, true);
        }
        catch { }
    }

    public HistoryEntry Add(Bitmap bmp, string kind, string format, string project = "")
    {
        var now = DateTime.Now;
        string ext = format == "jpg" ? "jpg" : "png";
        string sub = now.ToString("yyyy-MM");
        Directory.CreateDirectory(Path.Combine(Root, sub));
        string prefix = string.IsNullOrWhiteSpace(project) ? "캡처" : SafeName(project);
        string name = $"{prefix}_{now:yyyyMMdd_HHmmss}";
        string rel = Path.Combine(sub, name + "." + ext);
        for (int i = 2; File.Exists(Path.Combine(Root, rel)); i++)
            rel = Path.Combine(sub, $"{name}_{i}.{ext}");

        var e = new HistoryEntry
        {
            Id = Guid.NewGuid().ToString("N"),
            RelPath = rel,
            FullPath = Path.Combine(Root, rel),
            CreatedAt = now,
            Width = bmp.Width,
            Height = bmp.Height,
            Kind = kind,
            Project = project ?? ""
        };
        SaveImage(bmp, e.FullPath);
        MakeThumb(e, bmp);
        Entries.Insert(0, e);
        Save();
        return e;
    }

    public void UpdateImage(HistoryEntry e, Bitmap bmp)
    {
        SaveImage(bmp, e.FullPath);
        e.Width = bmp.Width;
        e.Height = bmp.Height;
        MakeThumb(e, bmp);
        Save();
    }

    public void Delete(IEnumerable<HistoryEntry> items)
    {
        foreach (var e in items.ToList())
        {
            try
            {
                if (File.Exists(e.FullPath))
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(e.FullPath,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            catch { }
            try { File.Delete(ThumbPath(e)); } catch { }
            Entries.Remove(e);
        }
        Save();
    }

    public static string SafeName(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        s = s.Trim().TrimEnd('.');
        return s.Length > 40 ? s[..40] : (s.Length == 0 ? "캡처" : s);
    }

    public string ThumbPath(HistoryEntry e) => Path.Combine(ThumbDir, e.Id + ".jpg");

    public Image LoadThumb(HistoryEntry e)
    {
        try
        {
            var p = ThumbPath(e);
            if (!File.Exists(p))
            {
                using var src = LoadBitmap(e.FullPath);
                if (src == null) return null;
                MakeThumb(e, src);
            }
            return LoadBitmap(p);
        }
        catch { return null; }
    }

    private void MakeThumb(HistoryEntry e, Bitmap src)
    {
        try
        {
            Directory.CreateDirectory(ThumbDir);
            try { File.SetAttributes(ThumbDir, File.GetAttributes(ThumbDir) | FileAttributes.Hidden); } catch { }
            float s = Math.Min((float)ThumbW / src.Width, (float)ThumbH / src.Height);
            if (s > 1) s = 1;
            int w = Math.Max(1, (int)(src.Width * s)), h = Math.Max(1, (int)(src.Height * s));
            using var t = new Bitmap(w, h);
            using (var g = Graphics.FromImage(t))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.Clear(Color.White);
                g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel);
            }
            SaveJpeg(t, ThumbPath(e), 85);
        }
        catch { }
    }

    /// <summary>파일을 잠그지 않고 32bpp 비트맵으로 읽기</summary>
    public static Bitmap LoadBitmap(string path)
    {
        try
        {
            using var ms = new MemoryStream(File.ReadAllBytes(path));
            using var img = Image.FromStream(ms);
            var bmp = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.DrawImage(img, new Rectangle(0, 0, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel);
            return bmp;
        }
        catch { return null; }
    }

    public static void SaveImage(Bitmap bmp, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var tmp = path + ".tmp";
        if (ext is ".jpg" or ".jpeg")
        {
            // JPG 는 투명도가 없으므로 흰 배경에 합성
            using var flat = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(flat))
            {
                g.Clear(Color.White);
                g.DrawImage(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel);
            }
            SaveJpeg(flat, tmp, 92);
        }
        else if (ext == ".bmp") bmp.Save(tmp, System.Drawing.Imaging.ImageFormat.Bmp);
        else bmp.Save(tmp, System.Drawing.Imaging.ImageFormat.Png);
        File.Move(tmp, path, true);
    }

    private static void SaveJpeg(Image img, string path, long quality)
    {
        var codec = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid);
        using var ps = new EncoderParameters(1);
        ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
        img.Save(path, codec, ps);
    }
}
