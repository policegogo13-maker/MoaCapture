using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace MoaCapture;

/// <summary>
/// GitHub 의 download 브랜치에 있는 version.json 을 보고 새 버전이 있으면
/// 설치 파일을 받아(SHA-256 확인) 조용히 설치한 뒤 다시 실행한다.
/// </summary>
internal static class Updater
{
    private const string VersionUrl =
        "https://raw.githubusercontent.com/policegogo13-maker/MoaCapture/download/version.json";

    public class Info
    {
        public string version { get; set; } = "";
        public string url { get; set; } = "";
        public string sha256 { get; set; } = "";
        public long size { get; set; }
        public string notes { get; set; } = "";
    }

    public static Version Current =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);

    /// <summary>업데이트 과정 기록 (%AppData%\MoaCapture\update.log)</summary>
    public static void Log(string msg)
    {
        try
        {
            string path = Path.Combine(AppSettings.Dir, "update.log");
            if (File.Exists(path) && new FileInfo(path).Length > 200_000) File.Delete(path);
            File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  [{CurrentText}] {Environment.ProcessPath}  {msg}\r\n");
        }
        catch { }
    }

    public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Current.Build}";

    private static HttpClient MakeClient(TimeSpan timeout)
    {
        var c = new HttpClient { Timeout = timeout };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("MoaCapture-Updater");
        return c;
    }

    /// <summary>새 버전 정보 (없으면 null). 네트워크 오류는 예외로 던짐</summary>
    public static async Task<Info> CheckAsync()
    {
        using var http = MakeClient(TimeSpan.FromSeconds(15));
        var json = await http.GetStringAsync(VersionUrl + "?t=" + DateTime.UtcNow.Ticks);
        var info = JsonSerializer.Deserialize<Info>(json);
        if (info == null || !Version.TryParse(info.version, out var latest)) { Log("version.json 읽기 실패"); return null; }
        Log($"확인: 최신 {latest}, 지금 {Current}");
        return latest > Current ? info : null;
    }

    /// <summary>설치 파일 받기 → 확인 → 조용히 설치 실행. 성공하면 true (호출한 쪽은 앱을 종료)</summary>
    public static async Task<bool> DownloadAndRunAsync(Info info, IProgress<int> progress)
    {
        string path = Path.Combine(Path.GetTempPath(), $"MoaCapture_Setup_{info.version}.exe");
        using (var http = MakeClient(TimeSpan.FromMinutes(15)))
        using (var resp = await http.GetAsync(info.url, HttpCompletionOption.ResponseHeadersRead))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? info.size;
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(path);
            var buf = new byte[81920];
            long done = 0;
            int n, last = -1;
            while ((n = await src.ReadAsync(buf)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n));
                done += n;
                if (total > 0)
                {
                    int pct = (int)(done * 100 / total);
                    if (pct != last) { last = pct; progress?.Report(pct); }
                }
            }
        }

        if (!string.IsNullOrEmpty(info.sha256))
        {
            await using var fs = File.OpenRead(path);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(fs));
            if (!hash.Equals(info.sha256, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(path); } catch { }
                Log($"해시 불일치 {hash}");
                throw new InvalidDataException("받은 설치 파일이 손상되었습니다. 잠시 후 다시 시도하세요.");
            }
        }

        // /S: 조용히 설치 (설치가 끝나면 설치 프로그램이 모아캡처를 다시 실행)
        Log($"설치 실행: {path}");
        Process.Start(new ProcessStartInfo(path, "/S") { UseShellExecute = true });
        return true;
    }
}

/// <summary>업데이트 내려받기 진행 창</summary>
internal class UpdateProgressForm : Form
{
    private readonly ProgressBar _bar = new() { Width = 360, Height = 22, Maximum = 100 };
    private readonly Label _label = new() { AutoSize = true, Text = "새 버전을 내려받는 중…" };

    public UpdateProgressForm(string version)
    {
        Text = $"모아캡처 {version} 업데이트";
        Font = new Font("Malgun Gothic", 9f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ControlBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ShowInTaskbar = true;
        var t = new TableLayoutPanel { AutoSize = true, Padding = new Padding(16), ColumnCount = 1 };
        t.Controls.Add(_label);
        t.Controls.Add(_bar);
        Controls.Add(t);
    }

    public void SetProgress(int pct)
    {
        _bar.Value = Math.Max(0, Math.Min(100, pct));
        _label.Text = $"새 버전을 내려받는 중… {pct}%";
    }
}
