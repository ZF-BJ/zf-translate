using System.Drawing.Drawing2D;
using System.Drawing.Text;
using FlashTranslate.Config;
using FlashTranslate.Native;

namespace FlashTranslate.UI;

public sealed record AgThemePreset(
    string Id,
    string Name,
    bool IsLight,
    Color BgStart,
    Color BgEnd,
    Color ModalBg,
    Color CardBg,
    Color CardHover,
    Color InputBg,
    Color FooterBg,
    Color Border,
    Color Fg,
    Color FgSoft,
    Color Muted,
    Color Dim,
    Color DefaultAccent,
    Color DefaultAccent2,
    Color Success,
    Color Warning,
    Color Error
);

public readonly record struct AgAccentOption(string Name, Color? Primary, Color? Secondary);

/// <summary>
/// Full Antigravity Studio 8-Theme + 7-Accent Live Palette Engine
/// Crisp native ClearType on exact matched opaque surfaces (razor-sharp on 96 DPI displays)
/// </summary>
public static class AgTheme
{
    public static readonly AgThemePreset[] Themes =
    [
        // 0. Aurora Obsidian (极光浮岛)
        new("aurora-obsidian", "极光浮岛", false,
            BgStart: C("#080C17"), BgEnd: C("#0E1528"), ModalBg: C("#0D121F"),
            CardBg: C("#12192B"), CardHover: C("#182238"), InputBg: C("#0A0E19"), FooterBg: C("#090D18"),
            Border: C("#2E3A56"), Fg: C("#EAF0FF"), FgSoft: C("#D6E0F7"), Muted: C("#94A3C4"), Dim: C("#647292"),
            DefaultAccent: C("#7C8CFF"), DefaultAccent2: C("#38BDF8"),
            Success: C("#34D399"), Warning: C("#FBBF24"), Error: C("#FB7185")),

        // 1. Cyber HUD (赛博全息)
        new("cyber-neon", "赛博全息", false,
            BgStart: C("#04060E"), BgEnd: C("#0B1126"), ModalBg: C("#080B18"),
            CardBg: C("#0E1329"), CardHover: C("#161F42"), InputBg: C("#050813"), FooterBg: C("#060915"),
            Border: C("#183E58"), Fg: C("#E6F4FF"), FgSoft: C("#D0E0FF"), Muted: C("#889BC4"), Dim: C("#586A96"),
            DefaultAccent: C("#00E5FF"), DefaultAccent2: C("#E879F9"),
            Success: C("#2DD4BF"), Warning: C("#FACC15"), Error: C("#FB7185")),

        // 2. Liquid Glass Dark (液态琉璃)
        new("liquid-glass-dark", "液态琉璃", false,
            BgStart: C("#0A0D13"), BgEnd: C("#131924"), ModalBg: C("#101319"),
            CardBg: C("#161C25"), CardHover: C("#1F2734"), InputBg: C("#0C0F15"), FooterBg: C("#0B0E14"),
            Border: C("#2E3645"), Fg: C("#F1F5F9"), FgSoft: C("#E0E8F4"), Muted: C("#94A2B8"), Dim: C("#69768A"),
            DefaultAccent: C("#5AC8FA"), DefaultAccent2: C("#A78BFA"),
            Success: C("#4ADE80"), Warning: C("#FCD34D"), Error: C("#F87171")),

        // 3. Catppuccin Mocha (摩卡慕斯)
        new("catppuccin-mocha", "摩卡慕斯", false,
            BgStart: C("#171724"), BgEnd: C("#212134"), ModalBg: C("#1E1E2E"),
            CardBg: C("#252538"), CardHover: C("#313244"), InputBg: C("#181825"), FooterBg: C("#161623"),
            Border: C("#3E3F58"), Fg: C("#CDD6F4"), FgSoft: C("#BAC2DE"), Muted: C("#A6ADC8"), Dim: C("#7F849C"),
            DefaultAccent: C("#CBA6F7"), DefaultAccent2: C("#89B4FA"),
            Success: C("#A6E3A1"), Warning: C("#F9E2AF"), Error: C("#F38BA8")),

        // 4. Everforest Dark (松林夜色)
        new("everforest-dark", "松林夜色", false,
            BgStart: C("#1A221E"), BgEnd: C("#25302B"), ModalBg: C("#232C28"),
            CardBg: C("#29342F"), CardHover: C("#323F39"), InputBg: C("#1E2622"), FooterBg: C("#1C2420"),
            Border: C("#3D4D45"), Fg: C("#D3C6AA"), FgSoft: C("#C8BFA6"), Muted: C("#94A298"), Dim: C("#6B786F"),
            DefaultAccent: C("#83C092"), DefaultAccent2: C("#7FBBB3"),
            Success: C("#A7C080"), Warning: C("#DBBC7F"), Error: C("#E67E80")),

        // 5. Apple Bento Light (苹果瓷白)
        new("frost-porcelain", "苹果瓷白", true,
            BgStart: C("#EAF1FB"), BgEnd: C("#F7FAFE"), ModalBg: C("#F4F7FC"),
            CardBg: C("#FFFFFF"), CardHover: C("#EDF2FA"), InputBg: C("#F2F6FC"), FooterBg: C("#EEF3FA"),
            Border: C("#D5DFEE"), Fg: C("#111827"), FgSoft: C("#1F2937"), Muted: C("#55657A"), Dim: C("#94A3B8"),
            DefaultAccent: C("#2563EB"), DefaultAccent2: C("#0EA5E9"),
            Success: C("#15803D"), Warning: C("#B45309"), Error: C("#DC2626")),

        // 6. Warm Ivory Light (暖纸禅意)
        new("warm-ivory", "暖纸禅意", true,
            BgStart: C("#F1E9DC"), BgEnd: C("#FCF9F4"), ModalBg: C("#F6F0E6"),
            CardBg: C("#FFFDF9"), CardHover: C("#F2ECE3"), InputBg: C("#F5EFE6"), FooterBg: C("#EFE7DC"),
            Border: C("#DFD4C4"), Fg: C("#26211C"), FgSoft: C("#3A322A"), Muted: C("#6B6054"), Dim: C("#9D9184"),
            DefaultAccent: C("#C2653C"), DefaultAccent2: C("#D97706"),
            Success: C("#2F7D4E"), Warning: C("#B45309"), Error: C("#C83E3B")),

        // 7. Sage Eyecare Light (青瓷护眼)
        new("sage-eyecare", "青瓷护眼", true,
            BgStart: C("#E5F1E7"), BgEnd: C("#F3F8F4"), ModalBg: C("#ECF4ED"),
            CardBg: C("#F8FBF8"), CardHover: C("#E3EDE4"), InputBg: C("#E9F2EA"), FooterBg: C("#E2EDE4"),
            Border: C("#C9DCCD"), Fg: C("#1D2D23"), FgSoft: C("#2C4034"), Muted: C("#4E6657"), Dim: C("#839B8C"),
            DefaultAccent: C("#2E7D5B"), DefaultAccent2: C("#5FA882"),
            Success: C("#257A4B"), Warning: C("#B46914"), Error: C("#C44545"))
    ];

