namespace MoaCapture;

internal class SettingsForm : Form
{
    private readonly AppSettings _s;
    private readonly TextBox _folder = new() { Width = 320 };
    private readonly ComboBox _format = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private readonly CheckBox _autoCopy = new() { Text = "캡처하면 클립보드에 자동 복사", AutoSize = true };
    private readonly CheckBox _openEditor = new() { Text = "캡처하면 편집 창 열기 (끄면 알림만 표시)", AutoSize = true };
    private readonly CheckBox _hide = new() { Text = "캡처할 때 이 창 숨기기", AutoSize = true };
    private readonly CheckBox _tray = new() { Text = "닫기(X) 누르면 트레이에서 계속 실행", AutoSize = true };
    private readonly CheckBox _startup = new() { Text = "Windows 시작할 때 자동 실행", AutoSize = true };
    private readonly CheckBox _update = new() { Text = "프로그램을 켤 때 새 버전 확인 (자동 업데이트)", AutoSize = true };
    private readonly CheckBox _prtsc = new() { Text = "PrtScn 키를 누르면 모아캡처 영역 캡처", AutoSize = true };
    private readonly CheckBox _winShiftS = new() { Text = "Win+Shift+S 를 누르면 모아캡처 영역 캡처 (Windows 캡처 도구 대신)", AutoSize = true };
    private readonly ComboBox _fullMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private static readonly int[] RibbonSizes = { 36, 42, 48, 56, 64, 80 };
    private readonly ComboBox _ribbon = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly NumericUpDown _delay = new() { Minimum = 1, Maximum = 30, Width = 60 };
    private readonly HotkeyBox _hkRegion = new() { Width = 180 }, _hkWindow = new() { Width = 180 },
        _hkFull = new() { Width = 180 }, _hkDelay = new() { Width = 180 }, _hkRepeat = new() { Width = 180 },
        _hkScroll = new() { Width = 180 };

