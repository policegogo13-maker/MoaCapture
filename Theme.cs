using System.Drawing.Drawing2D;

namespace MoaCapture;

/// <summary>밝고 상큼한 색 (민트 + 하늘 + 코랄)</summary>
internal static class Theme
{
    public static readonly Color Mint = Color.FromArgb(34, 197, 160);
    public static readonly Color MintDark = Color.FromArgb(18, 150, 122);
    public static readonly Color MintSoft = Color.FromArgb(222, 248, 240);
    public static readonly Color MintHover = Color.FromArgb(232, 250, 244);
    public static readonly Color Sky = Color.FromArgb(86, 172, 255);
    public static readonly Color SkySoft = Color.FromArgb(232, 243, 255);
    public static readonly Color Coral = Color.FromArgb(255, 118, 108);
    public static readonly Color Text = Color.FromArgb(52, 62, 80);
    public static readonly Color SubText = Color.FromArgb(130, 140, 158);
    public static readonly Color Line = Color.FromArgb(232, 236, 243);

    public static readonly Color TopBar = Color.White;
    public static readonly Color EditBar = Color.FromArgb(250, 252, 255);
    public static readonly Color ToolBar = Color.FromArgb(246, 251, 250);
    public static readonly Color Canvas = Color.FromArgb(238, 243, 249);
    public static readonly Color ListBack = Color.White;
    public static readonly Color Header = Color.FromArgb(240, 250, 247);
    public static readonly Color Selected = Color.FromArgb(225, 246, 239);

    public static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

internal class FreshColors : ProfessionalColorTable
{
    public override Color MenuItemSelected => Theme.MintHover;
    public override Color MenuItemBorder => Theme.Mint;
    public override Color MenuItemSelectedGradientBegin => Theme.MintHover;
    public override Color MenuItemSelectedGradientEnd => Theme.MintHover;
    public override Color MenuItemPressedGradientBegin => Theme.MintSoft;
    public override Color MenuItemPressedGradientEnd => Theme.MintSoft;
    public override Color MenuBorder => Color.FromArgb(220, 228, 236);
    public override Color ToolStripDropDownBackground => Color.White;
    public override Color ImageMarginGradientBegin => Color.FromArgb(248, 252, 251);
    public override Color ImageMarginGradientMiddle => Color.FromArgb(248, 252, 251);
    public override Color ImageMarginGradientEnd => Color.FromArgb(248, 252, 251);
    public override Color SeparatorDark => Theme.Line;
    public override Color SeparatorLight => Color.White;
    public override Color StatusStripGradientBegin => Color.White;
    public override Color StatusStripGradientEnd => Color.White;
}

/// <summary>둥근 민트색 강조가 있는 도구 모음 그리기</summary>
internal class FreshRenderer : ToolStripProfessionalRenderer
{
    public FreshRenderer() : base(new FreshColors()) { RoundedEdges = false; }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is ToolStripDropDown) { base.OnRenderToolStripBackground(e); return; }
        using var b = new SolidBrush(e.ToolStrip.BackColor);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is ToolStripDropDown) { base.OnRenderToolStripBorder(e); return; }
        if (e.ToolStrip is StatusStrip) return;
        using var p = new Pen(Theme.Line);
        var r = e.ToolStrip.ClientRectangle;
        if (e.ToolStrip.Dock == DockStyle.Left) e.Graphics.DrawLine(p, r.Right - 1, r.Top, r.Right - 1, r.Bottom);
        else e.Graphics.DrawLine(p, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
    }

    private static void Pill(Graphics g, Rectangle r, Color fill, Color? border = null)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rr = new RectangleF(r.X + 1.5f, r.Y + 1.5f, r.Width - 3f, r.Height - 3f);
        using var path = Theme.Rounded(rr, Math.Min(10f, rr.Height / 2.6f));
        using (var b = new SolidBrush(fill)) g.FillPath(b, path);
        if (border is Color bc) using (var p = new Pen(bc, 1.2f)) g.DrawPath(p, path);
        g.SmoothingMode = SmoothingMode.Default;
    }

    private static void ItemBack(ToolStripItemRenderEventArgs e, bool isChecked)
    {
        var item = e.Item;
        if (!item.Enabled) return;
        var r = new Rectangle(Point.Empty, item.Size);
        if (item.Pressed) Pill(e.Graphics, r, Theme.MintSoft, Theme.Mint);
        else if (isChecked) Pill(e.Graphics, r, Theme.MintSoft, Theme.Mint);
        else if (item.Selected) Pill(e.Graphics, r, Theme.MintHover);
    }

    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) =>
        ItemBack(e, e.Item is ToolStripButton b && b.Checked);

    protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e) => ItemBack(e, false);

    protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e) => ItemBack(e, false);

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (e.Item.Owner is not ToolStripDropDown)
        {
            if (e.Item is ToolStripButton b && b.Checked) e.TextColor = Theme.MintDark;
            else if (e.Item.Enabled && e.Item.ForeColor == SystemColors.ControlText) e.TextColor = Theme.Text;
        }
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        if (e.ToolStrip is ToolStripDropDown) { base.OnRenderSeparator(e); return; }
        using var p = new Pen(Theme.Line, 1.5f);
        var r = new Rectangle(Point.Empty, e.Item.Size);
        if (e.Vertical) e.Graphics.DrawLine(p, r.Width / 2, r.Top + 6, r.Width / 2, r.Bottom - 6);
        else e.Graphics.DrawLine(p, r.Left + 8, r.Height / 2, r.Right - 8, r.Height / 2);
    }
}
