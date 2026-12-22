using System.Diagnostics;
using System.Globalization;

namespace MoaCapture;

internal enum CaptureKind { Region, Window, Full, Delay, Repeat, Scroll }

internal sealed class DayHeader
{
    public DateTime Day { get; }
    public DayHeader(DateTime day) => Day = day;

    public override string ToString()
    {
        var ko = new CultureInfo("ko-KR");
        var today = DateTime.Today;
        string d = Day.Year == today.Year ? Day.ToString("M월 d일 (ddd)", ko) : Day.ToString("yyyy년 M월 d일 (ddd)", ko);
        if (Day == today) return "오늘 · " + d;
        if (Day == today.AddDays(-1)) return "어제 · " + d;
        return d;
    }
}

internal class MainForm : Form
{
    private static readonly CultureInfo Ko = new("ko-KR");

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly KeyHook _keyHook = new();
    /// <summary>ms-screenclip: 으로 실행되었으면 켜자마자 영역 캡처</summary>
    public bool CaptureOnStart { get; set; }
    public void CaptureFromShell() => _ = StartCapture(CaptureKind.Region);
    private static string AppTitle => $"모아캡처 {Updater.CurrentText}";
    private HistoryStore _store;
    private bool _allowShow, _exiting, _capturing, _trayTipShown, _suppressSelect, _internalDrag;
    private readonly float _s;

    private readonly ToolStrip _capBar, _editBar, _toolBar;
    private readonly ComboBox _projectFilter;
    private ToolStripComboBox _projectCombo;
    private ToolStripDropDownButton _paletteBtn;
    private bool _projectComboBusy;
    private ToolStripButton _updateBtn;
    private Updater.Info _pendingUpdate;
    private bool _updatePrompted, _updating;
    private readonly System.Windows.Forms.Timer _updateTimer = new();
    private readonly System.Windows.Forms.Timer _hookCheckTimer = new();
    private readonly ListBox _list;
    private readonly TextBox _search;
    private readonly ComboBox _period;
    private readonly Label _countLabel;
    private readonly CanvasHost _host;
    private readonly SplitContainer _split;
    private readonly ToolStripStatusLabel _stInfo, _stMsg, _stZoom;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _listMenu;
    private readonly Font _boldFont, _smallFont, _ribbonFont;
    private readonly System.Windows.Forms.Timer _msgTimer = new() { Interval = 4000 };

    private readonly Dictionary<EditTool, ToolStripButton> _toolButtons = new();
    private readonly Dictionary<CaptureKind, ToolStripItem> _capButtons = new();
    private readonly Dictionary<CaptureKind, ToolStripMenuItem> _trayItems = new();
    private ToolStripDropDownButton _colorBtn;
    private ToolStripComboBox _widthCombo, _fontCombo;
    private ToolStripButton _undoBtn, _redoBtn;
    private ToolStripMenuItem _favItem;

    private HistoryEntry _current;
    private readonly Dictionary<string, Image> _thumbs = new();
    private Point _dragStart;
    private bool _dragArmed, _fitPending;

    private EditorCanvas Canvas => _host.Canvas;
    private int S(float v) => (int)Math.Round(v * _s);