    public static readonly AgAccentOption[] Accents =
    [
        new("跟随主题", null, null),
        new("星云靛蓝", C("#7C8CFF"), C("#38BDF8")),
        new("冰川蔚蓝", C("#38BDF8"), C("#6366F1")),
        new("霓虹紫罗兰", C("#A855F7"), C("#EC4899")),
        new("翡翠薄荷", C("#10B981"), C("#38BDF8")),
        new("绯红玫瑰", C("#F43F5E"), C("#A855F7")),
        new("暖琥珀金", C("#F59E0B"), C("#FB7185"))
    ];

    public static int ActiveThemeIndex { get; set; } = 0;
    public static int ActiveAccentIndex { get; set; } = 0;

    public static AgThemePreset Current =>
        Themes[Math.Clamp(ActiveThemeIndex, 0, Themes.Length - 1)];

    public static AgAccentOption CurrentAccentOption =>
        Accents[Math.Clamp(ActiveAccentIndex, 0, Accents.Length - 1)];

    public static bool IsLight => Current.IsLight;
    public static Color ModalBg => Current.ModalBg;
    public static Color CardBg => Current.CardBg;
    public static Color CardHover => Current.CardHover;
    public static Color InputBg => Current.InputBg;
    public static Color FooterBg => Current.FooterBg;
    public static Color Border => Current.Border;
    public static Color Fg => Current.Fg;
    public static Color FgSoft => Current.FgSoft;
    public static Color Muted => Current.Muted;
    public static Color Dim => Current.Dim;
    public static Color Success => Current.Success;
    public static Color Warning => Current.Warning;
    public static Color Error => Current.Error;

