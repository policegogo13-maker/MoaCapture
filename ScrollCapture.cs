using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MoaCapture;

/// <summary>
/// 스크롤 캡처: 지정 영역 위에서 마우스 휠을 자동으로 굴리며 화면을 찍고,
/// 겹치는 부분을 찾아 세로로 이어 붙인다. ESC 로 중지.
/// </summary>
internal static class ScrollCapture
{
    private const int MaxHeight = 30000;
    private const int MaxSteps = 80;

    /// <summary>마지막 실행이 끝난 이유: end, ESC, nomatch, max</summary>
    public static string LastEndReason { get; private set; } = "";

    public static async Task<Bitmap> RunAsync(Rectangle r, float dpiScale)
    {
        var oldCursor = Cursor.Position;
        using var indicator = new IndicatorForm(r);
        indicator.Show();
        indicator.SetText("스크롤 캡처 중…  ESC: 멈춤");
        indicator.Refresh();

        Cursor.Position = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
        Native.GetAsyncKeyState(0x1B); // ESC 눌림 기록 초기화
        int ignoreRight = Math.Min(r.Width / 4, (int)(30 * dpiScale)); // 스크롤바는 비교에서 제외

        int H = r.Height;
        var prev = CaptureService.CaptureScreen(r);
        var prevHash = RowHashes(prev, ignoreRight, out var prevBlank);

        Bitmap first = prev;           // 첫 장 (머리부분 + 본문)
        var strips = new List<Bitmap>();
        int firstBottomFixed = -1, lastBottomFixed = 0;
        Bitmap last = null;
        int total = H;
        int notches = 1;               // 첫 단계는 1칸으로 칸당 이동량 측정
        string endReason = "";

        try
        {
            for (int step = 0; step < MaxSteps; step++)
            {
                if ((Native.GetAsyncKeyState(0x1B) & 0x8001) != 0) { endReason = "ESC"; break; }

                Native.mouse_event(Native.MOUSEEVENTF_WHEEL, 0, 0, -120 * notches, UIntPtr.Zero);
                await Task.Delay(420);

                var cur = CaptureService.CaptureScreen(r);
                var curHash = RowHashes(cur, ignoreRight, out var curBlank);

                // 위·아래 고정 영역(머리글, 바닥글) 찾기
                int top = 0;
                while (top < H && prevHash[top] == curHash[top]) top++;
                if (top >= H - 8) { cur.Dispose(); endReason = "end"; break; } // 더 이상 안 움직임
                int bottom = 0;
                while (bottom < H - top && prevHash[H - 1 - bottom] == curHash[H - 1 - bottom]) bottom++;

                int d = FindOffset(prevHash, prevBlank, curHash, curBlank, top, bottom);
                if (d <= 0) { cur.Dispose(); endReason = "nomatch"; break; }

                if (firstBottomFixed < 0) firstBottomFixed = bottom;
                lastBottomFixed = bottom;
                var strip = CaptureService.Crop(cur, new Rectangle(0, H - bottom - d, cur.Width, d));
                if (strip != null) { strips.Add(strip); total += d; }

                if (step == 0)
                {
                    // 한 칸에 d px 움직였으니, 본문 높이의 60% 정도씩 내려가도록 조정
                    int band = H - top - bottom;
                    notches = Math.Max(1, Math.Min(10, (int)(band * 0.6 / Math.Max(1, d))));
                }

                if (prev != first) prev.Dispose();
                prev = cur;
                prevHash = curHash;
                prevBlank = curBlank;
                last = cur;
                indicator.SetText($"스크롤 캡처 중… {strips.Count + 1}장 · {total}px   ESC: 멈춤");

                if (total > MaxHeight) { endReason = "max"; break; }
            }
        }
        finally
        {
            LastEndReason = endReason;
            indicator.Hide();
            Cursor.Position = oldCursor;
        }

        if (strips.Count == 0)
        {
            if (prev != first) prev.Dispose();
            return first;
        }

        // 이어 붙이기: 첫 장(바닥글 제외) + 새로 나타난 띠들 + 마지막 장의 바닥글
        int fb = Math.Max(0, firstBottomFixed);
        int height = (H - fb) + strips.Sum(s => s.Height) + lastBottomFixed;
        var result = new Bitmap(first.Width, height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(result))
        {
            int y = 0;
            g.DrawImage(first, new Rectangle(0, 0, first.Width, H - fb), new Rectangle(0, 0, first.Width, H - fb), GraphicsUnit.Pixel);
            y += H - fb;
            foreach (var s in strips)
            {
                g.DrawImage(s, new Rectangle(0, y, s.Width, s.Height), new Rectangle(0, 0, s.Width, s.Height), GraphicsUnit.Pixel);
                y += s.Height;
            }
            if (lastBottomFixed > 0 && last != null)
                g.DrawImage(last, new Rectangle(0, y, last.Width, lastBottomFixed),
                    new Rectangle(0, H - lastBottomFixed, last.Width, lastBottomFixed), GraphicsUnit.Pixel);
        }
        first.Dispose();
        if (prev != first) prev.Dispose();
        foreach (var s in strips) s.Dispose();
        return result;
    }