    public MainForm(bool startInTray)
    {
        _allowShow = !startInTray;
        _s = DeviceDpi / 96f;

        Text = AppTitle;
        Icon = Icons.AppIcon();
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Malgun Gothic", 10f);
        _boldFont = new Font(Font, FontStyle.Bold);
        _ribbonFont = new Font("Malgun Gothic", 10.5f, FontStyle.Bold);
        _smallFont = new Font("Malgun Gothic", 9.5f);
        KeyPreview = true;
        AllowDrop = true;
        MinimumSize = new Size(S(700), S(450));

        try { _store = new HistoryStore(_settings.SaveFolder); }
        catch
        {
            _settings.SaveFolder = new AppSettings().SaveFolder;
            _store = new HistoryStore(_settings.SaveFolder);
        }

        // ---- 캡처 툴바 ----
        int icon = S(30);      // 편집 도구 모음 (위쪽 둘째 줄)
        if (!_settings.RibbonSizeReset161)
        {
            // 1.6.0 의 기본 64 가 너무 커서 한 번 48 로 낮춤 (이후엔 설정값 그대로)
            _settings.RibbonSizeReset161 = true;
            if (_settings.RibbonIconSize == 64) _settings.RibbonIconSize = 48;
            _settings.Save();
        }
        int bigIcon = S(Math.Clamp(_settings.RibbonIconSize, 32, 128));   // 위쪽 캡처 리본
        int sideIcon = S(28);  // 왼쪽 세로 도구
        _capBar = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            ImageScalingSize = new Size(bigIcon, bigIcon),
            Padding = new Padding(S(12), S(8), S(12), S(8)),
            Renderer = new FreshRenderer(),
            Font = Font
        };
        _capButtons[CaptureKind.Region] = AddCapButton("region", "영역 지정", CaptureKind.Region);
        _capButtons[CaptureKind.Window] = AddCapButton("window", "창", CaptureKind.Window);
        _capButtons[CaptureKind.Full] = AddCapButton("full", "전체 화면", CaptureKind.Full);
        _capButtons[CaptureKind.Scroll] = AddCapButton("scroll", "스크롤", CaptureKind.Scroll);
        // 덜 쓰는 캡처는 [더보기]로 묶음
        var more = new ToolStripDropDownButton("더보기", Icons.Make("delay", bigIcon))
        {
            TextImageRelation = TextImageRelation.ImageAboveText,
            Font = _ribbonFont,
            Padding = new Padding(S(10), S(2), S(10), S(2)),
            ToolTipText = "지연 캡처 · 직전 영역 다시 캡처"
        };
        more.DropDown.ImageScalingSize = new Size(S(24), S(24));
        var delayItem = new ToolStripMenuItem("지연 캡처 (메뉴·툴팁 찍기)", Icons.Make("delay", S(24)), (_, _) => _ = StartCapture(CaptureKind.Delay)) { Font = Font };
        var repeatItem = new ToolStripMenuItem("직전 영역 다시 캡처", Icons.Make("repeat", S(24)), (_, _) => _ = StartCapture(CaptureKind.Repeat)) { Font = Font };
        more.DropDownItems.Add(delayItem);
        more.DropDownItems.Add(repeatItem);
        _capButtons[CaptureKind.Delay] = delayItem;
        _capButtons[CaptureKind.Repeat] = repeatItem;
        _capBar.Items.Add(more);
        _capBar.Items.Add(new ToolStripSeparator());
        _capBar.Items.Add(new ToolStripLabel("프로젝트") { Font = _boldFont, ForeColor = Theme.MintDark });
        _projectCombo = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = S(220), Font = new Font("Malgun Gothic", 11f),
            ToolTipText = "새 캡처에 붙일 프로젝트 (파일 이름 앞에도 붙습니다)" };
        _projectCombo.ComboBox.DropDownWidth = S(260);
        _projectCombo.SelectedIndexChanged += (_, _) => ProjectComboChanged();
        _capBar.Items.Add(_projectCombo);
        _capBar.Items.Add(new ToolStripSeparator());
        _capBar.Items.Add(Btn(_capBar, "merge", "합치기", "목록에서 여러 장을 골라 (Ctrl+클릭) 한 장으로 합치기", MergeSelected, true));
        var addBtn = new ToolStripDropDownButton("가져오기", Icons.Make("open", bigIcon))
        {
            TextImageRelation = TextImageRelation.ImageAboveText,
            Font = _ribbonFont,
            Padding = new Padding(S(10), S(2), S(10), S(2)),
            ToolTipText = "클립보드나 파일에서 이미지를 목록에 추가"
        };
        addBtn.DropDown.ImageScalingSize = new Size(S(24), S(24));
        addBtn.DropDownItems.Add(new ToolStripMenuItem("클립보드에서 붙여넣기 (Ctrl+V)", Icons.Make("paste", S(24)), (_, _) => PasteFromClipboard()) { Font = Font });
        addBtn.DropDownItems.Add(new ToolStripMenuItem("이미지 파일 열기…", Icons.Make("open", S(24)), (_, _) => ImportFiles()) { Font = Font });
        _capBar.Items.Add(addBtn);
        var settingsBtn = Btn(_capBar, "settings", "설정", "설정 · 단축키", OpenSettings, true);
        settingsBtn.Alignment = ToolStripItemAlignment.Right;
        _capBar.Items.Add(settingsBtn);
        // 지금 쓰는 버전 (항상 보임, 누르면 업데이트 확인)
        var verLabel = new ToolStripButton($"v{Updater.CurrentText}")
        {
            Alignment = ToolStripItemAlignment.Right,
            DisplayStyle = ToolStripItemDisplayStyle.Text,
            ForeColor = Theme.SubText,
            Font = _boldFont,
            ToolTipText = $"모아캡처 버전 {Updater.CurrentText}\n누르면 새 버전이 있는지 확인합니다"
        };
        verLabel.Click += (_, _) => _ = CheckUpdate(false);
        _capBar.Items.Add(verLabel);
        _updateBtn = new ToolStripButton("새 버전", Icons.Make("update", bigIcon))
        {
            Alignment = ToolStripItemAlignment.Right,
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
            TextImageRelation = TextImageRelation.ImageAboveText,
            ForeColor = Color.FromArgb(0, 120, 60),
            Font = _boldFont,
            Visible = false
        };
        _updateBtn.Click += (_, _) => { if (_pendingUpdate != null) _ = DoUpdate(_pendingUpdate); };
        _capBar.Items.Add(_updateBtn);

        // ---- 편집 툴바 ----
        _editBar = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            ImageScalingSize = new Size(icon, icon),
            Padding = new Padding(S(8), S(3), S(8), S(3)),
            Renderer = new FreshRenderer(),
            Font = _smallFont
        };
        _toolBar = new ToolStrip
        {
            Dock = DockStyle.Left,
            LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow,
            GripStyle = ToolStripGripStyle.Hidden,
            ImageScalingSize = new Size(sideIcon, sideIcon),
            Padding = new Padding(S(4), S(6), S(4), S(6)),
            Renderer = new FreshRenderer(),
            Font = _smallFont,
            AutoSize = false,
            Width = S(132)
        };
        AddTool(EditTool.Move, "move", "이동", "화면 이동 (V)");
        _toolBar.Items.Add(new ToolStripSeparator());
        AddTool(EditTool.Pen, "pen", "펜", "자유 그리기 (P)");
        AddTool(EditTool.Highlighter, "highlighter", "형광펜", "형광펜 (H) · Shift: 직선");
        AddTool(EditTool.Rectangle, "rect", "사각형", "사각형 (R) · Shift: 정사각형");
        AddTool(EditTool.Ellipse, "ellipse", "원", "원 (E) · Shift: 정원");
        AddTool(EditTool.Arrow, "arrow", "화살표", "화살표 (A) · Shift: 45° 단위");
        AddTool(EditTool.Line, "line", "직선", "직선 (L) · Shift: 45° 단위");
        _toolBar.Items.Add(new ToolStripSeparator());
        AddTool(EditTool.Text, "text", "글자", "글자 넣기 (T) · Enter: 확정, Shift+Enter: 줄바꿈");
        AddTool(EditTool.Callout, "callout", "말풍선", "지시선 글상자 (B): 가리킬 곳에서 글 놓을 곳까지 드래그");
        AddTool(EditTool.Number, "number", "번호", "클릭할 때마다 ①②③ 번호 (N)");
        _toolBar.Items.Add(new ToolStripSeparator());
        AddTool(EditTool.Mosaic, "mosaic", "모자이크", "개인정보 가리기 (M)");
        AddTool(EditTool.Crop, "crop", "자르기", "드래그한 부분만 남기기 (C)");
        AddTool(EditTool.Eyedropper, "eyedropper", "스포이드", "색 찍기 (I): 그리기 색으로 쓰고 팔레트에 저장, HEX 복사");
        _toolBar.Items.Add(new ToolStripSeparator());
        AddTool(EditTool.Calibrate, "calibrate", "축척 설정", "길이를 아는 곳(치수선, 스케일바 등)을 따라 선을 그은 뒤 실제 길이 입력");
        AddTool(EditTool.Dimension, "dimension", "치수", "두 점 사이 길이 표시 (D) · 축척을 정하면 실제 길이(m)로 표시");
        AddTool(EditTool.ScaleBar, "scalebar", "스케일바", "클릭한 곳에 스케일바 넣기 (K) · 먼저 축척 설정 필요");
        foreach (ToolStripItem it in _toolBar.Items)
            if (it is ToolStripButton tb) { tb.TextImageRelation = TextImageRelation.ImageBeforeText; tb.TextAlign = ContentAlignment.MiddleLeft; tb.ImageAlign = ContentAlignment.MiddleLeft; tb.Padding = new Padding(S(4), S(2), S(4), S(2)); }

        _colorBtn = new ToolStripDropDownButton("색상") { TextImageRelation = TextImageRelation.ImageAboveText, ToolTipText = "그리기 색상" };
        foreach (var (name, col) in new[]
                 {
                     ("빨강", Color.FromArgb(230, 30, 40)), ("주황", Color.FromArgb(255, 140, 0)), ("노랑", Color.FromArgb(255, 210, 0)),
                     ("초록", Color.FromArgb(30, 170, 70)), ("파랑", Color.FromArgb(0, 110, 230)), ("보라", Color.FromArgb(140, 60, 200)),
                     ("검정", Color.Black), ("흰색", Color.White)
                 })
        {
            var c = col;
            _colorBtn.DropDownItems.Add(name, Icons.ColorSwatch(c, icon), (_, _) => SetColor(c));
        }
        _colorBtn.DropDownItems.Add(new ToolStripSeparator());
        _colorBtn.DropDownItems.Add("다른 색…", null, (_, _) =>
        {
            using var d = new ColorDialog { Color = Canvas.DrawColor, FullOpen = true };
            if (d.ShowDialog(this) == DialogResult.OK) SetColor(d.Color);
        });
        _editBar.Items.Add(_colorBtn);
        _paletteBtn = new ToolStripDropDownButton("팔레트", Icons.Make("palette", icon))
        {
            TextImageRelation = TextImageRelation.ImageAboveText,
            ToolTipText = "찍어 둔 색 (스포이드, 영역 캡처 중 C 키)"
        };
        _paletteBtn.DropDownOpening += (_, _) => BuildPaletteMenu();
        _paletteBtn.DropDownItems.Add("(비어 있음)");
        _editBar.Items.Add(_paletteBtn);

        _widthCombo = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = S(58), Font = _smallFont, ToolTipText = "선 두께" };
        foreach (var w in new[] { 1, 2, 3, 5, 8, 12, 20 }) _widthCombo.Items.Add(w.ToString());
        _widthCombo.SelectedIndexChanged += (_, _) =>
        {
            if (int.TryParse(_widthCombo.SelectedItem?.ToString(), out int w)) { Canvas.LineWidth = w; _settings.PenWidth = w; }
        };
        _fontCombo = new ToolStripComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AutoSize = false, Width = S(58), Font = _smallFont, ToolTipText = "글자·번호 크기" };
        foreach (var f in new[] { 12, 16, 20, 22, 28, 36, 48, 64, 80 }) _fontCombo.Items.Add(f.ToString());
        _fontCombo.SelectedIndexChanged += (_, _) =>
        {
            if (int.TryParse(_fontCombo.SelectedItem?.ToString(), out int f)) { Canvas.FontSize = f; _settings.FontSize = f; }
        };
        _editBar.Items.Add(new ToolStripLabel("두께"));
        _editBar.Items.Add(_widthCombo);
        _editBar.Items.Add(new ToolStripLabel("글자"));
        _editBar.Items.Add(_fontCombo);
        _editBar.Items.Add(new ToolStripSeparator());
        _undoBtn = Btn(_editBar, "undo", "실행취소", "실행 취소 (Ctrl+Z)", () => { Canvas.Undo(); UpdateUndo(); }, false);
        _redoBtn = Btn(_editBar, "redo", "다시실행", "다시 실행 (Ctrl+Y)", () => { Canvas.Redo(); UpdateUndo(); }, false);
        _editBar.Items.Add(_undoBtn);
        _editBar.Items.Add(_redoBtn);
        _editBar.Items.Add(new ToolStripSeparator());
        _editBar.Items.Add(Btn(_editBar, "fit", "화면맞춤", "창 크기에 맞추기 (Ctrl+0) · Ctrl+휠: 확대/축소", () => _host.FitZoom(), false));
        _editBar.Items.Add(new ToolStripSeparator());
        _editBar.Items.Add(Btn(_editBar, "copy", "복사", "편집한 이미지를 클립보드에 복사 (Ctrl+C)", CopyCurrent, false));
        _editBar.Items.Add(Btn(_editBar, "save", "저장", "편집 내용 저장 (Ctrl+S) · 다른 항목을 누르면 자동 저장", SaveCurrentEditsWithMsg, false));
        _editBar.Items.Add(Btn(_editBar, "saveas", "다른이름", "다른 이름으로 저장 (Ctrl+Shift+S)", SaveAs, false));
        _editBar.Items.Add(Btn(_editBar, "folder", "폴더", "저장 폴더 열기", OpenFolderOfCurrent, false));

        // ---- 히스토리 목록 ----
        _search = new TextBox { PlaceholderText = "메모·날짜 검색 (Ctrl+F)", Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(4), 0) };
        _period = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = Padding.Empty };
        _period.Items.AddRange(new object[] { "전체", "오늘", "최근 7일", "최근 30일", "★ 즐겨찾기" });
        _period.SelectedIndex = 0;
        var filterRow = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, Height = S(34), Padding = new Padding(S(6), S(4), S(6), 0) };
        filterRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        filterRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(96)));
        filterRow.Controls.Add(_search, 0, 0);
        filterRow.Controls.Add(_period, 1, 0);
        _projectFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };
        var projRow = new Panel { Dock = DockStyle.Top, Height = S(34), Padding = new Padding(S(6), S(4), S(6), 0) };
        projRow.Controls.Add(_projectFilter);
        _projectFilter.SelectedIndexChanged += (_, _) => { if (!_projectComboBusy) RefreshList(); };
        _search.TextChanged += (_, _) => RefreshList();
        _period.SelectedIndexChanged += (_, _) => RefreshList();

        _list = new ListBox
        {
            Dock = DockStyle.Fill,
            DrawMode = DrawMode.OwnerDrawVariable,
            SelectionMode = SelectionMode.MultiExtended,
            IntegralHeight = false,
            BorderStyle = BorderStyle.None
        };
        _list.MeasureItem += (_, e) => e.ItemHeight = _list.Items[e.Index] is DayHeader ? S(32) : S(90);
        _list.DrawItem += ListDrawItem;
        _list.SelectedIndexChanged += ListSelectionChanged;
        _list.MouseDown += ListMouseDown;
        _list.MouseMove += ListMouseMove;
        _list.MouseUp += (_, _) => _dragArmed = false;
        _list.DoubleClick += (_, _) => OpenWithDefaultApp();
        _list.KeyDown += ListKeyDown;
        _list.Resize += (_, _) => _list.Invalidate();

        _countLabel = new Label { Dock = DockStyle.Bottom, Height = S(28), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(S(8), 0, 0, 0), ForeColor = Color.DimGray };

        var leftPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.ListBack };
        leftPanel.Controls.Add(_list);
        leftPanel.Controls.Add(new Panel { Dock = DockStyle.Top, Height = S(4) });
        leftPanel.Controls.Add(projRow);
        leftPanel.Controls.Add(filterRow);
        leftPanel.Controls.Add(_countLabel);

        _listMenu = new ContextMenuStrip { Font = Font, Renderer = new FreshRenderer() };
        _listMenu.Items.Add("클립보드에 복사", null, (_, _) => CopySelectedFiles());
        _listMenu.Items.Add("기본 프로그램으로 열기", null, (_, _) => OpenWithDefaultApp());
        _listMenu.Items.Add("폴더에서 보기", null, (_, _) => OpenFolderOfCurrent());
        _listMenu.Items.Add("다른 이름으로 저장…", null, (_, _) => SaveAs());
        _listMenu.Items.Add(new ToolStripSeparator());
        _listMenu.Items.Add(new ToolStripMenuItem("메모 쓰기…", null, (_, _) => EditMemo()) { ShortcutKeyDisplayString = "F2" });
        _favItem = new ToolStripMenuItem("즐겨찾기", null, (_, _) => ToggleFavorite());
        _listMenu.Items.Add(_favItem);
        var projMenu = new ToolStripMenuItem("프로젝트 지정");
        projMenu.DropDownItems.Add("(없음)");
        _listMenu.Items.Add(projMenu);
        _listMenu.Items.Add(new ToolStripSeparator());
        _listMenu.Items.Add("선택한 것 합치기…", null, (_, _) => MergeSelected());
        _listMenu.Items.Add(new ToolStripSeparator());
        _listMenu.Items.Add(new ToolStripMenuItem("삭제 (휴지통)", null, (_, _) => DeleteSelected()) { ShortcutKeyDisplayString = "Del" });
        _listMenu.Opening += (_, _) =>
        {
            var sel = SelectedEntries();
            _favItem.Checked = sel.Count > 0 && sel.All(x => x.Favorite);
            projMenu.DropDownItems.Clear();
            var names = new List<string> { "" };
            names.AddRange(_settings.Projects);
            foreach (var name in names)
            {
                var n = name;
                var it = new ToolStripMenuItem(n == "" ? "(없음)" : n, null, (_, _) => AssignProject(n))
                {
                    Checked = sel.Count > 0 && sel.All(x => (x.Project ?? "") == n)
                };
                projMenu.DropDownItems.Add(it);
            }
            projMenu.DropDownItems.Add(new ToolStripSeparator());
            projMenu.DropDownItems.Add("새 프로젝트…", null, (_, _) =>
            {
                var nn = Prompt.Show(this, "새 프로젝트", "프로젝트 이름", "")?.Trim();
                if (string.IsNullOrEmpty(nn)) return;
                if (!_settings.Projects.Contains(nn)) { _settings.Projects.Add(nn); _settings.Save(); ReloadProjects(); }
                AssignProject(nn);
            });
        };

        // ---- 편집 영역 ----
        _host = new CanvasHost { Dock = DockStyle.Fill, Font = new Font("Malgun Gothic", 11f) };
        Canvas.ImageEdited += (_, _) => UpdateUndo();
        Canvas.CalibrateLineDrawn += OnCalibrate;
        Canvas.ColorPicked += c =>
        {
            SetColor(c);
            AddPalette(c);
            ShowMsg($"색을 찍었습니다: {Hex(c)} (그리기 색으로 설정 · HEX 복사 · 팔레트 저장)");
        };
        Canvas.NeedCalibration += () => MessageBox.Show(this,
            "스케일바를 넣으려면 먼저 [축척 설정]으로 길이를 아는 곳에 선을 긋고 실제 길이를 입력하세요.\n(예: 도면의 스케일바, 치수, 지도 축척 막대)",
            "축척 설정 필요", MessageBoxButtons.OK, MessageBoxIcon.Information);
        Canvas.ZoomChanged += (_, _) => _stZoom.Text = $"{Canvas.Zoom * 100:0}%";

        _split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, SplitterWidth = S(5) };
        _split.Panel1.Controls.Add(leftPanel);
        _split.Panel2.Controls.Add(_host);
        _split.Panel2.Controls.Add(_toolBar);

        // ---- 상태 표시줄 ----
        var status = new StatusStrip { Font = _smallFont, SizingGrip = true, Renderer = new FreshRenderer(), BackColor = Color.White };
        _stInfo = new ToolStripStatusLabel { TextAlign = ContentAlignment.MiddleLeft };
        _stMsg = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.MintDark };
        _stZoom = new ToolStripStatusLabel("100%") { AutoSize = false, Width = S(64) };
        var stVer = new ToolStripStatusLabel($"모아캡처 {Updater.CurrentText}") { ForeColor = Theme.SubText };
        status.Items.AddRange(new ToolStripItem[] { _stInfo, _stMsg, _stZoom, stVer });
        _msgTimer.Tick += (_, _) => { _stMsg.Text = ""; _msgTimer.Stop(); };

        Controls.Add(_split);
        Controls.Add(_editBar);
        Controls.Add(_capBar);
        Controls.Add(status);

        // ---- 트레이 ----
        var trayMenu = new ContextMenuStrip { Font = Font, Renderer = new FreshRenderer(), ImageScalingSize = new Size(S(22), S(22)) };
        _trayItems[CaptureKind.Region] = TrayItem(trayMenu, "영역 지정 캡처", CaptureKind.Region);
        _trayItems[CaptureKind.Window] = TrayItem(trayMenu, "창 캡처", CaptureKind.Window);
        _trayItems[CaptureKind.Full] = TrayItem(trayMenu, "전체 화면 캡처", CaptureKind.Full);
        _trayItems[CaptureKind.Delay] = TrayItem(trayMenu, "지연 캡처", CaptureKind.Delay);
        _trayItems[CaptureKind.Repeat] = TrayItem(trayMenu, "직전 영역 다시 캡처", CaptureKind.Repeat);
        _trayItems[CaptureKind.Scroll] = TrayItem(trayMenu, "스크롤 캡처", CaptureKind.Scroll);
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add(new ToolStripMenuItem("모아캡처 열기", null, (_, _) => ShowFromTray()) { Font = _boldFont });
        trayMenu.Items.Add("설정…", null, (_, _) => OpenSettings());
        trayMenu.Items.Add($"업데이트 확인 (지금 {Updater.CurrentText})", null, (_, _) => _ = CheckUpdate(false));
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("종료", null, (_, _) => ExitApp());
        _tray = new NotifyIcon { Icon = new Icon(Icon, SystemInformation.SmallIconSize), Text = $"모아캡처 {Updater.CurrentText}", Visible = true, ContextMenuStrip = trayMenu };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
        _tray.BalloonTipClicked += (_, _) =>
        {
            ShowFromTray();
            if (_pendingUpdate != null && !_updating) _ = DoUpdate(_pendingUpdate);
        };

        // 업데이트 확인: 켠 뒤 10초 후, 그다음 12시간마다
        _updateTimer.Interval = 10_000;
        _updateTimer.Tick += (_, _) =>
        {
            _updateTimer.Interval = 12 * 60 * 60 * 1000;
            if (_settings.AutoCheckUpdate) _ = CheckUpdate(true);
        };
        _updateTimer.Start();

        // 기본 앱 설정이 바뀌었을 수 있으니 1분마다 Win+Shift+S 가로채기 여부를 다시 맞춤
        _hookCheckTimer.Interval = 60_000;
        _hookCheckTimer.Tick += (_, _) => ApplyKeyHook();
        _hookCheckTimer.Start();
        Activated += (_, _) => ApplyKeyHook();

        // 자동 실행 경로를 지금 설치된 파일로 맞춤 (예전 위치의 옛 버전이 켜지는 것 방지)
        if (_settings.StartWithWindows) _settings.ApplyStartup();

        // 1.6.0 처음 실행: 기본 캡처 프로그램으로 쓰기
        if (!_settings.DefaultCaptureSetupDone)
        {
            var once = new System.Windows.Forms.Timer { Interval = 1500 };
            once.Tick += (_, _) => { once.Stop(); once.Dispose(); FirstRunDefaultCapture(); };
            once.Start();
        }

        // ---- 밝은 테마 ----
        BackColor = Color.White;
        _capBar.BackColor = Theme.TopBar;
        _editBar.BackColor = Theme.EditBar;
        _toolBar.BackColor = Theme.ToolBar;
        _split.BackColor = Theme.Line;
        _split.Panel1.BackColor = Theme.ListBack;
        _split.Panel2.BackColor = Theme.Canvas;
        _list.BackColor = Theme.ListBack;
        _countLabel.ForeColor = Theme.SubText;
        _countLabel.BackColor = Theme.Header;
        foreach (var c in new Control[] { filterRow, projRow }) c.BackColor = Theme.ListBack;
        _search.BorderStyle = BorderStyle.FixedSingle;
        _period.FlatStyle = FlatStyle.Flat;
        _projectFilter.FlatStyle = FlatStyle.Flat;

        // ---- 설정 반영 ----
        SetColor(Color.FromArgb(_settings.PenColor));
        _widthCombo.SelectedItem = _settings.PenWidth.ToString();
        if (_widthCombo.SelectedIndex < 0) _widthCombo.SelectedIndex = 2;
        _fontCombo.SelectedItem = _settings.FontSize.ToString();
        if (_fontCombo.SelectedIndex < 0) _fontCombo.SelectedIndex = 3;
        SelectTool(Enum.IsDefined(typeof(EditTool), _settings.LastTool) ? (EditTool)_settings.LastTool : EditTool.Rectangle);

        var saved = new Rectangle(_settings.WinX, _settings.WinY, _settings.WinW, _settings.WinH);
        if (_settings.WinW > 200 && Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(saved)))
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = saved;
        }
        else
        {
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(S(1360), S(880));
        }
        if (_settings.WinMax) WindowState = FormWindowState.Maximized;

        UpdateHotkeyTexts();
        ReloadProjects();
        RefreshList();
        UpdateUndo();
        UpdateInfo();
    }

    // =====================================================================
    // 창 / 트레이
    // =====================================================================

    protected override void SetVisibleCore(bool value)
    {
        if (!_allowShow)
        {
            value = false;
            if (!IsHandleCreated) CreateHandle();
        }
        base.SetVisibleCore(value);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            _split.Panel1MinSize = S(200);
            _split.SplitterDistance = _settings.SplitterPos > 150 ? Math.Max(_settings.SplitterPos, S(320)) : S(330);
        }
        catch { }
        SelectFirstEntry();
        if (_current != null) _host.FitZoom();
    }

    public void ShowFromTray()
    {
        _allowShow = true;
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        if (_fitPending) { _fitPending = false; _host.FitZoom(); }
        Activate();
        BringToFront();
        Native.SetForegroundWindow(Handle);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RegisterHotkeys();
        ApplyKeyHook();
        _keyHook.Triggered -= OnKeyHook;
        _keyHook.Triggered += OnKeyHook;
        if (CaptureOnStart)
        {
            CaptureOnStart = false;
            BeginInvoke(new Action(CaptureFromShell));
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_exiting && e.CloseReason == CloseReason.UserClosing && _settings.CloseToTray)
        {
            e.Cancel = true;
            SaveCurrentEdits();
            SaveWindowState();
            Hide();
            if (!_trayTipShown)
            {
                _trayTipShown = true;
                _tray.ShowBalloonTip(3000, "모아캡처는 계속 실행 중입니다",
                    $"트레이 아이콘이나 단축키({HotkeyUtil.ToText((Keys)_settings.HotkeyRegion)})로 캡처하세요.", ToolTipIcon.Info);
            }
            return;
        }
        SaveCurrentEdits();
        SaveWindowState();
        for (int i = 1; i <= 6; i++) Native.UnregisterHotKey(Handle, i);
        _tray.Visible = false;
        base.OnFormClosing(e);
    }

    private void SaveWindowState()
    {
        if (!_allowShow) { _settings.Save(); return; }
        var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        _settings.WinX = b.X; _settings.WinY = b.Y; _settings.WinW = b.Width; _settings.WinH = b.Height;
        _settings.WinMax = WindowState == FormWindowState.Maximized;
        _settings.SplitterPos = _split.SplitterDistance;
        _settings.LastTool = (int)Canvas.Tool;
        _settings.Save();
    }

    private void ExitApp()
    {
        _exiting = true;
        _keyHook.Dispose();
        Close();
        if (!IsDisposed) Application.Exit();
    }

    // =====================================================================
    // 단축키
    // =====================================================================

    private void FirstRunDefaultCapture()
    {
        _settings.DefaultCaptureSetupDone = true;
        _settings.StartWithWindows = true;   // 기본 캡처 프로그램이면 항상 켜져 있어야 키를 받을 수 있음
        _settings.ApplyStartup();
        _settings.Save();
        var ans = MessageBox.Show(Visible ? this : null,
            "이제 PrtScn 키나 Win+Shift+S 를 누르면 모아캡처 영역 캡처가 열립니다.\n" +
            "(Windows 를 켤 때 모아캡처도 자동으로 켜지도록 했습니다. 설정에서 바꿀 수 있어요.)\n\n" +
            "Windows 설정의 '기본 앱'에서도 캡처 도구(ms-screenclip) 대신 모아캡처를 고르시겠어요?\n" +
            "[예]를 누르면 설정 화면이 열립니다. MS-SCREENCLIP 항목을 눌러 '모아캡처'를 고르세요.",
            "모아캡처를 기본 캡처 프로그램으로", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (ans == DialogResult.Yes) ShellIntegration.OpenDefaultAppsSettings();
    }

    private void OnKeyHook(bool winShiftS)
    {
        if (!IsHandleCreated || IsDisposed) return;
        if (winShiftS)
        {
            // Windows 가 캡처 도구도 같이 띄우는 경우가 있어서, 새로 뜬 캡처 도구 화면은 닫음
            ShellIntegration.CloseFreshSnippingOverlay();
        }
        BeginInvoke(new Action(CaptureFromShell));
        if (winShiftS && !_settings.WinShiftSHintShown)
        {
            _settings.WinShiftSHintShown = true;
            _settings.Save();
            BeginInvoke(new Action(() => _tray?.ShowBalloonTip(10000, "Win+Shift+S",
                "Windows 캡처 도구가 같이 뜬다면: 설정 → 'Windows 기본 앱에서 모아캡처로 설정'에서 MS-SCREENCLIP 을 모아캡처로 바꿔 주세요.",
                ToolTipIcon.Info)));
        }
    }

    /// <summary>PrtScn · Win+Shift+S 가로채기 켜기/끄기</summary>
    private void ApplyKeyHook()
    {
        try
        {
            // 기본 앱(ms-screenclip)이 모아캡처면 Windows 가 Win+Shift+S 를 모아캡처로 보내 주므로 가로채지 않음
            bool winShiftS = _settings.HookWinShiftS && !ShellIntegration.IsDefaultForScreenClip();
            _keyHook.Update(_settings.HookPrintScreen, winShiftS);
            if ((_settings.HookPrintScreen || _settings.HookWinShiftS) && !_keyHook.Active)
                ErrorReport.Log(new InvalidOperationException("키보드 훅 설치 실패"));
        }
        catch (Exception ex) { ErrorReport.Log(ex); }
    }

    private void RegisterHotkeys()
    {
        if (!IsHandleCreated) return;
        for (int i = 1; i <= 6; i++) Native.UnregisterHotKey(Handle, i);
        var failed = new List<string>();
        void Reg(int id, int keys)
        {
            if (keys == 0) return;
            var k = (Keys)keys;
            if (!Native.RegisterHotKey(Handle, id, HotkeyUtil.Modifiers(k), HotkeyUtil.VirtualKey(k)))
                failed.Add(HotkeyUtil.ToText(k));
        }
        Reg(1, _settings.HotkeyRegion);
        Reg(2, _settings.HotkeyWindow);
        Reg(3, _settings.HotkeyFull);
        Reg(4, _settings.HotkeyDelay);
        Reg(5, _settings.HotkeyRepeat);
        Reg(6, _settings.HotkeyScroll);
        if (failed.Count > 0)
            _tray?.ShowBalloonTip(5000, "단축키 등록 실패",
                $"{string.Join(", ", failed)} 은(는) 다른 프로그램이 사용 중입니다. 설정에서 바꿔 주세요.", ToolTipIcon.Warning);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Native.WM_HOTKEY)
        {
            var kind = m.WParam.ToInt32() switch
            {
                1 => CaptureKind.Region,
                2 => CaptureKind.Window,
                3 => CaptureKind.Full,
                4 => CaptureKind.Delay,
                6 => CaptureKind.Scroll,
                _ => CaptureKind.Repeat
            };
            _ = StartCapture(kind);
            return;
        }
        base.WndProc(ref m);
    }

    private int HotkeyOf(CaptureKind k) => k switch
    {
        CaptureKind.Region => _settings.HotkeyRegion,
        CaptureKind.Window => _settings.HotkeyWindow,
        CaptureKind.Full => _settings.HotkeyFull,
        CaptureKind.Delay => _settings.HotkeyDelay,
        CaptureKind.Scroll => _settings.HotkeyScroll,
        _ => _settings.HotkeyRepeat
    };

    private void UpdateHotkeyTexts()
    {
        var names = new Dictionary<CaptureKind, string>
        {
            [CaptureKind.Region] = "영역 지정 캡처",
            [CaptureKind.Window] = "창 캡처 (창을 클릭)",
            [CaptureKind.Full] = "전체 화면 캡처",
            [CaptureKind.Delay] = $"{_settings.DelaySeconds}초 후 캡처 (메뉴·툴팁 캡처용)",
            [CaptureKind.Repeat] = "직전에 지정한 영역을 다시 캡처",
            [CaptureKind.Scroll] = "스크롤 캡처: 영역을 지정하면 자동으로 내리며 긴 화면을 한 장으로"
        };
        foreach (var (k, btn) in _capButtons)
        {
            var hk = HotkeyOf(k);
            btn.ToolTipText = names[k] + (hk != 0 ? $"  [{HotkeyUtil.ToText((Keys)hk)}]" : "");
        }
        foreach (var (k, item) in _trayItems)
        {
            var hk = HotkeyOf(k);
            item.ShortcutKeyDisplayString = hk != 0 ? HotkeyUtil.ToText((Keys)hk) : "";
        }
        var r = HotkeyOf(CaptureKind.Region);
        _host.HintText = r != 0
            ? $"{HotkeyUtil.ToText((Keys)r)} 를 누르거나 위의 [영역 지정] 버튼으로 캡처하세요.\n\n캡처한 이미지는 왼쪽 목록에 날짜별로 모입니다."
            : "위의 [영역 지정] 버튼으로 캡처하세요.";
        _host.Invalidate();
    }

    // =====================================================================
    // 캡처
    // =====================================================================

    private async Task StartCapture(CaptureKind kind)
    {
        if (_capturing) return;
        _capturing = true;
        bool wasVisible = Visible && WindowState != FormWindowState.Minimized;
        try
        {
            Canvas.CommitText();
            if (wasVisible && _settings.HideWindowWhileCapturing)
            {
                Hide();
                await Task.Delay(300);
            }
            else await Task.Delay(150); // 트레이 메뉴가 닫힐 시간

            if (kind == CaptureKind.Delay)
            {
                using var cd = new CountdownForm(_settings.DelaySeconds);
                cd.Show();
                for (int n = _settings.DelaySeconds; n > 0; n--)
                {
                    cd.Number = n;
                    cd.Refresh();
                    await Task.Delay(1000);
                }
                cd.Hide();
                await Task.Delay(120);
            }

            var vs = CaptureService.VirtualScreen;
            Bitmap result = null;
            string kindName = "";

            if (kind == CaptureKind.Repeat && _settings.LastRegion is { Length: 4 } lr)
            {
                var r = new Rectangle(lr[0], lr[1], lr[2], lr[3]);
                r.Intersect(vs);
                if (r.Width > 1 && r.Height > 1)
                {
                    result = CaptureService.CaptureScreen(r);
                    kindName = "직전 영역";
                }
            }

            if (result == null && kind == CaptureKind.Full)
            {
                var r = _settings.FullScreenAllMonitors ? vs : Screen.FromPoint(Cursor.Position).Bounds;
                result = CaptureService.CaptureScreen(r);
                kindName = "전체 화면";
            }
            else if (result == null)
            {
                bool winMode = kind is CaptureKind.Window or CaptureKind.Scroll;
                var windows = winMode ? Native.GetVisibleWindowRects() : new List<Rectangle>();
                using var full = CaptureService.CaptureScreen(vs);
                using var overlay = new RegionSelectForm(full, vs, winMode ? SelectMode.Window : SelectMode.Region, windows);
                if (kind == CaptureKind.Scroll)
                    overlay.CustomHint = "스크롤할 부분을 드래그하거나 창을 클릭하세요 → 자동으로 내리며 이어 붙입니다 (ESC: 멈춤)";
                var dr = overlay.ShowDialog();
                if (overlay.PickedColors.Count > 0)
                {
                    foreach (var c in overlay.PickedColors) _settings.AddPaletteColor(c);
                    _settings.Save();
                }
                if (dr == DialogResult.OK)
                {
                    var r = overlay.Result;
                    var screenRect = new Rectangle(r.X + vs.X, r.Y + vs.Y, r.Width, r.Height);
                    if (kind == CaptureKind.Scroll)
                    {
                        await Task.Delay(200); // 오버레이가 사라질 시간
                        result = await ScrollCapture.RunAsync(screenRect, DeviceDpi / 96f);
                        kindName = "스크롤";
                        string why = ScrollCapture.LastEndReason switch
                        {
                            "nomatch" => "화면이 이어지지 않아 여기까지 붙였습니다 (움직이는 광고·애니메이션이 있으면 생길 수 있음)",
                            "ESC" => "ESC로 멈춘 곳까지 붙였습니다",
                            "max" => "최대 길이(30,000px)에 도달해 멈췄습니다",
                            _ => ""
                        };
                        if (why != "") _tray.ShowBalloonTip(3000, "스크롤 캡처", why, ToolTipIcon.Info);
                    }
                    else
                    {
                        result = CaptureService.Crop(full, r);
                        kindName = kind switch { CaptureKind.Window => "창", CaptureKind.Delay => "지연", _ => "영역" };
                        _settings.LastRegion = new[] { screenRect.X, screenRect.Y, screenRect.Width, screenRect.Height };
                        _settings.Save();
                    }
                }
            }

            if (result == null)
            {
                if (wasVisible) ShowFromTray();
                return;
            }
            AddToHistory(result, kindName, wasVisible, _settings.AutoCopy);
        }
        catch (Exception ex)
        {
            if (wasVisible) ShowFromTray();
            ErrorReport.Show(ex);
        }
        finally
        {
            _capturing = false;
        }
    }

    /// <summary>새 이미지를 히스토리에 저장하고 선택 (bmp 는 여기서 해제)</summary>
    private void AddToHistory(Bitmap bmp, string kind, bool wasVisible, bool copy)
    {
        HistoryEntry entry;
        try
        {
            entry = _store.Add(bmp, kind, _settings.ImageFormat, _settings.CurrentProject);
        }
        catch (Exception ex)
        {
            bmp.Dispose();
            if (wasVisible) ShowFromTray();
            MessageBox.Show(this, "이미지를 저장하지 못했습니다.\n" + _store.Root + "\n\n" + ex.Message, "모아캡처", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (copy) CaptureService.CopyToClipboard(bmp);
        bmp.Dispose();

        SaveCurrentEdits();
        if (_period.SelectedIndex != 0 || _search.Text.Length > 0 || !ProjectFilterMatches(entry))
        {
            _suppressSelect = true;
            _search.Text = "";
            _period.SelectedIndex = 0;
            _projectComboBusy = true;
            _projectFilter.SelectedIndex = 0;
            _projectComboBusy = false;
            _suppressSelect = false;
        }
        RefreshList();
        SelectEntry(entry);

        string msg = copy ? "저장하고 클립보드에 복사했습니다" : "저장했습니다";
        ShowMsg($"{msg} · {entry.RelPath}");
        if (_settings.OpenEditorAfterCapture || wasVisible) ShowFromTray();
        else _tray.ShowBalloonTip(2000, "캡처 완료", $"{entry.Width}×{entry.Height} · {msg}", ToolTipIcon.Info);
    }

    private void PasteFromClipboard()
    {
        try
        {
            if (Clipboard.ContainsImage())
            {
                using var img = Clipboard.GetImage();
                if (img == null) return;
                var bmp = new Bitmap(img.Width, img.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                    g.DrawImage(img, new Rectangle(0, 0, img.Width, img.Height), 0, 0, img.Width, img.Height, GraphicsUnit.Pixel);
                AddToHistory(bmp, "붙여넣기", true, false);
            }
            else if (Clipboard.ContainsFileDropList())
            {
                ImportPaths(Clipboard.GetFileDropList().Cast<string>());
            }
            else ShowMsg("클립보드에 이미지가 없습니다");
        }
        catch (Exception ex) { ShowMsg("붙여넣기 실패: " + ex.Message); }
    }

    private void ImportFiles()
    {
        using var d = new OpenFileDialog
        {
            Filter = "이미지|*.png;*.jpg;*.jpeg;*.bmp;*.gif|모든 파일|*.*",
            Multiselect = true,
            Title = "목록에 추가할 이미지"
        };
        if (d.ShowDialog(this) == DialogResult.OK) ImportPaths(d.FileNames);
    }

    private void ImportPaths(IEnumerable<string> paths)
    {
        int n = 0;
        foreach (var p in paths)
        {
            var ext = Path.GetExtension(p).ToLowerInvariant();
            if (ext is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif")) continue;
            var bmp = HistoryStore.LoadBitmap(p);
            if (bmp == null) continue;
            AddToHistory(bmp, "가져오기", true, false);
            n++;
        }
        if (n == 0) ShowMsg("가져올 수 있는 이미지가 없습니다");
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        e.Effect = !_internalDrag && e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        if (_internalDrag) return;
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files) ImportPaths(files);
    }

    // =====================================================================
    // 히스토리 목록
    // =====================================================================

    private void RefreshList()
    {
        if (_list == null) return;
        string q = _search.Text.Trim();
        var today = DateTime.Today;
        IEnumerable<HistoryEntry> items = _store.Entries;
        items = _period.SelectedIndex switch
        {
            1 => items.Where(e => e.CreatedAt >= today),
            2 => items.Where(e => e.CreatedAt >= today.AddDays(-6)),
            3 => items.Where(e => e.CreatedAt >= today.AddDays(-29)),
            4 => items.Where(e => e.Favorite),
            _ => items
        };
        items = items.Where(ProjectFilterMatches);
        if (q.Length > 0)
            items = items.Where(e =>
                (e.Project ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (e.Memo ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.Kind.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                e.CreatedAt.ToString("yyyy-MM-dd HH:mm").Contains(q) ||
                e.CreatedAt.ToString("M월 d일", Ko).Contains(q) ||
                Path.GetFileName(e.RelPath).Contains(q, StringComparison.OrdinalIgnoreCase));

        bool prev = _suppressSelect;
        _suppressSelect = true;
        int top = _list.TopIndex;
        _list.BeginUpdate();
        _list.Items.Clear();
        DateTime? lastDay = null;
        int count = 0;
        foreach (var e in items)
        {
            if (lastDay != e.CreatedAt.Date)
            {
                lastDay = e.CreatedAt.Date;
                _list.Items.Add(new DayHeader(lastDay.Value));
            }
            _list.Items.Add(e);
            count++;
        }
        if (_current != null)
        {
            int idx = _list.Items.IndexOf(_current);
            if (idx >= 0) _list.SetSelected(idx, true);
        }
        if (top < _list.Items.Count) _list.TopIndex = top;
        _list.EndUpdate();
        _suppressSelect = prev;

        _countLabel.Text = count == _store.Entries.Count
            ? $"캡처 {count}개  ·  {_store.Root}"
            : $"{count}개 표시 / 전체 {_store.Entries.Count}개";
    }

    private List<HistoryEntry> SelectedEntries() => _list.SelectedItems.OfType<HistoryEntry>().ToList();

    private void SelectEntry(HistoryEntry e)
    {
        int idx = _list.Items.IndexOf(e);
        _suppressSelect = true;
        _list.ClearSelected();
        if (idx >= 0)
        {
            _list.SetSelected(idx, true);
            // 날짜 머리글까지 보이도록
            if (idx > 0 && _list.Items[idx - 1] is DayHeader && _list.TopIndex >= idx) _list.TopIndex = idx - 1;
        }
        _suppressSelect = false;
        LoadEntry(e);
    }

    private void SelectFirstEntry()
    {
        var first = _list.Items.OfType<HistoryEntry>().FirstOrDefault();
        if (first != null && _current == null) SelectEntry(first);
    }

    private void ListSelectionChanged(object sender, EventArgs e)
    {
        if (_suppressSelect) return;
        if (_list.SelectedItems.Count == 1 && _list.SelectedItem is DayHeader)
        {
            int i = _list.SelectedIndex;
            if (i + 1 < _list.Items.Count && _list.Items[i + 1] is HistoryEntry next)
            {
                SelectEntry(next);
            }
            return;
        }
        var sel = SelectedEntries();
        if (sel.Count == 1 && sel[0] != _current) LoadEntry(sel[0]);
        else if (sel.Count > 1) ShowMsg($"{sel.Count}개 선택됨 · 끌어서 다른 프로그램에 넣거나 Del 로 삭제");
    }

    private void LoadEntry(HistoryEntry e)
    {
        SaveCurrentEdits();
        var bmp = HistoryStore.LoadBitmap(e.FullPath);
        if (bmp == null)
        {
            ShowMsg("파일을 열 수 없습니다: " + e.FullPath);
            return;
        }
        _current = e;
        Canvas.SetImage(bmp);
        Canvas.PxPerUnit = e.ScalePx;
        Canvas.Unit = string.IsNullOrEmpty(e.ScaleUnit) ? "m" : e.ScaleUnit;
        _host.AutoScrollPosition = Point.Empty;
        _host.FitZoom();
        if (!Visible) _fitPending = true;
        UpdateUndo();
        UpdateInfo();
    }

    private Image GetThumb(HistoryEntry e)
    {
        if (_thumbs.TryGetValue(e.Id, out var img)) return img;
        if (_thumbs.Count > 400)
        {
            foreach (var t in _thumbs.Values) t?.Dispose();
            _thumbs.Clear();
        }
        img = _store.LoadThumb(e);
        _thumbs[e.Id] = img;
        return img;
    }

    private void DropThumb(HistoryEntry e)
    {
        if (_thumbs.Remove(e.Id, out var img)) img?.Dispose();
    }

    private void ListDrawItem(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _list.Items.Count) return;
        var g = e.Graphics;
        var b = e.Bounds;
        var item = _list.Items[e.Index];

        if (item is DayHeader h)
        {
            using var hb = new SolidBrush(Theme.Header);
            g.FillRectangle(hb, b);
            TextRenderer.DrawText(g, h.ToString(), _boldFont, new Rectangle(b.X + S(10), b.Y, b.Width - S(10), b.Height),
                Theme.MintDark, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            return;
        }

        var en = (HistoryEntry)item;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using (var bg = new SolidBrush(selected ? Theme.Selected : Theme.ListBack))
            g.FillRectangle(bg, b);
        if (selected)
        {
            using var sb = new SolidBrush(Theme.Mint);
            g.FillRectangle(sb, b.X, b.Y, S(4), b.Height);
        }

        var box = new Rectangle(b.X + S(12), b.Y + S(8), S(120), b.Height - S(16));
        var th = GetThumb(en);
        if (th != null)
        {
            float sc = Math.Min((float)box.Width / th.Width, (float)box.Height / th.Height);
            if (sc > 1) sc = 1;
            int w = Math.Max(1, (int)(th.Width * sc)), hh = Math.Max(1, (int)(th.Height * sc));
            var r = new Rectangle(box.X + (box.Width - w) / 2, box.Y + (box.Height - hh) / 2, w, hh);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(th, r, 0, 0, th.Width, th.Height, GraphicsUnit.Pixel);
            using var bp = new Pen(Theme.Line);
            g.DrawRectangle(bp, r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1);
        }

        int x = box.Right + S(10);
        int tw = b.Right - x - S(6);
        int lh = S(22);
        int y = b.Y + S(9);
        string time = en.CreatedAt.ToString("tt h:mm:ss", Ko);
        TextRenderer.DrawText(g, time, _boldFont, new Rectangle(x, y, tw, lh), Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        if (en.Favorite)
        {
            var tsz = TextRenderer.MeasureText(time, _boldFont);
            TextRenderer.DrawText(g, "★", _boldFont, new Point(x + tsz.Width - S(2), y), Color.FromArgb(240, 170, 0));
        }
        TextRenderer.DrawText(g, $"{en.Width}×{en.Height} · {en.Kind}", _smallFont, new Rectangle(x, y + lh, tw, lh),
            Theme.SubText, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        int mx = x;
        if (!string.IsNullOrEmpty(en.Project))
        {
            var tag = "▣ " + en.Project;
            var tsz = TextRenderer.MeasureText(g, tag, _smallFont, new Size(tw, lh), TextFormatFlags.NoPadding);
            int tagW = Math.Min(tsz.Width, string.IsNullOrEmpty(en.Memo) ? tw : tw * 2 / 3);
            TextRenderer.DrawText(g, tag, _smallFont, new Rectangle(mx, y + lh * 2, tagW, lh),
                Theme.MintDark, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            mx += tagW + S(6);
        }
        if (!string.IsNullOrEmpty(en.Memo))
            TextRenderer.DrawText(g, en.Memo, _smallFont, new Rectangle(mx, y + lh * 2, x + tw - mx, lh),
                Color.FromArgb(40, 130, 230), TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        using var lp = new Pen(Theme.Line);
        g.DrawLine(lp, b.X, b.Bottom - 1, b.Right, b.Bottom - 1);
    }

    private void ListMouseDown(object sender, MouseEventArgs e)
    {
        int idx = _list.IndexFromPoint(e.Location);
        if (e.Button == MouseButtons.Right)
        {
            if (idx >= 0 && _list.Items[idx] is HistoryEntry en)
            {
                if (!_list.GetSelected(idx))
                {
                    _list.ClearSelected();
                    _list.SetSelected(idx, true);
                }
                _listMenu.Show(_list, e.Location);
            }
            return;
        }
        _dragArmed = e.Button == MouseButtons.Left && idx >= 0 && _list.Items[idx] is HistoryEntry;
        _dragStart = e.Location;
    }

    private void ListMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragArmed || e.Button != MouseButtons.Left) return;
        var ds = SystemInformation.DragSize;
        if (Math.Abs(e.X - _dragStart.X) < ds.Width && Math.Abs(e.Y - _dragStart.Y) < ds.Height) return;
        _dragArmed = false;
        SaveCurrentEdits();
        var files = SelectedEntries().Select(x => x.FullPath).Where(File.Exists).ToArray();
        if (files.Length == 0) return;
        // 파일로 끌어다 놓기: 한글·파워포인트·카톡·탐색기 등
        var data = new DataObject(DataFormats.FileDrop, files);
        _internalDrag = true;
        try { _list.DoDragDrop(data, DragDropEffects.Copy); }
        finally { _internalDrag = false; }
    }

    private void ListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete) { DeleteSelected(); e.Handled = true; }
        else if (e.KeyCode == Keys.F2) { EditMemo(); e.Handled = true; }
        else if (e.KeyCode == Keys.Enter) { OpenWithDefaultApp(); e.Handled = true; }
    }

    private void DeleteSelected()
    {
        var sel = SelectedEntries();
        if (sel.Count == 0) return;
        if (MessageBox.Show(this, $"선택한 캡처 {sel.Count}개를 삭제할까요?\n(파일은 휴지통으로 이동합니다)", "삭제",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int firstIdx = _list.SelectedIndices.Cast<int>().DefaultIfEmpty(0).Min();
        if (_current != null && sel.Contains(_current))
        {
            _current = null;
            Canvas.SetImage(null);
            _host.Invalidate();
        }
        foreach (var en in sel) DropThumb(en);
        _store.Delete(sel);
        RefreshList();
        UpdateInfo();
        UpdateUndo();
        // 다음 항목 선택
        var next = _list.Items.Cast<object>().Skip(Math.Max(0, firstIdx - 1)).OfType<HistoryEntry>().FirstOrDefault()
                   ?? _list.Items.OfType<HistoryEntry>().LastOrDefault();
        if (next != null) SelectEntry(next);
        ShowMsg($"{sel.Count}개를 휴지통으로 옮겼습니다");
    }

    private void EditMemo()
    {
        var sel = SelectedEntries();
        if (sel.Count == 0) return;
        var v = Prompt.Show(this, "메모", sel.Count == 1 ? "이 캡처에 붙일 메모 (검색할 수 있습니다)" : $"{sel.Count}개 캡처에 붙일 메모",
            sel.Count == 1 ? sel[0].Memo : "");
        if (v == null) return;
        foreach (var en in sel) en.Memo = v.Trim();
        _store.Save();
        _list.Invalidate();
    }

    private void ToggleFavorite()
    {
        var sel = SelectedEntries();
        if (sel.Count == 0) return;
        bool on = !sel.All(x => x.Favorite);
        foreach (var en in sel) en.Favorite = on;
        _store.Save();
        if (_period.SelectedIndex == 4) RefreshList();
        else _list.Invalidate();
    }

    private void CopySelectedFiles()
    {
        var sel = SelectedEntries();
        if (sel.Count == 1 && sel[0] == _current) { CopyCurrent(); return; }
        if (sel.Count == 1)
        {
            using var bmp = HistoryStore.LoadBitmap(sel[0].FullPath);
            if (bmp != null) { CaptureService.CopyToClipboard(bmp); ShowMsg("클립보드에 복사했습니다"); }
            return;
        }
        SaveCurrentEdits();
        var sc = new System.Collections.Specialized.StringCollection();
        sc.AddRange(sel.Select(x => x.FullPath).ToArray());
        Clipboard.SetFileDropList(sc);
        ShowMsg($"파일 {sel.Count}개를 복사했습니다 (탐색기·메신저에 붙여넣기)");
    }

    private void OpenWithDefaultApp()
    {
        var en = SelectedEntries().FirstOrDefault() ?? _current;
        if (en == null) return;
        SaveCurrentEdits();
        try { Process.Start(new ProcessStartInfo(en.FullPath) { UseShellExecute = true }); }
        catch (Exception ex) { ShowMsg("열 수 없습니다: " + ex.Message); }
    }

    private void OpenFolderOfCurrent()
    {
        var en = SelectedEntries().FirstOrDefault() ?? _current;
        try
        {
            if (en != null && File.Exists(en.FullPath))
                Process.Start("explorer.exe", $"/select,\"{en.FullPath}\"");
            else
                Process.Start(new ProcessStartInfo(_store.Root) { UseShellExecute = true });
        }
        catch { }
    }

    // =====================================================================
    // 편집
    // =====================================================================

    private void SaveCurrentEdits()
    {
        Canvas.CommitText();
        if (_current == null || Canvas.Image == null || !Canvas.Modified) return;
        try
        {
            _store.UpdateImage(_current, Canvas.Image);
            Canvas.MarkSaved();
            DropThumb(_current);
            _list.Invalidate();
            UpdateInfo();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "편집 내용을 저장하지 못했습니다.\n\n" + ex.Message, "모아캡처", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void SaveCurrentEditsWithMsg()
    {
        bool had = Canvas.Modified;
        SaveCurrentEdits();
        if (_current != null) ShowMsg(had ? "편집 내용을 저장했습니다" : "변경 사항이 없습니다");
    }

    private void SaveAs()
    {
        Canvas.CommitText();
        if (Canvas.Image == null) return;
        using var d = new SaveFileDialog
        {
            Filter = "PNG 이미지|*.png|JPG 이미지|*.jpg|BMP 이미지|*.bmp",
            FileName = _current != null ? Path.GetFileNameWithoutExtension(_current.RelPath) : "캡처",
            Title = "다른 이름으로 저장"
        };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            HistoryStore.SaveImage(Canvas.Image, d.FileName);
            ShowMsg("저장했습니다: " + d.FileName);
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "저장 실패"); }
    }

    private void CopyCurrent()
    {
        Canvas.CommitText();
        if (Canvas.Image == null) return;
        CaptureService.CopyToClipboard(Canvas.Image);
        ShowMsg("클립보드에 복사했습니다");
    }

    private void SetColor(Color c)
    {
        Canvas.CommitText();
        Canvas.DrawColor = c;
        _settings.PenColor = c.ToArgb();
        var old = _colorBtn.Image;
        _colorBtn.Image = Icons.ColorSwatch(c, _editBar.ImageScalingSize.Width);
        old?.Dispose();
    }

    private void SelectTool(EditTool t)
    {
        Canvas.CommitText();
        Canvas.Tool = t;
        foreach (var (k, b) in _toolButtons) b.Checked = k == t;
    }

    private void UpdateUndo()
    {
        _undoBtn.Enabled = Canvas.CanUndo;
        _redoBtn.Enabled = Canvas.CanRedo;
        if (_current != null && Canvas.Image != null)
            _stInfo.Text = $"{Canvas.Image.Width} × {Canvas.Image.Height}px" + (Canvas.Modified ? "  (편집됨)" : "");
    }

    private void UpdateInfo()
    {
        if (_current == null || Canvas.Image == null)
        {
            _stInfo.Text = "";
            Text = AppTitle;
            return;
        }
        _stInfo.Text = $"{Canvas.Image.Width} × {Canvas.Image.Height}px" + (Canvas.Modified ? "  (편집됨)" : "")
            + (_current.ScalePx > 0 ? $"  ·  축척 1 {_current.ScaleUnit} = {_current.ScalePx:0.##}px" : "");
        Text = $"{AppTitle} - {Path.GetFileName(_current.RelPath)}";
        _stZoom.Text = $"{Canvas.Zoom * 100:0}%";
    }

    private void ShowMsg(string m)
    {
        _stMsg.Text = m;
        _msgTimer.Stop();
        _msgTimer.Start();
    }

    private void OpenSettings()
    {
        ShowFromTray();
        string oldFolder = _settings.SaveFolder;
        using (var f = new SettingsForm(_settings))
            if (f.ShowDialog(this) != DialogResult.OK) return;

        _settings.Save();
        _settings.ApplyStartup();
        ApplyKeyHook();
        RegisterHotkeys();
        UpdateHotkeyTexts();

        if (!string.Equals(Path.GetFullPath(oldFolder), Path.GetFullPath(_settings.SaveFolder), StringComparison.OrdinalIgnoreCase))
        {
            SaveCurrentEdits();
            try { _store = new HistoryStore(_settings.SaveFolder); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "폴더를 사용할 수 없어 이전 폴더를 계속 씁니다.\n\n" + ex.Message, "모아캡처");
                _settings.SaveFolder = oldFolder;
                _settings.Save();
                return;
            }
            foreach (var t in _thumbs.Values) t?.Dispose();
            _thumbs.Clear();
            _current = null;
            Canvas.SetImage(null);
            RefreshList();
            SelectFirstEntry();
            UpdateInfo();
            ShowMsg("저장 폴더를 바꿨습니다: " + _settings.SaveFolder);
        }
    }

    // =====================================================================
    // 키보드
    // =====================================================================

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var focused = Control.FromChildHandle(Native.GetFocus());
        bool inText = focused is TextBoxBase || focused is ComboBox;

        switch (keyData)
        {
            case Keys.Control | Keys.S: SaveCurrentEditsWithMsg(); return true;
            case Keys.Control | Keys.Shift | Keys.S: SaveAs(); return true;
            case Keys.Control | Keys.F: _search.Focus(); _search.SelectAll(); return true;
            case Keys.Control | Keys.D0: _host.FitZoom(); return true;
            case Keys.Control | Keys.D1: Canvas.Zoom = 1f; return true;
            case Keys.Control | Keys.Oemplus: Canvas.Zoom *= 1.25f; return true;
            case Keys.Control | Keys.OemMinus: Canvas.Zoom /= 1.25f; return true;
        }
        if (!inText)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.Z: Canvas.Undo(); UpdateUndo(); return true;
                case Keys.Control | Keys.Y:
                case Keys.Control | Keys.Shift | Keys.Z: Canvas.Redo(); UpdateUndo(); return true;
                case Keys.Control | Keys.C:
                    if (_list.Focused && _list.SelectedItems.Count > 1) CopySelectedFiles(); else CopyCurrent();
                    return true;
                case Keys.Control | Keys.V: PasteFromClipboard(); return true;
                case Keys.V: SelectTool(EditTool.Move); return true;
                case Keys.P: SelectTool(EditTool.Pen); return true;
                case Keys.H: SelectTool(EditTool.Highlighter); return true;
                case Keys.R: SelectTool(EditTool.Rectangle); return true;
                case Keys.E: SelectTool(EditTool.Ellipse); return true;
                case Keys.A: SelectTool(EditTool.Arrow); return true;
                case Keys.L: SelectTool(EditTool.Line); return true;
                case Keys.T: SelectTool(EditTool.Text); return true;
                case Keys.N: SelectTool(EditTool.Number); return true;
                case Keys.M: SelectTool(EditTool.Mosaic); return true;
                case Keys.C: SelectTool(EditTool.Crop); return true;
                case Keys.B: SelectTool(EditTool.Callout); return true;
                case Keys.I: SelectTool(EditTool.Eyedropper); return true;
                case Keys.D: SelectTool(EditTool.Dimension); return true;
                case Keys.K: SelectTool(EditTool.ScaleBar); return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // =====================================================================
    // 툴바 도우미
    // =====================================================================

    private ToolStripButton AddCapButton(string icon, string text, CaptureKind kind)
    {
        var b = new ToolStripButton(text, Icons.Make(icon, _capBar.ImageScalingSize.Width))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
            TextImageRelation = TextImageRelation.ImageAboveText,
            Padding = new Padding(S(10), S(2), S(10), S(2)),
            Font = _ribbonFont
        };
        b.Click += (_, _) => _ = StartCapture(kind);
        _capBar.Items.Add(b);
        return b;
    }

    private ToolStripButton Btn(ToolStrip bar, string icon, string text, string tip, Action click, bool horizontal)
    {
        var b = new ToolStripButton(text, Icons.Make(icon, bar.ImageScalingSize.Width))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
            TextImageRelation = TextImageRelation.ImageAboveText,
            Padding = horizontal ? new Padding(S(10), S(2), S(10), S(2)) : new Padding(S(4), 0, S(4), 0),
            Font = horizontal ? _ribbonFont : bar.Font,
            ToolTipText = tip
        };
        b.Click += (_, _) => click();
        return b;
    }

    private void AddTool(EditTool tool, string icon, string text, string tip)
    {
        var b = new ToolStripButton(text, Icons.Make(icon, _toolBar.ImageScalingSize.Width))
        {
            DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
            TextImageRelation = TextImageRelation.ImageAboveText,
            ToolTipText = tip,
            CheckOnClick = false
        };
        b.Click += (_, _) => SelectTool(tool);
        _toolButtons[tool] = b;
        _toolBar.Items.Add(b);
    }

    private ToolStripMenuItem TrayItem(ContextMenuStrip menu, string text, CaptureKind kind)
    {
        var icon = kind switch
        {
            CaptureKind.Region => "region", CaptureKind.Window => "window", CaptureKind.Full => "full",
            CaptureKind.Delay => "delay", CaptureKind.Scroll => "scroll", _ => "repeat"
        };
        var item = new ToolStripMenuItem(text, Icons.Make(icon, S(22)), (_, _) => _ = StartCapture(kind));
        menu.Items.Add(item);
        return item;
    }

    // =====================================================================
    // 업데이트
    // =====================================================================

    private async Task CheckUpdate(bool silent)
    {
        if (_updating) return;
        Updater.Info info;
        try { info = await Updater.CheckAsync(); }
        catch (Exception ex)
        {
            if (!silent)
                MessageBox.Show(this, "업데이트를 확인하지 못했습니다. 인터넷 연결을 확인하세요.\n\n" + ex.Message,
                    "모아캡처", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (info == null)
        {
            if (!silent)
                MessageBox.Show(this, $"최신 버전({Updater.CurrentText})을 쓰고 있습니다.", "모아캡처",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _pendingUpdate = info;
        _updateBtn.Text = $"새 버전 {info.version}";
        _updateBtn.ToolTipText = "눌러서 업데이트" + (string.IsNullOrWhiteSpace(info.notes) ? "" : "\n\n" + info.notes);
        _updateBtn.Visible = true;

        if (silent && _updatePrompted) return;
        _updatePrompted = true;
        if (silent && !Visible)
        {
            _tray.ShowBalloonTip(8000, $"모아캡처 {info.version} 업데이트",
                "새 버전이 있습니다. 이 알림을 누르면 업데이트합니다.", ToolTipIcon.Info);
            return;
        }
        if (_capturing) return;
        string notes = string.IsNullOrWhiteSpace(info.notes) ? "" : "\n\n바뀐 점:\n" + info.notes;
        var ans = MessageBox.Show(this,
            $"새 버전 {info.version}이 있습니다. (지금: {Updater.CurrentText}){notes}\n\n지금 업데이트할까요?\n프로그램이 잠시 닫혔다가 다시 켜집니다. 캡처 목록은 그대로 남습니다.",
            "모아캡처 업데이트", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (ans == DialogResult.Yes) await DoUpdate(info);
        else ShowMsg("나중에 위쪽 [새 버전] 버튼으로 업데이트할 수 있습니다");
    }

    private async Task DoUpdate(Updater.Info info)
    {
        if (_updating) return;
        _updating = true;
        SaveCurrentEdits();
        using var pf = new UpdateProgressForm(info.version);
        pf.Show(this);
        try
        {
            await Updater.DownloadAndRunAsync(info, new Progress<int>(pf.SetProgress));
            pf.Close();
            ExitApp(); // 설치 프로그램이 끝나면 새 버전을 다시 실행
        }
        catch (Exception ex)
        {
            pf.Close();
            _updating = false;
            MessageBox.Show(this, "업데이트하지 못했습니다.\n\n" + ex.Message, "모아캡처",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // =====================================================================
    // 프로젝트
    // =====================================================================

    private const string NewProjectItem = "＋ 새 프로젝트…";
    private const string ManageProjectItem = "⚙ 프로젝트 관리…";

    private void ReloadProjects()
    {
        _projectComboBusy = true;
        var cb = _projectCombo.ComboBox;
        cb.Items.Clear();
        cb.Items.Add("(프로젝트 없음)");
        foreach (var p in _settings.Projects) cb.Items.Add(p);
        cb.Items.Add(NewProjectItem);
        cb.Items.Add(ManageProjectItem);
        if (!string.IsNullOrEmpty(_settings.CurrentProject) && !_settings.Projects.Contains(_settings.CurrentProject))
            _settings.CurrentProject = "";
        cb.SelectedIndex = string.IsNullOrEmpty(_settings.CurrentProject) ? 0 : cb.Items.IndexOf(_settings.CurrentProject);

        var oldFilter = _projectFilter.SelectedItem as string;
        _projectFilter.Items.Clear();
        _projectFilter.Items.Add("모든 프로젝트");
        _projectFilter.Items.Add("(프로젝트 없음)");
        foreach (var p in _settings.Projects) _projectFilter.Items.Add(p);
        // 목록에는 없지만 캡처에 남아 있는 이름도 거를 수 있게
        foreach (var p in _store.Entries.Select(e => e.Project).Where(p => !string.IsNullOrEmpty(p)).Distinct())
            if (!_projectFilter.Items.Contains(p)) _projectFilter.Items.Add(p);
        int fi = oldFilter == null ? 0 : _projectFilter.Items.IndexOf(oldFilter);
        _projectFilter.SelectedIndex = fi < 0 ? 0 : fi;
        _projectComboBusy = false;
    }

    private void ProjectComboChanged()
    {
        if (_projectComboBusy) return;
        var sel = _projectCombo.SelectedItem as string;
        if (sel == NewProjectItem)
        {
            var name = Prompt.Show(this, "새 프로젝트", "프로젝트 이름 (예: ○○근린공원 설계공모)", "")?.Trim();
            if (!string.IsNullOrEmpty(name))
            {
                if (!_settings.Projects.Contains(name)) _settings.Projects.Add(name);
                _settings.CurrentProject = name;
                _settings.Save();
            }
            ReloadProjects();
            RefreshList();
            return;
        }
        if (sel == ManageProjectItem)
        {
            using (var f = new ProjectManagerForm(_settings, _store)) f.ShowDialog(this);
            _settings.Save();
            ReloadProjects();
            RefreshList();
            return;
        }
        _settings.CurrentProject = _projectCombo.SelectedIndex <= 0 ? "" : sel ?? "";
        _settings.Save();
        ShowMsg(_settings.CurrentProject == "" ? "새 캡처에 프로젝트를 붙이지 않습니다" : $"새 캡처는 '{_settings.CurrentProject}' 프로젝트로 저장됩니다");
    }

    private bool ProjectFilterMatches(HistoryEntry e)
    {
        if (_projectFilter == null || _projectFilter.SelectedIndex <= 0) return true;
        if (_projectFilter.SelectedIndex == 1) return string.IsNullOrEmpty(e.Project);
        return (e.Project ?? "") == (_projectFilter.SelectedItem as string);
    }

    private void AssignProject(string name)
    {
        var sel = SelectedEntries();
        foreach (var e in sel) e.Project = name;
        _store.Save();
        ReloadProjects();
        RefreshList();
        ShowMsg(name == "" ? $"{sel.Count}개의 프로젝트를 지웠습니다" : $"{sel.Count}개를 '{name}' 프로젝트로 지정했습니다");
    }

    // =====================================================================
    // 합치기 / 축척 / 팔레트
    // =====================================================================

    private void MergeSelected()
    {
        var sel = SelectedEntries();
        if (sel.Count < 2)
        {
            MessageBox.Show(this, "왼쪽 목록에서 Ctrl(또는 Shift)을 누른 채 합칠 캡처를 2개 이상 고르세요.", "합치기",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        SaveCurrentEdits();
        using var f = new MergeForm(sel);
        if (f.ShowDialog(this) != DialogResult.OK) return;
        Bitmap bmp;
        try { Cursor = Cursors.WaitCursor; bmp = f.BuildImage(); }
        catch (Exception ex) { MessageBox.Show(this, "합치지 못했습니다.\n\n" + ex.Message, "합치기"); return; }
        finally { Cursor = Cursors.Default; }
        AddToHistory(bmp, $"합치기 {sel.Count}장", true, _settings.AutoCopy);
    }

    private void OnCalibrate(double px)
    {
        if (_current == null) return;
        var input = Prompt.Show(this, "축척 설정",
            $"방금 그은 선({px:0} px)의 실제 길이를 입력하세요.\n예: 10m, 25 m, 500cm, 3000mm  (단위를 안 쓰면 m)",
            _current.ScalePx > 0 ? "" : "10m");
        if (string.IsNullOrWhiteSpace(input)) return;
        var m = System.Text.RegularExpressions.Regex.Match(input.Trim(), @"^([\d.,]+)\s*([A-Za-z가-힣]*)$");
        if (!m.Success || !double.TryParse(m.Groups[1].Value.Replace(",", ""), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double len) || len <= 0)
        {
            MessageBox.Show(this, "숫자로 입력하세요. 예: 10m", "축척 설정");
            return;
        }
        string unit = m.Groups[2].Value.Length > 0 ? m.Groups[2].Value : "m";
        _current.ScalePx = px / len;
        _current.ScaleUnit = unit;
        _store.Save();
        Canvas.PxPerUnit = _current.ScalePx;
        Canvas.Unit = unit;
        ShowMsg($"축척을 정했습니다: 1 {unit} = {_current.ScalePx:0.##} px · 이제 [치수]와 [스케일바]가 실제 길이로 표시됩니다");
        SelectTool(EditTool.Dimension);
        UpdateInfo();
    }

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private void AddPalette(Color c)
    {
        _settings.AddPaletteColor(c);
        _settings.Save();
        try { Clipboard.SetText(Hex(c)); } catch { }
    }

    private void BuildPaletteMenu()
    {
        _paletteBtn.DropDownItems.Clear();
        if (_settings.Palette.Count == 0)
        {
            _paletteBtn.DropDownItems.Add(new ToolStripMenuItem("비어 있음: 스포이드(I)로 찍거나, 캡처 영역을 고를 때 C 키") { Enabled = false });
            return;
        }
        foreach (var argb in _settings.Palette)
        {
            var c = Color.FromArgb(argb);
            _paletteBtn.DropDownItems.Add($"{Hex(c)}    RGB({c.R}, {c.G}, {c.B})", Icons.ColorSwatch(c, S(22)), (_, _) =>
            {
                SetColor(c);
                try { Clipboard.SetText(Hex(c)); } catch { }
                ShowMsg($"{Hex(c)} 복사 · 그리기 색으로 설정");
            });
        }
        _paletteBtn.DropDownItems.Add(new ToolStripSeparator());
        _paletteBtn.DropDownItems.Add("전체 HEX 복사", null, (_, _) =>
        {
            Clipboard.SetText(string.Join(Environment.NewLine, _settings.Palette.Select(a => Hex(Color.FromArgb(a)))));
            ShowMsg($"색 {_settings.Palette.Count}개를 복사했습니다");
        });
        _paletteBtn.DropDownItems.Add("팔레트를 이미지로 목록에 추가", null, (_, _) => AddPaletteImage());
        _paletteBtn.DropDownItems.Add("팔레트 비우기", null, (_, _) =>
        {
            if (MessageBox.Show(this, "찍어 둔 색을 모두 지울까요?", "팔레트", MessageBoxButtons.YesNo) == DialogResult.Yes)
            { _settings.Palette.Clear(); _settings.Save(); }
        });
    }

    /// <summary>팔레트 색 견본표를 이미지로 만들어 히스토리에 추가</summary>
    private void AddPaletteImage()
    {
        var cols = _settings.Palette.Select(a => Color.FromArgb(a)).ToList();
        if (cols.Count == 0) return;
        int per = Math.Min(8, cols.Count), sw = 160, sh = 120, lab = 56, gap = 12;
        int rows = (int)Math.Ceiling(cols.Count / (double)per);
        var bmp = new Bitmap(per * (sw + gap) + gap, rows * (sh + lab + gap) + gap);
        using (var g = Graphics.FromImage(bmp))
        using (var f = new Font("Malgun Gothic", 15f, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var f2 = new Font("Malgun Gothic", 12f, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            g.Clear(Color.White);
            for (int i = 0; i < cols.Count; i++)
            {
                var c = cols[i];
                int x = gap + (i % per) * (sw + gap), y = gap + (i / per) * (sh + lab + gap);
                using (var b = new SolidBrush(c)) g.FillRectangle(b, x, y, sw, sh);
                g.DrawRectangle(Pens.Gainsboro, x, y, sw - 1, sh - 1);
                TextRenderer.DrawText(g, Hex(c), f, new Point(x, y + sh + 4), Color.FromArgb(40, 40, 40));
                TextRenderer.DrawText(g, $"RGB {c.R}, {c.G}, {c.B}", f2, new Point(x, y + sh + 28), Color.Gray);
            }
        }
        AddToHistory(bmp, "색 팔레트", true, false);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray?.Dispose();
            foreach (var t in _thumbs.Values) t?.Dispose();
            _msgTimer.Dispose();
            _updateTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