    public static Color Accent => CurrentAccentOption.Primary ?? Current.DefaultAccent;
    public static Color Accent2 => CurrentAccentOption.Secondary ?? Current.DefaultAccent2;

    public static Color TintedBgStart => Blend(Accent, Current.BgStart, IsLight ? 0.06f : 0.08f);
    public static Color TintedBgEnd => Blend(Accent2, Current.BgEnd, IsLight ? 0.05f : 0.07f);
    public static Color TintedCardBg => Blend(Accent, Current.CardBg, IsLight ? 0.015f : 0.04f);
    public static Color HighlightCardBg => Blend(Accent, Current.CardBg, IsLight ? 0.10f : 0.16f);

    public static readonly Color TrafficRed = Color.FromArgb(255, 95, 86);
    public static readonly Color TrafficYellow = Color.FromArgb(255, 189, 46);
    public static readonly Color TrafficGreen = Color.FromArgb(39, 201, 63);

    private static Color C(string hex) => ColorTranslator.FromHtml(hex);

    public static Color Blend(Color fg, Color bg, float alpha)
    {
        int r = (int)(fg.R * alpha + bg.R * (1f - alpha));
        int g = (int)(fg.G * alpha + bg.G * (1f - alpha));
        int b = (int)(fg.B * alpha + bg.B * (1f - alpha));
        return Color.FromArgb(255, Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
    }

    public static void ConfigureHighQuality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
    }

    /// <summary>
    /// 96 DPI 刀锋级清晰文字：使用系统原生 GDI ClearType，并显式传入精确底色，
    /// 彻底杜绝 GDI+ 发朦 和 透明底 ClearType 毛刺！
    /// </summary>
    public static void DrawSharpText(
        Graphics g,
        string text,
        Font font,
        Rectangle bounds,
        Color foreColor,
        Color backColor,
        TextFormatFlags align = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter)
    {
        var flags = align | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g, text, font, bounds, foreColor, backColor, flags);
    }

    /// <summary>在复杂渐变背景上用透明底 ClearType + 像素对齐（仅用于大字号标题，小字一律用 DrawSharpText 传实色）</summary>
    public static void DrawSharpTransparentText(
        Graphics g,
        string text,
        Font font,
        Rectangle bounds,
        Color foreColor,
        TextFormatFlags align = TextFormatFlags.Left | TextFormatFlags.VerticalCenter)
    {
        var flags = align | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        TextRenderer.DrawText(g, text, font, bounds, foreColor, flags);
    }

    public static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        float d = Math.Min(radius * 2f, Math.Min(rect.Width, rect.Height));
        var path = new GraphicsPath();
        if (d <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void PaintThemeBackdrop(Graphics g, Rectangle bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        using var baseGrad = new LinearGradientBrush(bounds, TintedBgStart, TintedBgEnd, 145f);
        g.FillRectangle(baseGrad, bounds);

        float alpha1 = IsLight ? 0.14f : 0.22f;
        float alpha2 = IsLight ? 0.11f : 0.17f;

        using var p1 = new GraphicsPath();
        p1.AddEllipse(-bounds.Width * 0.25f, -bounds.Height * 0.25f, bounds.Width * 0.95f, bounds.Height * 0.78f);
        using var b1 = new PathGradientBrush(p1)
        {
            CenterPoint = new PointF(bounds.Width * 0.18f, bounds.Height * 0.12f),
            CenterColor = Color.FromArgb((int)(255 * alpha1), Accent),
            SurroundColors = [Color.FromArgb(0, Accent)]
        };
        g.FillRectangle(b1, bounds);

        using var p2 = new GraphicsPath();
        p2.AddEllipse(bounds.Width * 0.25f, bounds.Height * 0.30f, bounds.Width * 0.95f, bounds.Height * 0.85f);
        using var b2 = new PathGradientBrush(p2)
        {
            CenterPoint = new PointF(bounds.Width * 0.84f, bounds.Height * 0.84f),
            CenterColor = Color.FromArgb((int)(255 * alpha2), Accent2),
            SurroundColors = [Color.FromArgb(0, Accent2)]
        };
        g.FillRectangle(b2, bounds);
    }

    public static void PaintAuroraHeaderGlow(Graphics g, Rectangle bounds, float intensity = 0.24f)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        float eff = IsLight ? intensity * 0.62f : intensity;

        using var glowPath = new GraphicsPath();
        glowPath.AddEllipse(-bounds.Width * 0.15f, -bounds.Height * 0.75f, bounds.Width * 1.05f, bounds.Height * 1.95f);
        using var pgb = new PathGradientBrush(glowPath)
        {
            CenterPoint = new PointF(bounds.Width * 0.24f, 0),
            CenterColor = Color.FromArgb((int)(255 * eff), Accent),
            SurroundColors = [Color.FromArgb(0, Accent2)]
        };
        g.FillRectangle(pgb, bounds);

        using var glow2 = new GraphicsPath();
        glow2.AddEllipse(bounds.Width * 0.35f, -bounds.Height * 0.85f, bounds.Width * 0.85f, bounds.Height * 1.8f);
        using var pgb2 = new PathGradientBrush(glow2)
        {
            CenterPoint = new PointF(bounds.Width * 0.78f, 0),
            CenterColor = Color.FromArgb((int)(255 * eff * 0.65f), Accent2),
            SurroundColors = [Color.FromArgb(0, Accent2)]
        };
        g.FillRectangle(pgb2, bounds);
    }

    public static void PaintLogoBadge(Graphics g, RectangleF rect)
    {
        ConfigureHighQuality(g);
        using var path = RoundedRect(rect, rect.Width * 0.30f);
        using var brush = new LinearGradientBrush(rect, Accent, Accent2, LinearGradientMode.ForwardDiagonal);
        g.FillPath(brush, path);

        using var gloss = new LinearGradientBrush(
            new RectangleF(rect.X, rect.Y, rect.Width, rect.Height * 0.5f),
            Color.FromArgb(75, 255, 255, 255),
            Color.FromArgb(0, 255, 255, 255),
            LinearGradientMode.Vertical);
        g.FillPath(gloss, path);

        float cx = rect.X + rect.Width / 2f;
        float cy = rect.Y + rect.Height / 2f;
        float outer = rect.Width * 0.30f;
        float inner = rect.Width * 0.095f;
        PointF[] star =
        [
            new(cx, cy - outer), new(cx + inner, cy - inner),
            new(cx + outer, cy), new(cx + inner, cy + inner),
            new(cx, cy + outer), new(cx - inner, cy + inner),
            new(cx - outer, cy), new(cx - inner, cy - inner)
        ];
        g.FillPolygon(Brushes.White, star);
    }
}

