namespace MoaCapture;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, "MoaCapture_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            // 이미 실행 중이면 기존 창을 띄우고 종료
            try { using var ev = EventWaitHandle.OpenExisting("MoaCapture_Show_Event"); ev.Set(); } catch { }
            return;
        }
        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "MoaCapture_Show_Event");

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ErrorReport.Show(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ErrorReport.Log(e.ExceptionObject as Exception);
        bool startInTray = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));
        var form = new MainForm(startInTray);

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

        Application.Run(form);
    }
}
