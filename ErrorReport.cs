namespace MoaCapture;

/// <summary>예상치 못한 오류를 %AppData%\\MoaCapture\\error.log 에 남기고 알려 줌</summary>
internal static class ErrorReport
{
    public static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MoaCapture", "error.log");

    public static void Log(Exception ex)
    {
        if (ex == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, $"==== {DateTime.Now:yyyy-MM-dd HH:mm:ss}  v{Updater.CurrentText}\r\n{ex}\r\n\r\n");
        }
        catch { }
    }

    public static void Show(Exception ex)
    {
        Log(ex);
        var r = MessageBox.Show(
            $"오류가 발생했습니다.\n\n{ex.Message}\n\n오류 내용은 아래 파일에 저장했습니다:\n{LogPath}\n\n[예]를 누르면 오류 내용을 클립보드에 복사합니다. 개발자에게 붙여 넣어 보내 주세요.",
            "모아캡처 오류", MessageBoxButtons.YesNo, MessageBoxIcon.Error);
        if (r == DialogResult.Yes)
            try { Clipboard.SetText($"모아캡처 v{Updater.CurrentText}\r\n{ex}"); } catch { }
    }
}