public sealed class AgTrafficLights : Control
{
    private bool _hovered;
    public event EventHandler? CloseClicked;
    public event EventHandler? MinimizeClicked;

    public AgTrafficLights()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(60, 22);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (e.X < 20) CloseClicked?.Invoke(this, EventArgs.Empty);
        else if (e.X < 40) MinimizeClicked?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);
        const float d = 12f;
        float y = (Height - d) / 2f;

        Color[] colors = [AgTheme.TrafficRed, AgTheme.TrafficYellow, AgTheme.TrafficGreen];
        for (int i = 0; i < 3; i++)
        {
            float x = 2f + i * 20f;
            using var b = new SolidBrush(colors[i]);
            g.FillEllipse(b, x, y, d, d);

            if (_hovered && i < 2)
            {
                using var p = new Pen(Color.FromArgb(180, 45, 10, 10), 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                if (i == 0)
                {
                    g.DrawLine(p, x + 3.5f, y + 3.5f, x + d - 3.5f, y + d - 3.5f);
                    g.DrawLine(p, x + d - 3.5f, y + 3.5f, x + 3.5f, y + d - 3.5f);
                }
                else
                {
                    g.DrawLine(p, x + 3.2f, y + d / 2f, x + d - 3.2f, y + d / 2f);
                }
            }
        }
    }
}

public sealed class AgGlassCard : Panel
{
    public int CornerRadius { get; set; } = 14;
    public bool Highlighted { get; set; } = false;
    public bool UseInputSurface { get; set; } = false;

    /// <summary>返回当前卡片的精准实色表面，供内部 Label 设置实色 BackColor 实现零毛刺 ClearType</summary>
    public Color EffectiveSurfaceColor =>
        Highlighted ? AgTheme.HighlightCardBg
        : UseInputSurface ? AgTheme.InputBg
        : AgTheme.TintedCardBg;

    public AgGlassCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);

        var rect = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
        using var path = AgTheme.RoundedRect(rect, CornerRadius);

        using var brush = new SolidBrush(EffectiveSurfaceColor);
        g.FillPath(brush, path);

        var borderCol = Highlighted
            ? AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.55f)
            : AgTheme.Border;
        using var pen = new Pen(borderCol, 1f);
        g.DrawPath(pen, path);

        int sheenAlpha = AgTheme.IsLight ? 160 : 34;
        using var sheen = new Pen(Color.FromArgb(sheenAlpha, 255, 255, 255), 1f);
        g.DrawLine(sheen, CornerRadius + 1, 1.5f, Width - CornerRadius - 1, 1.5f);
    }
}

