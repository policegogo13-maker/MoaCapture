using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MoaCapture;

/// <summary>
/// PrtScn 키와 Win+Shift+S 를 Windows 캡처 도구보다 먼저 받아서 모아캡처 영역 캡처를 연다.
/// (저수준 키보드 훅: 일반 단축키 등록으로는 Windows 가 먼저 잡고 있는 키를 쓸 수 없음)
/// </summary>
internal sealed class KeyHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    private const int VK_SNAPSHOT = 0x2C, VK_S = 0x53, VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12,
        VK_LWIN = 0x5B, VK_RWIN = 0x5C;
    private const uint LLKHF_INJECTED = 0x10;
    private const byte VK_DUMMY = 0xE8; // 할당 안 된 키: Win 키를 뗄 때 시작 메뉴가 열리지 않게

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr extra; }

    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc fn, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")]
    private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    private const uint KEYEVENTF_KEYUP = 0x2;

    private readonly HookProc _proc; // GC 되지 않게 붙잡아 둠
    private IntPtr _hook;
    private bool _eatSnapshotUp, _eatSUp;

    public bool PrintScreen { get; set; }
    public bool WinShiftS { get; set; }
    /// <summary>키가 눌렸을 때. 인자: Win+Shift+S 이면 true, PrtScn 이면 false (UI 스레드에서 BeginInvoke 로 처리할 것)</summary>
    public event Action<bool> Triggered;

    public KeyHook() => _proc = Callback;

    public bool Active => _hook != IntPtr.Zero;

    public void Update(bool printScreen, bool winShiftS)
    {
        PrintScreen = printScreen;
        WinShiftS = winShiftS;
        bool want = printScreen || winShiftS;
        if (want && _hook == IntPtr.Zero)
        {
            using var mod = Process.GetCurrentProcess().MainModule;
            _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(mod?.ModuleName), 0);
            if (_hook == IntPtr.Zero)
                _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, IntPtr.Zero, 0);
        }
        else if (!want) Unhook();
    }

    private static bool Down(int vk) => (Native.GetAsyncKeyState(vk) & 0x8000) != 0;

    private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            int msg = wParam.ToInt32();
            bool isDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
            bool isUp = msg == WM_KEYUP || msg == WM_SYSKEYUP;
            if ((k.flags & LLKHF_INJECTED) == 0)
            {
                bool win = Down(VK_LWIN) || Down(VK_RWIN);
                bool shift = Down(VK_SHIFT), ctrl = Down(VK_CONTROL), alt = Down(VK_MENU);

                if (k.vkCode == VK_SNAPSHOT)
                {
                    // 그냥 PrtScn 만 가로챔 (Alt+PrtScn, Win+PrtScn 등은 Windows 기본 동작 유지)
                    if (isDown && PrintScreen && !win && !shift && !ctrl && !alt)
                    {
                        _eatSnapshotUp = true;
                        Fire(false);
                        return (IntPtr)1;
                    }
                    if (isUp && _eatSnapshotUp) { _eatSnapshotUp = false; return (IntPtr)1; }
                }
                else if (k.vkCode == VK_S)
                {
                    if (isDown && WinShiftS && win && shift && !ctrl && !alt)
                    {
                        _eatSUp = true;
                        // Win 키만 눌렸다 떼진 것으로 보이면 시작 메뉴가 열리므로 빈 키를 하나 끼워 넣음
                        keybd_event(VK_DUMMY, 0, 0, UIntPtr.Zero);
                        keybd_event(VK_DUMMY, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                        Fire(true);
                        return (IntPtr)1;
                    }
                    if (isUp && _eatSUp) { _eatSUp = false; return (IntPtr)1; }
                }
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void Fire(bool winShiftS)
    {
        try { Triggered?.Invoke(winShiftS); } catch { }
    }

    private void Unhook()
    {
        if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
    }

    public void Dispose() => Unhook();
}
