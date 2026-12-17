namespace MoaCapture;

internal static class HotkeyUtil
{
    public static uint Modifiers(Keys k)
    {
        uint m = Native.MOD_NOREPEAT;
        if ((k & Keys.Control) != 0) m |= Native.MOD_CONTROL;
        if ((k & Keys.Shift) != 0) m |= Native.MOD_SHIFT;
        if ((k & Keys.Alt) != 0) m |= Native.MOD_ALT;
        return m;
    }

    public static uint VirtualKey(Keys k) => (uint)(k & Keys.KeyCode);

    public static string ToText(Keys k)
    {
        if (k == Keys.None) return "(없음)";
        var parts = new List<string>();
        if ((k & Keys.Control) != 0) parts.Add("Ctrl");
        if ((k & Keys.Shift) != 0) parts.Add("Shift");
        if ((k & Keys.Alt) != 0) parts.Add("Alt");
        var code = k & Keys.KeyCode;
        if (code != Keys.None && !IsModifierKey(code)) parts.Add(KeyName(code));
        return string.Join("+", parts);
    }

    public static bool IsModifierKey(Keys code) =>
        code is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LControlKey or Keys.RControlKey
            or Keys.LShiftKey or Keys.RShiftKey or Keys.LMenu or Keys.RMenu or Keys.LWin or Keys.RWin;

    private static string KeyName(Keys code)
    {
        if (code >= Keys.D0 && code <= Keys.D9) return ((int)(code - Keys.D0)).ToString();
        if (code >= Keys.NumPad0 && code <= Keys.NumPad9) return "Num" + (int)(code - Keys.NumPad0);
        return code switch
        {
            Keys.PrintScreen => "PrintScreen",
            Keys.Oemtilde => "`",
            Keys.OemMinus => "-",
            Keys.Oemplus => "=",
            _ => code.ToString()
        };
    }
}

/// <summary>누른 키 조합을 그대로 기록하는 단축키 입력 칸</summary>
internal class HotkeyBox : TextBox
{
    private Keys _value;

    public HotkeyBox()
    {
        ReadOnly = true;
        BackColor = SystemColors.Window;
        ShortcutsEnabled = false;
        Cursor = Cursors.Hand;
    }

    public Keys Value
    {
        get => _value;
        set { _value = value; Text = HotkeyUtil.ToText(value); }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Tab 등도 가로채서 단축키로 쓸 수 있게
        var code = keyData & Keys.KeyCode;
        if (code == Keys.Tab && (keyData & Keys.Modifiers) == Keys.None) return base.ProcessCmdKey(ref msg, keyData);
        return false;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;
        var code = e.KeyCode;
        if ((code == Keys.Back || code == Keys.Delete || code == Keys.Escape) && e.Modifiers == Keys.None)
        {
            Value = Keys.None;
            return;
        }
        if (HotkeyUtil.IsModifierKey(code))
        {
            Text = HotkeyUtil.ToText(e.Modifiers) + "+";
            return;
        }
        Value = e.KeyData;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        // PrintScreen 키는 KeyDown이 오지 않음
        if (e.KeyCode == Keys.PrintScreen) Value = e.KeyData;
        else if (HotkeyUtil.IsModifierKey(e.KeyCode)) Text = HotkeyUtil.ToText(_value);
        base.OnKeyUp(e);
    }

    protected override void OnLeave(EventArgs e)
    {
        Text = HotkeyUtil.ToText(_value);
        base.OnLeave(e);
    }
}
