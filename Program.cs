namespace MoaCapture;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Windows 의 캡처 키(PrtScn, Win+Shift+S)가 ms-screenclip: 주소로 모아캡처를 부른 경우
        bool clip = args.Any(a => a.Equals("--clip", StringComparison.OrdinalIgnoreCase)
                                  || a.StartsWith("ms-screen", StringComparison.OrdinalIgnoreCase));
        using var mutex = new Mutex(true, "MoaCapture_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            // 이미 실행 중이면 기존 모아캡처에 알리고 종료
            string name = clip ? "MoaCapture_Capture_Event" : "MoaCapture_Show_Event";
            try { using var ev = EventWaitHandle.OpenExisting(name); ev.Set(); }
            catch
            {
                // 이전 버전이 실행 중이면 캡처 신호가 없으므로 창이라도 띄움
                try { using var ev = EventWaitHandle.OpenExisting("MoaCapture_Show_Event"); ev.Set(); } catch { }
            }
            return;
        }
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "MoaCapture_Show_Event");
        using var captureEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "MoaCapture_Capture_Event");
        ShellIntegration.Register();

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ErrorReport.Show(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ErrorReport.Log(e.ExceptionObject as Exception);
        bool startInTray = clip || args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        var form = new MainForm(startInTray) { CaptureOnStart = clip };

        var waiter = new Thread(() =>
        {
            while (true)
            {
                showEvent.WaitOne();
                try
                {
                    if (form.IsDisposed) return;
                    form.BeginInvoke(new Action(form.ShowFromTray));
                }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { /* 창 핸들 생성 전: 다음 신호를 기다림 */ }
            }
        }) { IsBackground = true };
        waiter.Start();

        var capWaiter = new Thread(() =>
        {
            while (true)
            {
                captureEvent.WaitOne();
                try
                {
                    if (form.IsDisposed) return;
                    form.BeginInvoke(new Action(form.CaptureFromShell));
                }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { }
            }
        }) { IsBackground = true };
        capWaiter.Start();

        Application.Run(form);
    }
}