    public SettingsForm(AppSettings s)
    {
        _s = s;
        Text = $"모아캡처 설정  (버전 {Updater.CurrentText})";
        Font = new Font("Malgun Gothic", 9f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        ShowInTaskbar = false;

        _format.Items.AddRange(new object[] { "PNG (무손실)", "JPG (용량 작음)" });
        _ribbon.Items.AddRange(new object[] { "작게 (36)", "조금 작게 (42)", "보통 (48)", "조금 크게 (56)", "크게 (64)", "아주 크게 (80)" });
        _fullMode.Items.AddRange(new object[] { "모든 모니터", "마우스가 있는 모니터만" });

        var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Padding = new Padding(14), Dock = DockStyle.Fill };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        void Row(string label, Control c)
        {
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 12, 3) });
            c.Anchor = AnchorStyles.Left;
            t.Controls.Add(c);
        }
        void Full(Control c) { t.Controls.Add(c); t.SetColumnSpan(c, 2); }
        Label Header(string s) => new() { Text = s, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 14, 3, 4) };

        var browse = new Button { Text = "찾아보기…", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { SelectedPath = _folder.Text, UseDescriptionForTitle = true, Description = "캡처를 저장할 폴더" };
            if (d.ShowDialog(this) == DialogResult.OK) _folder.Text = d.SelectedPath;
        };
        var folderRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        folderRow.Controls.Add(_folder);
        folderRow.Controls.Add(browse);

        Full(Header("저장"));
        Row("저장 폴더", folderRow);
        Row("이미지 형식", _format);
        Full(_autoCopy);

        Full(Header("동작"));
        Full(_openEditor);
        Full(_hide);
        Full(_tray);
        Full(_startup);
        Full(_update);
        Row("전체 화면 캡처", _fullMode);
        Row("지연 캡처 (초)", _delay);

        Full(Header("화면"));
        Row("위쪽 아이콘 크기", _ribbon);
        Full(new Label { Text = "※ 아이콘 크기는 프로그램을 다시 켜면 적용됩니다.", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(3, 2, 3, 3) });

        Full(Header("기본 캡처 프로그램"));
        Full(_prtsc);
        Full(_winShiftS);
        var defApps = new Button { Text = "Windows 기본 앱에서 모아캡처로 설정…", AutoSize = true, Margin = new Padding(3, 4, 3, 3) };
        defApps.Click += (_, _) =>
        {
            ShellIntegration.Register();
            MessageBox.Show(this, "Windows 설정 화면이 열리면 MS-SCREENCLIP 항목을 눌러 '모아캡처'를 고르세요.\n(MS-SCREENSKETCH 도 같은 방법으로 바꿀 수 있습니다.)", Text);
            ShellIntegration.OpenDefaultAppsSettings();
        };
        Full(defApps);
        Full(new Label { Text = "※ 모아캡처가 켜져 있을 때만 동작합니다. 'Windows 시작할 때 자동 실행'도 켜 두세요.", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(3, 2, 3, 3) });

        Full(Header("단축키  (칸을 클릭하고 키 조합을 누르세요 · Delete: 지우기)"));
        Row("영역 지정 캡처", _hkRegion);
        Row("창 캡처", _hkWindow);
        Row("전체 화면 캡처", _hkFull);
        Row("지연 캡처", _hkDelay);
        Row("직전 영역 다시 캡처", _hkRepeat);
        Row("스크롤 캡처", _hkScroll);

        var ok = new Button { Text = "확인", DialogResult = DialogResult.OK, Width = 90 };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Width = 90 };
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 16, 0, 0) };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        Full(buttons);
        AcceptButton = ok;
        CancelButton = cancel;
        Controls.Add(t);

        _folder.Text = s.SaveFolder;
        _format.SelectedIndex = s.ImageFormat == "jpg" ? 1 : 0;
        _autoCopy.Checked = s.AutoCopy;
        _openEditor.Checked = s.OpenEditorAfterCapture;
        _hide.Checked = s.HideWindowWhileCapturing;
        _tray.Checked = s.CloseToTray;
        _startup.Checked = s.StartWithWindows;
        _update.Checked = s.AutoCheckUpdate;
        _prtsc.Checked = s.HookPrintScreen;
        _winShiftS.Checked = s.HookWinShiftS;
        _fullMode.SelectedIndex = s.FullScreenAllMonitors ? 0 : 1;
        int ri = Array.IndexOf(RibbonSizes, s.RibbonIconSize);
        _ribbon.SelectedIndex = ri < 0 ? 2 : ri;
        _delay.Value = Math.Max(1, Math.Min(30, s.DelaySeconds));
        _hkRegion.Value = (Keys)s.HotkeyRegion;
        _hkWindow.Value = (Keys)s.HotkeyWindow;
        _hkFull.Value = (Keys)s.HotkeyFull;
        _hkDelay.Value = (Keys)s.HotkeyDelay;
        _hkRepeat.Value = (Keys)s.HotkeyRepeat;
        _hkScroll.Value = (Keys)s.HotkeyScroll;

        ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_folder.Text))
            {
                MessageBox.Show(this, "저장 폴더를 지정하세요.", Text);
                DialogResult = DialogResult.None;
                return;
            }
            var keys = new[] { _hkRegion.Value, _hkWindow.Value, _hkFull.Value, _hkDelay.Value, _hkRepeat.Value, _hkScroll.Value }
                .Where(k => k != Keys.None).ToList();
            if (keys.Count != keys.Distinct().Count())
            {
                MessageBox.Show(this, "같은 단축키가 두 번 지정되어 있습니다.", Text);
                DialogResult = DialogResult.None;
                return;
            }
            _s.SaveFolder = _folder.Text.Trim();
            _s.ImageFormat = _format.SelectedIndex == 1 ? "jpg" : "png";
            _s.AutoCopy = _autoCopy.Checked;
            _s.OpenEditorAfterCapture = _openEditor.Checked;
            _s.HideWindowWhileCapturing = _hide.Checked;
            _s.CloseToTray = _tray.Checked;
            _s.StartWithWindows = _startup.Checked;
            _s.AutoCheckUpdate = _update.Checked;
            _s.HookPrintScreen = _prtsc.Checked;
            _s.HookWinShiftS = _winShiftS.Checked;
            _s.FullScreenAllMonitors = _fullMode.SelectedIndex == 0;
            _s.DelaySeconds = (int)_delay.Value;
            _s.RibbonIconSize = RibbonSizes[Math.Max(0, _ribbon.SelectedIndex)];
            _s.HotkeyRegion = (int)_hkRegion.Value;
            _s.HotkeyWindow = (int)_hkWindow.Value;
            _s.HotkeyFull = (int)_hkFull.Value;
            _s.HotkeyDelay = (int)_hkDelay.Value;
            _s.HotkeyRepeat = (int)_hkRepeat.Value;
            _s.HotkeyScroll = (int)_hkScroll.Value;
        };
    }
}

/// <summary>한 줄 입력 대화상자</summary>
internal static class Prompt
{
    public static string Show(IWin32Window owner, string title, string label, string value)
    {
        using var f = new Form
        {
            Text = title, Font = new Font("Malgun Gothic", 9f), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ShowInTaskbar = false
        };
        var t = new TableLayoutPanel { AutoSize = true, Padding = new Padding(12), ColumnCount = 1 };
        var tb = new TextBox { Text = value, Width = 380 };
        var ok = new Button { Text = "확인", DialogResult = DialogResult.OK, Width = 80 };
        var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Width = 80 };
        var b = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill };
        b.Controls.Add(cancel);
        b.Controls.Add(ok);
        t.Controls.Add(new Label { Text = label, AutoSize = true });
        t.Controls.Add(tb);
        t.Controls.Add(b);
        f.Controls.Add(t);
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
    }
}
