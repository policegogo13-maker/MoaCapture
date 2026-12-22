using System.Text.Json;
using Microsoft.Win32;

namespace MoaCapture;

public class AppSettings
{
    public string SaveFolder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "모아캡처");
    public string ImageFormat { get; set; } = "png";
    public bool AutoCopy { get; set; } = true;
    public bool OpenEditorAfterCapture { get; set; } = true;
    public bool HideWindowWhileCapturing { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool FullScreenAllMonitors { get; set; } = true;
    public int DelaySeconds { get; set; } = 3;

    public int HotkeyRegion { get; set; } = (int)(Keys.Control | Keys.Shift | Keys.D1);
    public int HotkeyWindow { get; set; } = (int)(Keys.Control | Keys.Shift | Keys.D2);
    public int HotkeyFull { get; set; } = (int)(Keys.Control | Keys.Shift | Keys.D3);
    public int HotkeyDelay { get; set; } = (int)(Keys.Control | Keys.Shift | Keys.D4);
    public int HotkeyRepeat { get; set; } = (int)(Keys.Control | Keys.Shift | Keys.D5);
    public int HotkeyScroll { get; set; } = (int)(Keys.Control | Keys.Shift | Keys.D6);

    public List<string> Projects { get; set; } = new();
    public string CurrentProject { get; set; } = "";
    public List<int> Palette { get; set; } = new();

    public bool AutoCheckUpdate { get; set; } = true;
    /// <summary>위쪽 캡처 리본 아이콘 크기(96 DPI 기준 px).</summary>
    public int RibbonIconSize { get; set; } = 48;
    /// <summary>1.6.1: 기본 크기를 64→48 로 낮춘 것을 한 번 적용했는지</summary>
    public bool RibbonSizeReset161 { get; set; }

    /// <summary>PrtScn 키를 누르면 모아캡처 영역 캡처</summary>
    public bool HookPrintScreen { get; set; } = true;
    /// <summary>Win+Shift+S 를 누르면 모아캡처 영역 캡처 (Windows 캡처 도구 대신)</summary>
    public bool HookWinShiftS { get; set; } = true;
    /// <summary>1.6.0 처음 실행 때 '기본 캡처 프로그램' 설정(자동 실행 켜기)을 했는지</summary>
    public bool DefaultCaptureSetupDone { get; set; }
    public bool WinShiftSHintShown { get; set; }

    public void AddPaletteColor(Color c)
    {
        int argb = Color.FromArgb(255, c).ToArgb();
        Palette.Remove(argb);
        Palette.Insert(0, argb);
        if (Palette.Count > 40) Palette.RemoveRange(40, Palette.Count - 40);
    }

    public int[] LastRegion { get; set; }  // x, y, w, h (화면 좌표)

    public int PenColor { get; set; } = Color.Red.ToArgb();
    public int PenWidth { get; set; } = 3;
    public int FontSize { get; set; } = 22;
    public int LastTool { get; set; } = (int)EditTool.Rectangle;

    public int WinX { get; set; } = -1;
    public int WinY { get; set; } = -1;
    public int WinW { get; set; }
    public int WinH { get; set; }
    public bool WinMax { get; set; }
    public int SplitterPos { get; set; }

    public static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MoaCapture");
    private static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    public void ApplyStartup()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (StartWithWindows)
                key.SetValue("MoaCapture", $"\"{Environment.ProcessPath}\" --tray");
            else if (key.GetValue("MoaCapture") != null)
                key.DeleteValue("MoaCapture", false);
        }
        catch { }
    }
}