/// <summary>Antigravity 8 套架构主题 4×2 缩略卡网格（纯实色卡片 + 9pt ClearType 刀锋清晰字）</summary>
public sealed class AgThemeGrid : Control
{
    private int _selectedIndex;
    private int _hoverIndex = -1;
    public event EventHandler? ThemeChanged;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int clamped = Math.Clamp(value, 0, AgTheme.Themes.Length - 1);
            if (_selectedIndex == clamped) return;
            _selectedIndex = clamped;
            Invalidate();
            ThemeChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public AgThemeGrid()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
        Size = new Size(494, 82);
        Cursor = Cursors.Hand;
    }

    private RectangleF GetCellRect(int idx)
    {
        const int cols = 4;
        const float pad = 2f;
        const float gapX = 8f;
        const float gapY = 8f;
        float availW = Width - pad * 2f;
        float availH = Height - pad * 2f;
        float cellW = (availW - gapX * (cols - 1)) / cols;
        float cellH = (availH - gapY) / 2f;
        int row = idx / cols;
        int col = idx % cols;
        return new RectangleF(pad + col * (cellW + gapX), pad + row * (cellH + gapY), cellW, cellH);
    }

    private int HitTest(Point pt)
    {
        for (int i = 0; i < AgTheme.Themes.Length; i++)
        {
            if (GetCellRect(i).Contains(pt)) return i;
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int idx = HitTest(e.Location);
        if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hoverIndex != -1) { _hoverIndex = -1; Invalidate(); }
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        int idx = HitTest(e.Location);
        if (idx >= 0) SelectedIndex = idx;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);

        for (int i = 0; i < AgTheme.Themes.Length; i++)
        {
            var t = AgTheme.Themes[i];
            var rect = GetCellRect(i);
            bool selected = i == _selectedIndex;
            bool hovered = i == _hoverIndex;

            // Pure opaque card surface so ClearType subpixel rendering blends 100% cleanly!
            var cardSurface = t.CardBg;
            using var path = AgTheme.RoundedRect(rect, 9.5f);
            using var bg = new SolidBrush(cardSurface);
            g.FillPath(bg, path);

            // Two crisp color swatch dots
            float cy = rect.Y + rect.Height / 2f;
            using var d1 = new SolidBrush(t.DefaultAccent);
            using var d2 = new SolidBrush(t.DefaultAccent2);
            g.FillEllipse(d1, rect.X + 9f, cy - 4.5f, 9f, 9f);
            g.FillEllipse(d2, rect.X + 15.5f, cy - 4.5f, 9f, 9f);

            // Razor-sharp native ClearType with exact matching backColor!
            var textRect = new Rectangle((int)(rect.X + 28f), (int)rect.Y, (int)(rect.Width - 32f), (int)rect.Height);
            AgTheme.DrawSharpText(g, t.Name, Font, textRect, t.Fg, cardSurface,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            var borderCol = selected ? AgTheme.Accent
                          : hovered ? AgTheme.Blend(t.DefaultAccent, t.Border, 0.55f)
                          : t.Border;
            using var pen = new Pen(borderCol, selected ? 1.8f : 1f);
            g.DrawPath(pen, path);
        }
    }
}

public sealed class AgToggleSwitch : Control
{
    private bool _checked;
    private bool _hovered;
    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public AgToggleSwitch()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(44, 24);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);

        var track = new RectangleF(1.5f, 2f, Width - 3f, Height - 4f);
        using var trackPath = AgTheme.RoundedRect(track, track.Height / 2f);

        if (_checked)
        {
            using var grad = new LinearGradientBrush(track, AgTheme.Accent, AgTheme.Accent2, LinearGradientMode.Horizontal);
            g.FillPath(grad, trackPath);
        }
        else
        {
            var offColor = AgTheme.IsLight
                ? (_hovered ? Color.FromArgb(196, 206, 222) : Color.FromArgb(212, 220, 232))
                : (_hovered ? Color.FromArgb(62, 74, 102) : Color.FromArgb(46, 56, 80));
            using var b = new SolidBrush(offColor);
            g.FillPath(b, trackPath);
            using var p = new Pen(AgTheme.Border, 1f);
            g.DrawPath(p, trackPath);
        }

        float knobD = track.Height - 4f;
        float knobX = _checked ? (track.Right - knobD - 2f) : (track.X + 2f);
        float knobY = track.Y + 2f;

        using var shadow = new SolidBrush(Color.FromArgb(AgTheme.IsLight ? 32 : 55, 0, 0, 0));
        g.FillEllipse(shadow, knobX, knobY + 0.8f, knobD, knobD);

        using var knob = new SolidBrush(Color.White);
        g.FillEllipse(knob, knobX, knobY, knobD, knobD);
    }
}