    /// <summary>각 행의 해시 (오른쪽 스크롤바 부분 제외). blank = 한 가지 색뿐인 행</summary>
    private static int[] RowHashes(Bitmap b, int ignoreRight, out bool[] blank)
    {
        int w = Math.Max(1, b.Width - ignoreRight), h = b.Height;
        var hashes = new int[h];
        blank = new bool[h];
        var data = b.LockBits(new Rectangle(0, 0, b.Width, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var row = new int[b.Width];
            for (int y = 0; y < h; y++)
            {
                Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, b.Width);
                uint hash = 2166136261;
                int f = row[0];
                bool bl = true;
                for (int x = 0; x < w; x++)
                {
                    int v = row[x];
                    if (v != f) bl = false;
                    hash = (hash ^ (uint)v) * 16777619;
                }
                hashes[y] = (int)hash;
                blank[y] = bl;
            }
        }
        finally { b.UnlockBits(data); }
        return hashes;
    }

    /// <summary>이전 장의 y+d 행 = 새 장의 y 행 이 되는 이동량 d 찾기</summary>
    private static int FindOffset(int[] a, bool[] ab, int[] b, bool[] bb, int top, int bottom)
    {
        int end = a.Length - bottom;
        int band = end - top;
        int bestD = -1;
        double bestScore = double.MinValue;
        for (int d = 1; d < band - 8; d++)
        {
            int match = 0, total = 0;
            for (int y = top; y + d < end; y++)
            {
                if (ab[y + d] && bb[y]) continue;
                total++;
                if (a[y + d] == b[y]) match++;
            }
            if (total < 8) continue;
            if (match < total * 0.8) continue;
            double score = match - 4.0 * (total - match);
            if (score > bestScore) { bestScore = score; bestD = d; }
        }
        return bestD;
    }
}

/// <summary>캡처 영역을 피해 화면 구석에 뜨는 진행 표시 (포커스를 빼앗지 않음)</summary>
internal class IndicatorForm : Form
{
    private string _text = "";

    public IndicatorForm(Rectangle avoid)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(30, 30, 30);
        Opacity = 0.9;
        Font = new Font("Malgun Gothic", 10f, FontStyle.Bold);
        float s = DeviceDpi / 96f;
        Size = new Size((int)(330 * s), (int)(40 * s));

        // 캡처 영역과 겹치지 않는 구석을 고름
        var candidates = new List<Point>();
        foreach (var sc in Screen.AllScreens)
        {
            var wa = sc.WorkingArea;
            int m = (int)(12 * s);
            candidates.Add(new Point(wa.Right - Width - m, wa.Bottom - Height - m));
            candidates.Add(new Point(wa.Left + m, wa.Bottom - Height - m));
            candidates.Add(new Point(wa.Right - Width - m, wa.Top + m));
            candidates.Add(new Point(wa.Left + m, wa.Top + m));
        }
        var spot = candidates.FirstOrDefault(p => !new Rectangle(p, Size).IntersectsWith(avoid), new Point(-30000, -30000));
        Location = spot;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x80 | 0x20;
            return cp;
        }
    }

    public void SetText(string t)
    {
        _text = t;
        Invalidate();
        Update();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        TextRenderer.DrawText(e.Graphics, _text, Font, ClientRectangle, Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
