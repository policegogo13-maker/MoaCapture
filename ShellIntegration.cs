using Microsoft.Win32;

namespace MoaCapture;

/// <summary>
/// Windows '기본 앱' 설정의 ms-screenclip / ms-screensketch (캡처 도구) 항목에서
/// 모아캡처를 고를 수 있도록 등록한다. (현재 사용자만, 관리자 권한 불필요)
/// 고르는 것 자체는 Windows 가 막아 두어서 사용자가 설정 화면에서 직접 해야 한다.
/// </summary>
internal static class ShellIntegration
{
    public const string ProgId = "MoaCapture.ScreenClip";
    private const string CapPath = @"Software\MoaCapture\Capabilities";

    public static void Register()
    {
        try
        {
            string exe = Environment.ProcessPath ?? Application.ExecutablePath;
            using (var k = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}"))
            {
                k.SetValue("", "모아캡처 영역 캡처");
                k.SetValue("URL Protocol", "");
                using (var ic = k.CreateSubKey("DefaultIcon")) ic.SetValue("", $"\"{exe}\",0");
                using var cmd = k.CreateSubKey(@"shell\open\command");
                cmd.SetValue("", $"\"{exe}\" --clip \"%1\"");
            }
            using (var cap = Registry.CurrentUser.CreateSubKey(CapPath))
            {
                cap.SetValue("ApplicationName", "모아캡처");
                cap.SetValue("ApplicationDescription", "캡처하고 날짜·프로젝트별로 모아 두는 프로그램");
                cap.SetValue("ApplicationIcon", $"\"{exe}\",0");
                using var url = cap.CreateSubKey("URLAssociations");
                url.SetValue("ms-screenclip", ProgId);
                url.SetValue("ms-screensketch", ProgId);
            }
            using (var reg = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
                reg.SetValue("MoaCapture", CapPath);
        }
        catch (Exception ex) { ErrorReport.Log(ex); }
    }

    /// <summary>Windows 기본 앱에서 ms-screenclip(Win+Shift+S) 이 모아캡처로 정해져 있는지</summary>
    public static bool IsDefaultForScreenClip()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\ms-screenclip\UserChoice");
            return string.Equals(k?.GetValue("ProgId") as string, ProgId, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    /// <summary>
    /// Win+Shift+S 를 가로챘는데도 Windows 가 캡처 도구를 띄운 경우, 방금 새로 뜬 캡처 도구 화면만 닫는다.
    /// (이미 켜 두었던 캡처 도구 창은 건드리지 않음)
    /// </summary>
    public static void CloseFreshSnippingOverlay()
    {
        var since = DateTime.Now.AddSeconds(-1);
        var t = new Thread(() =>
        {
            var end = DateTime.Now.AddSeconds(3);
            while (DateTime.Now < end)
            {
                foreach (var name in new[] { "ScreenClippingHost", "SnippingTool" })
                {
                    foreach (var p in System.Diagnostics.Process.GetProcessesByName(name))
                    {
                        try
                        {
                            if (p.StartTime >= since) { p.Kill(); Updater.Log($"Win+Shift+S: 새로 뜬 {name} 닫음"); }
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                }
                Thread.Sleep(80);
            }
        }) { IsBackground = true };
        t.Start();
    }

    /// <summary>Windows 설정의 '기본 앱 → 모아캡처' 화면 열기</summary>
    public static void OpenDefaultAppsSettings()
    {
        foreach (var uri in new[] { "ms-settings:defaultapps?registeredAppUser=MoaCapture", "ms-settings:defaultapps" })
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri) { UseShellExecute = true });
                return;
            }
            catch { }
        }
    }
}