public enum AgButtonVariant { Primary, Secondary, Ghost, Sponsor }

public sealed class AgPillButton : Control
{
    private bool _hovered;
    private bool _pressed;

    public AgButtonVariant Variant { get; set; } = AgButtonVariant.Primary;
    public int CornerRadius { get; set; } = 9;
    public bool ActiveHighlight { get; set; } = false;

    public AgPillButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        ForeColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
        Cursor = Cursors.Hand;
        Size = new Size(88, 32);
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);

        var rect = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
        var textBounds = new Rectangle(2, 1, Width - 4, Height - 2);
        using var path = AgTheme.RoundedRect(rect, CornerRadius);

        if (!Enabled)
        {
            using var disB = new SolidBrush(AgTheme.InputBg);
            g.FillPath(disB, path);
            AgTheme.DrawSharpText(g, Text, Font, textBounds, AgTheme.Dim, AgTheme.InputBg);
            return;
        }

        Color textBack;
        if (Variant == AgButtonVariant.Primary)
        {
            var c1 = _pressed ? AgTheme.Blend(Color.Black, AgTheme.Accent, 0.14f)
                   : _hovered ? AgTheme.Blend(Color.White, AgTheme.Accent, 0.14f)
                   : AgTheme.Accent;
            var c2 = _pressed ? AgTheme.Blend(Color.Black, AgTheme.Accent2, 0.14f)
                   : _hovered ? AgTheme.Blend(Color.White, AgTheme.Accent2, 0.14f)
                   : AgTheme.Accent2;
            using var grad = new LinearGradientBrush(rect, c1, c2, LinearGradientMode.ForwardDiagonal);
            g.FillPath(grad, path);
            using var sheen = new Pen(Color.FromArgb(75, 255, 255, 255), 1f);
            g.DrawPath(sheen, path);
            textBack = AgTheme.Blend(c1, c2, 0.5f);
        }
        else if (Variant == AgButtonVariant.Secondary)
        {
            textBack = ActiveHighlight ? AgTheme.Blend(AgTheme.Accent, AgTheme.CardBg, 0.22f)
                     : _pressed ? AgTheme.InputBg
                     : _hovered ? AgTheme.CardHover
                     : AgTheme.CardBg;
            using var b = new SolidBrush(textBack);
            g.FillPath(b, path);

            var border = ActiveHighlight || _hovered
                ? AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.55f)
                : AgTheme.Border;
            using var p = new Pen(border, 1f);
            g.DrawPath(p, path);
        }
        else if (Variant == AgButtonVariant.Sponsor)
        {
            var amber = Color.FromArgb(245, 158, 11);
            float fillAlpha = _pressed ? 0.28f : _hovered ? 0.24f : (AgTheme.IsLight ? 0.14f : 0.16f);
            textBack = AgTheme.Blend(amber, AgTheme.CardBg, fillAlpha);
            using var b = new SolidBrush(textBack);
            g.FillPath(b, path);

            var border = AgTheme.Blend(amber, AgTheme.Border, _hovered ? 0.78f : 0.56f);
            using var p = new Pen(border, 1f);
            g.DrawPath(p, path);
        }
        else
        {
            textBack = ActiveHighlight ? AgTheme.Blend(AgTheme.Accent, AgTheme.CardBg, 0.22f)
                     : _hovered ? AgTheme.CardHover
                     : AgTheme.ModalBg;
            if (ActiveHighlight || _hovered)
            {
                using var b = new SolidBrush(textBack);
                g.FillPath(b, path);
            }
        }

        bool brightAccent = (AgTheme.Accent.R * 0.299 + AgTheme.Accent.G * 0.587 + AgTheme.Accent.B * 0.114) > 188;
        var fg = Variant == AgButtonVariant.Primary ? (brightAccent ? Color.FromArgb(12, 18, 28) : Color.White)
               : Variant == AgButtonVariant.Sponsor ? (AgTheme.IsLight ? Color.FromArgb(160, 72, 6) : Color.FromArgb(252, 211, 77))
               : ActiveHighlight ? AgTheme.Accent
               : _hovered ? AgTheme.Fg : AgTheme.FgSoft;

        if (Variant == AgButtonVariant.Primary || (Variant == AgButtonVariant.Ghost && !ActiveHighlight && !_hovered))
            AgTheme.DrawSharpTransparentText(g, Text, Font, textBounds, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        else
            AgTheme.DrawSharpText(g, Text, Font, textBounds, fg, textBack);
    }
}

public sealed class AgSegmentedControl : Control
{
    private string[] _items = [];
    private int _selectedIndex;
    private int _hoverIndex = -1;

    public event EventHandler? SelectedIndexChanged;

    public string[] Items
    {
        get => _items;
        set { _items = value; Invalidate(); }
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int clamped = _items.Length == 0 ? 0 : Math.Clamp(value, 0, _items.Length - 1);
            if (_selectedIndex == clamped) return;
            _selectedIndex = clamped;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public AgSegmentedControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
        Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular);
        Height = 32;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int idx = HitTest(e.X);
        if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hoverIndex != -1) { _hoverIndex = -1; Invalidate(); }
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        int idx = HitTest(e.X);
        if (idx >= 0) SelectedIndex = idx;
    }

    private int HitTest(int x)
    {
        if (_items.Length == 0) return -1;
        float segW = (Width - 8f) / _items.Length;
        int idx = (int)((x - 4f) / segW);
        return idx >= 0 && idx < _items.Length ? idx : -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);

        var outer = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
        using var outerPath = AgTheme.RoundedRect(outer, 9.5f);
        using var bg = new SolidBrush(AgTheme.InputBg);
        g.FillPath(bg, outerPath);
        using var border = new Pen(AgTheme.Border, 1f);
        g.DrawPath(border, outerPath);

        if (_items.Length == 0) return;
        float segW = (Width - 8f) / _items.Length;

        for (int i = 0; i < _items.Length; i++)
        {
            var r = new RectangleF(4f + i * segW, 3.5f, segW, Height - 7.5f);
            bool selected = i == _selectedIndex;
            bool hovered = i == _hoverIndex;

            Color itemBg = AgTheme.InputBg;
            if (selected)
            {
                using var pill = AgTheme.RoundedRect(r, 7f);
                float a1 = AgTheme.IsLight ? 0.14f : 0.28f;
                itemBg = AgTheme.Blend(AgTheme.Accent, AgTheme.CardBg, a1);
                using var sb = new SolidBrush(itemBg);
                g.FillPath(sb, pill);
                using var p = new Pen(AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.62f), 1f);
                g.DrawPath(p, pill);
            }
            else if (hovered)
            {
                using var pill = AgTheme.RoundedRect(r, 7f);
                itemBg = AgTheme.CardHover;
                using var hb = new SolidBrush(itemBg);
                g.FillPath(hb, pill);
            }

            var textCol = selected ? (AgTheme.IsLight ? AgTheme.Accent : AgTheme.Fg)
                        : hovered ? AgTheme.FgSoft : AgTheme.Muted;
            using var f = selected ? new Font(Font, FontStyle.Bold) : new Font(Font, FontStyle.Regular);
            AgTheme.DrawSharpText(g, _items[i], f, Rectangle.Round(r), textCol, itemBg);
        }
    }
}

public sealed class AgAccentPicker : Control
{
    private int _selectedIndex;
    private int _hoverIndex = -1;
    public event EventHandler? AccentChanged;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int clamped = Math.Clamp(value, 0, AgTheme.Accents.Length - 1);
            if (_selectedIndex == clamped) return;
            _selectedIndex = clamped;
            Invalidate();
            AccentChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public AgAccentPicker()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(222, 30);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int idx = HitTest(e.X);
        if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        int idx = HitTest(e.X);
        if (idx >= 0) SelectedIndex = idx;
    }

    private static int HitTest(int x)
    {
        for (int i = 0; i < AgTheme.Accents.Length; i++)
        {
            int cx = 16 + i * 31;
            if (Math.Abs(x - cx) <= 13) return i;
        }
        return -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);

        for (int i = 0; i < AgTheme.Accents.Length; i++)
        {
            var opt = AgTheme.Accents[i];
            var c1 = opt.Primary ?? AgTheme.Current.DefaultAccent;
            var c2 = opt.Secondary ?? AgTheme.Current.DefaultAccent2;
            float cx = 16f + i * 31f;
            float cy = Height / 2f;
            bool selected = i == _selectedIndex;
            bool hovered = i == _hoverIndex;

            if (selected)
            {
                using var ring = new Pen(AgTheme.Fg, 1.8f);
                g.DrawEllipse(ring, cx - 10.5f, cy - 10.5f, 21f, 21f);
            }
            else if (hovered)
            {
                using var ring = new Pen(AgTheme.Muted, 1.3f);
                g.DrawEllipse(ring, cx - 9.5f, cy - 9.5f, 19f, 19f);
            }

            var dotRect = new RectangleF(cx - 7.2f, cy - 7.2f, 14.4f, 14.4f);
            using var grad = new LinearGradientBrush(dotRect, c1, c2, LinearGradientMode.ForwardDiagonal);
            g.FillEllipse(grad, dotRect);

            if (i == 0)
            {
                using var center = new SolidBrush(AgTheme.CardBg);
                g.FillEllipse(center, cx - 2.4f, cy - 2.4f, 4.8f, 4.8f);
            }
        }
    }
}

public sealed class AgHotkeyPill : Control
{
    private bool _recording;
    private bool _hovered;
    private bool _tildePressedInRecord;
    public HotkeySetting CurrentHotkey { get; private set; }
    public event EventHandler? HotkeyChanged;
    public event Action<bool>? RecordingStateChanged;

    public AgHotkeyPill(HotkeySetting initial)
    {
        CurrentHotkey = new HotkeySetting(initial.Modifiers, (Keys)initial.Key);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        Size = new Size(138, 30);
        Cursor = Cursors.Hand;
    }

    private void SetRecording(bool value)
    {
        if (_recording == value) return;
        _recording = value;
        _tildePressedInRecord = false;
        RecordingStateChanged?.Invoke(value);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnClick(EventArgs e)
    {
        Focus();
        SetRecording(true);
        base.OnClick(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        SetRecording(false);
        base.OnLostFocus(e);
    }

    protected override bool IsInputKey(Keys keyData) => true;

    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (_recording && e.KeyCode == Keys.Oemtilde)
        {
            _tildePressedInRecord = false;
            Invalidate();
        }
        base.OnKeyUp(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!_recording) { base.OnKeyDown(e); return; }
        e.SuppressKeyPress = true;
        e.Handled = true;

        if (e.KeyCode == Keys.Escape) { SetRecording(false); return; }
        if (e.KeyCode is Keys.ControlKey or Keys.Menu or Keys.ShiftKey or Keys.LWin or Keys.RWin) return;

        // Allow holding backtick (`) as a custom leading modifier!
        if (e.KeyCode == Keys.Oemtilde)
        {
            _tildePressedInRecord = true;
            Invalidate();
            return;
        }

        uint mods = 0;
        if (_tildePressedInRecord || Win32.IsKeyDown(Win32.VK_OEM_3))
        {
            mods = Win32.MOD_TILDE;
        }
        else
        {
            if (e.Alt) mods |= Win32.MOD_ALT;
            if (e.Control) mods |= Win32.MOD_CONTROL;
            if (e.Shift) mods |= Win32.MOD_SHIFT;
        }

        if (mods == 0 && e.KeyCode is < Keys.F1 or > Keys.F12) return;

        CurrentHotkey = new HotkeySetting(mods, e.KeyCode);
        SetRecording(false);
        HotkeyChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);

        var rect = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
        using var path = AgTheme.RoundedRect(rect, 9f);

        var bg = _recording
            ? AgTheme.Blend(AgTheme.Accent, AgTheme.InputBg, 0.24f)
            : _hovered ? AgTheme.CardHover : AgTheme.InputBg;
        using var b = new SolidBrush(bg);
        g.FillPath(b, path);

        var borderCol = _recording
            ? AgTheme.Accent
            : _hovered ? AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.55f) : AgTheme.Border;
        using var p = new Pen(borderCol, _recording ? 1.5f : 1f);
        g.DrawPath(p, path);

        var text = _recording
            ? (_tildePressedInRecord ? "` + 请按字母..." : "请按 `+字母 或组合键")
            : CurrentHotkey.ToDisplayString();
        var fg = _recording ? AgTheme.Fg : AgTheme.Accent;
        AgTheme.DrawSharpText(g, text, Font, Rectangle.Round(rect), fg, bg);
    }
}
