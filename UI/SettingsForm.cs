using System.Drawing.Drawing2D;
using FlashTranslate.Config;
using FlashTranslate.Native;

namespace FlashTranslate.UI;

/// <summary>
/// Antigravity Studio Control Center 同款极光控制中心
/// 支持 8 套完整主题（深色 5 套 + 浅色 3 套）+ 7 色强调色调色，背景/卡片/文字/浮窗全部同步实时变色！
/// </summary>
public sealed class SettingsForm : Form
{
    private readonly AppConfig _config;
    private readonly Action _onSaved;
    private readonly Action _onThemeChanged;

    private readonly Panel _headerPanel;
    private readonly AgTrafficLights _trafficLights;
    private readonly AgGlassCard _hotkeyCard;
    private readonly AgHotkeyPill _popupKeyPill;
    private readonly AgHotkeyPill _replaceKeyPill;
    private readonly AgGlassCard _themeCard;
    private readonly AgThemeGrid _themeGrid;
    private readonly AgAccentPicker _accentPicker;
    private readonly Label _themeBadgeLabel;
    private readonly Label _accentNameLabel;
    private readonly AgGlassCard _engineCard;
    private readonly AgSegmentedControl _engineSeg;
    private readonly AgSegmentedControl _langSeg;
    private readonly AgGlassCard _behaviorCard;
    private readonly AgToggleSwitch _autoSelectToggle;
    private readonly AgToggleSwitch _restoreClipToggle;
    private readonly AgToggleSwitch _autoCopyToggle;
    private readonly AgToggleSwitch _autoStartToggle;
    private readonly AgGlassCard _playgroundCard;
    private readonly TextBox _tryBox;
    private readonly Panel _footerPanel;
    private readonly Label _statusLabel;
    private readonly AgPillButton _sponsorBtn;
    private readonly AgPillButton _hideBtn;
    private readonly AgPillButton _saveBtn;

    private readonly List<Label> _primaryLabels = [];
    private readonly List<Label> _softLabels = [];
    private readonly List<Label> _mutedLabels = [];
    private readonly List<(Label Label, AgGlassCard Card)> _cardLabels = [];

    private Point _dragStart;
    private bool _dragging;
    private bool _tryBoxFocused;
    private Color _statusDotColor = AgTheme.Success;

    private static readonly (string Code, string Label)[] ForeignLanguages =
    [
        ("en", "EN 英语"),
        ("ja", "JA 日语"),
        ("ko", "KO 韩语"),
        ("fr", "FR 法语"),
        ("de", "DE 德语")
    ];

    public SettingsForm(AppConfig config, Icon appIcon, Action onSaved, Action onThemeChanged)
    {
        _config = config;
        _onSaved = onSaved;
        _onThemeChanged = onThemeChanged;

        Text = "ZF翻译 · Antigravity Control Center";
        Icon = appIcon;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        BackColor = AgTheme.ModalBg;
        ForeColor = AgTheme.Fg;
        Font = new Font("Microsoft YaHei UI", 9f);
        ClientSize = new Size(568, 760);

        // === 1. Top Aurora Header ===
        _headerPanel = new Panel
        {
            Location = new Point(1, 1),
            Size = new Size(ClientSize.Width - 2, 86),
            BackColor = Color.Transparent,
            Cursor = Cursors.SizeAll
        };
        _headerPanel.Paint += PaintHeader;

        _trafficLights = new AgTrafficLights { Location = new Point(18, 11) };
        _trafficLights.CloseClicked += (_, _) => Hide();
        _trafficLights.MinimizeClicked += (_, _) => WindowState = FormWindowState.Minimized;
        _headerPanel.Controls.Add(_trafficLights);
        WireDrag(_headerPanel);

        int padX = 18;
        int cardW = ClientSize.Width - padX * 2;
        int y = 96;

        // === 2. Highlighted Dual-Hotkey Card ===
        _hotkeyCard = new AgGlassCard
        {
            Location = new Point(padX, y),
            Size = new Size(cardW, 86),
            CornerRadius = 14,
            Highlighted = true
        };

        var hkLeftTitle = AddPrimaryLabel(_hotkeyCard, "看别人 · 划词浮岛", 15, 11);
        var hkLeftSub = AddMutedLabel(_hotkeyCard, "选中文字秒弹译文浮窗", 15, 29);
        _popupKeyPill = new AgHotkeyPill(_config.PopupHotkey) { Location = new Point(15, 48), Size = new Size(242, 29) };

        var hkRightTitle = AddPrimaryLabel(_hotkeyCard, "发自己 · 原地替换", 271, 11);
        var hkRightSub = AddMutedLabel(_hotkeyCard, "输入框打中文秒变外语发出", 271, 29);
        _replaceKeyPill = new AgHotkeyPill(_config.ReplaceHotkey) { Location = new Point(271, 48), Size = new Size(242, 29) };

        _hotkeyCard.Controls.AddRange([_popupKeyPill, _replaceKeyPill]);
        y += _hotkeyCard.Height + 10;

        // === 3. Antigravity 8-Theme + 7-Accent Live Palette Card ===
        _themeCard = new AgGlassCard
        {
            Location = new Point(padX, y),
            Size = new Size(cardW, 160),
            CornerRadius = 14
        };

        AddMutedLabel(_themeCard, "架构主题 · 8 套预设（深/浅背景同步切换）", 15, 10);
        _themeBadgeLabel = new Label
        {
            Text = AgTheme.Current.Name,
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold),
            ForeColor = AgTheme.Accent,
            TextAlign = ContentAlignment.MiddleRight,
            BackColor = _themeCard.EffectiveSurfaceColor,
            Location = new Point(cardW - 115, 9),
            Size = new Size(100, 20)
        };
        _themeCard.Controls.Add(_themeBadgeLabel);
        _cardLabels.Add((_themeBadgeLabel, _themeCard));

        _themeGrid = new AgThemeGrid
        {
            Location = new Point(13, 32),
            Size = new Size(cardW - 26, 82),
            SelectedIndex = _config.ThemeIndex
        };
        _themeGrid.ThemeChanged += (_, _) =>
        {
            AgTheme.ActiveThemeIndex = _themeGrid.SelectedIndex;
            _config.ThemeIndex = _themeGrid.SelectedIndex;
            RefreshAllColors();
            _onThemeChanged();
        };

        AddMutedLabel(_themeCard, "强调色调色", 15, 125);
        _accentNameLabel = new Label
        {
            Text = $"· {AgTheme.CurrentAccentOption.Name}",
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold),
            ForeColor = AgTheme.Accent,
            AutoSize = true,
            BackColor = _themeCard.EffectiveSurfaceColor,
            Location = new Point(92, 125)
        };
        _themeCard.Controls.Add(_accentNameLabel);
        _cardLabels.Add((_accentNameLabel, _themeCard));

        _accentPicker = new AgAccentPicker
        {
            Location = new Point(cardW - 236, 118),
            SelectedIndex = _config.AccentIndex
        };
        _accentPicker.AccentChanged += (_, _) =>
        {
            AgTheme.ActiveAccentIndex = _accentPicker.SelectedIndex;
            _config.AccentIndex = _accentPicker.SelectedIndex;
            RefreshAllColors();
            _onThemeChanged();
        };

        _themeCard.Controls.AddRange([_themeGrid, _accentPicker]);
        y += _themeCard.Height + 10;

        // === 4. Engine & Target Language Card ===
        _engineCard = new AgGlassCard
        {
            Location = new Point(padX, y),
            Size = new Size(cardW, 122),
            CornerRadius = 14
        };

        AddMutedLabel(_engineCard, "免费翻译引擎策略（免 API Key）", 15, 9);
        _engineSeg = new AgSegmentedControl
        {
            Location = new Point(15, 30),
            Size = new Size(cardW - 30, 30),
            Font = new Font("Microsoft YaHei UI", 9f),
            Items = ["✦ 三引擎竞速（推荐）", "Google 双节点", "微软 Bing 直连"],
            SelectedIndex = Math.Clamp((int)_config.Engine, 0, 2)
        };

        AddMutedLabel(_engineCard, "中文翻译目标外语（外语自动译为简体中文）", 15, 65);
        _langSeg = new AgSegmentedControl
        {
            Location = new Point(15, 86),
            Size = new Size(cardW - 30, 28),
            Font = new Font("Microsoft YaHei UI", 9f),
            Items = ForeignLanguages.Select(x => x.Label).ToArray()
        };
        int langIdx = Array.FindIndex(ForeignLanguages, l => l.Code == _config.ForeignTargetLang);
        _langSeg.SelectedIndex = langIdx >= 0 ? langIdx : 0;

        _engineCard.Controls.AddRange([_engineSeg, _langSeg]);
        y += _engineCard.Height + 10;

        // === 5. Behavior Toggle Switches Card ===
        _behaviorCard = new AgGlassCard
        {
            Location = new Point(padX, y),
            Size = new Size(cardW, 124),
            CornerRadius = 14
        };

        int rowY = 10;
        _autoSelectToggle = AddToggleRow(_behaviorCard, "输入框未选中文字时，按替换键自动全选整框", _config.AutoSelectAllOnReplace, rowY);
        rowY += 27;
        _restoreClipToggle = AddToggleRow(_behaviorCard, "翻译 / 替换完成后自动恢复原剪贴板内容", _config.RestoreClipboard, rowY);
        rowY += 27;
        _autoCopyToggle = AddToggleRow(_behaviorCard, "划词浮岛翻译完成后自动复制译文", _config.AutoCopyOnPopup, rowY);
        rowY += 27;
        _autoStartToggle = AddToggleRow(_behaviorCard, "Windows 开机自动启动（静默常驻托盘）", _config.AutoStart, rowY);
        y += _behaviorCard.Height + 10;

        // === 6. Glowing Composer Playground ===
        _playgroundCard = new AgGlassCard
        {
            Location = new Point(padX, y),
            Size = new Size(cardW, 74),
            CornerRadius = 13,
            UseInputSurface = true
        };
        _playgroundCard.Paint += (_, e) =>
        {
            if (!_tryBoxFocused) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(1f, 1f, _playgroundCard.Width - 2.5f, _playgroundCard.Height - 2.5f);
            using var p = AgTheme.RoundedRect(r, 12.5f);
            using var pen = new Pen(AgTheme.Accent, 1.5f);
            g.DrawPath(pen, p);
        };

        AddMutedLabel(_playgroundCard, "✦ 实时体验舱 · 直接按 Alt+T 秒变英文，或选中英文按 Alt+Q 秒弹浮岛", 12, 7);

        _tryBox = new TextBox
        {
            Location = new Point(12, 25),
            Size = new Size(cardW - 24, 41),
            Multiline = true,
            BorderStyle = BorderStyle.None,
            BackColor = AgTheme.InputBg,
            ForeColor = AgTheme.Fg,
            Font = new Font("Microsoft YaHei UI", 9.5f),
            Text = "你好，把光标放这里直接按 Alt+T 试试秒变英文！\r\nSelect this line and press Alt+Q to preview the popup."
        };
        _tryBox.GotFocus += (_, _) => { _tryBoxFocused = true; _playgroundCard.Invalidate(); };
        _tryBox.LostFocus += (_, _) => { _tryBoxFocused = false; _playgroundCard.Invalidate(); };
        _playgroundCard.Controls.Add(_tryBox);

        // === 7. Bottom Footer Bar ===
        _footerPanel = new Panel
        {
            Location = new Point(1, ClientSize.Height - 50),
            Size = new Size(ClientSize.Width - 2, 49),
            BackColor = AgTheme.FooterBg
        };
        _footerPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var line = new Pen(AgTheme.Border, 1f);
            g.DrawLine(line, 0, 0, _footerPanel.Width, 0);

            int cy = _footerPanel.Height / 2;
            using var halo = new SolidBrush(Color.FromArgb(65, _statusDotColor));
            g.FillEllipse(halo, 18, cy - 6, 12, 12);
            using var dot = new SolidBrush(_statusDotColor);
            g.FillEllipse(dot, 20.5f, cy - 3.5f, 7, 7);
        };

        _statusLabel = new Label
        {
            Text = "双热键已就绪 · 实时生效",
            Font = new Font("Microsoft YaHei UI", 9f),
            ForeColor = AgTheme.Muted,
            Location = new Point(36, 13),
            Size = new Size(204, 22),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = AgTheme.FooterBg
        };

        _sponsorBtn = new AgPillButton
        {
            Text = "✦ 赞助作者",
            Variant = AgButtonVariant.Sponsor,
            CornerRadius = 9,
            Size = new Size(94, 30),
            Location = new Point(ClientSize.Width - 318, 10),
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold)
        };
        _sponsorBtn.Click += (_, _) =>
        {
            using var dlg = new SponsorForm(Icon!);
            dlg.ShowDialog(this);
        };

        _hideBtn = new AgPillButton
        {
            Text = "收起至托盘",
            Variant = AgButtonVariant.Secondary,
            CornerRadius = 9,
            Size = new Size(92, 30),
            Location = new Point(ClientSize.Width - 216, 10),
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular)
        };
        _hideBtn.Click += (_, _) => Hide();

        _saveBtn = new AgPillButton
        {
            Text = "保存并生效",
            Variant = AgButtonVariant.Primary,
            CornerRadius = 9,
            Size = new Size(100, 30),
            Location = new Point(ClientSize.Width - 116, 10)
        };
        _saveBtn.Click += SaveClicked;

        _footerPanel.Controls.AddRange([_statusLabel, _sponsorBtn, _hideBtn, _saveBtn]);

        Controls.AddRange([_headerPanel, _hotkeyCard, _themeCard, _engineCard, _behaviorCard, _playgroundCard, _footerPanel]);

        FormClosing += (_, e) =>
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Win32.ApplyWin11DarkRoundedCorners(Handle, AgTheme.IsLight);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Full theme backdrop (gradient + accent-tinted nebula blobs)
        AgTheme.PaintThemeBackdrop(g, ClientRectangle);

        using var borderPen = new Pen(AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.28f), 1f);
        g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
    }

    private void PaintHeader(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);

        AgTheme.PaintAuroraHeaderGlow(g, _headerPanel.ClientRectangle, 0.26f);

        int sheenAlpha = AgTheme.IsLight ? 160 : 40;
        using var sheen = new Pen(Color.FromArgb(sheenAlpha, 255, 255, 255), 1f);
        g.DrawLine(sheen, 12, 0.5f, _headerPanel.Width - 12, 0.5f);

        using var div = new Pen(AgTheme.Border, 1f);
        g.DrawLine(div, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);

        AgTheme.PaintLogoBadge(g, new RectangleF(18, 37, 34, 34));

        using var titleFont = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
        using var subFont = new Font("Microsoft YaHei UI", 9f);
        AgTheme.DrawSharpTransparentText(g, "ZF翻译", titleFont, new Rectangle(61, 33, 200, 24), AgTheme.Fg);
        AgTheme.DrawSharpTransparentText(g, $"Antigravity 极光风格 · {AgTheme.Current.Name} · 零等待全局翻译", subFont, new Rectangle(61, 57, 320, 20), AgTheme.Muted);

        // Right mode pill
        var badgeRect = new RectangleF(_headerPanel.Width - 138, 12, 120, 22);
        var badgeFill = AgTheme.Blend(AgTheme.Success, AgTheme.CardBg, AgTheme.IsLight ? 0.12f : 0.16f);
        using var bp = AgTheme.RoundedRect(badgeRect, 11);
        using var bFill = new SolidBrush(badgeFill);
        g.FillPath(bFill, bp);
        using var bPen = new Pen(Color.FromArgb(120, AgTheme.Success), 1f);
        g.DrawPath(bPen, bp);
        using var bFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        var modeText = AgTheme.IsLight ? "● LIGHT THEME" : "● DARK THEME";
        AgTheme.DrawSharpText(g, modeText, bFont, Rectangle.Round(badgeRect), AgTheme.Success, badgeFill);

        // Right shortcut hint pill
        var kbdRect = new RectangleF(_headerPanel.Width - 176, 44, 158, 25);
        using var kp = AgTheme.RoundedRect(kbdRect, 7);
        using var kFill = new SolidBrush(AgTheme.CardBg);
        g.FillPath(kFill, kp);
        using var kPen = new Pen(AgTheme.Border, 1f);
        g.DrawPath(kPen, kp);
        using var kFont = new Font("Segoe UI", 9f);
        var kText = $"{_popupKeyPill.CurrentHotkey.ToDisplayString()}  /  {_replaceKeyPill.CurrentHotkey.ToDisplayString()}";
        AgTheme.DrawSharpText(g, kText, kFont, Rectangle.Round(kbdRect), AgTheme.Muted, AgTheme.CardBg);
    }

    private Label AddPrimaryLabel(AgGlassCard parent, string text, int x, int y)
    {
        var lbl = new Label
        {
            Text = text,
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold),
            ForeColor = AgTheme.Fg,
            AutoSize = true,
            BackColor = parent.EffectiveSurfaceColor,
            Location = new Point(x, y)
        };
        _primaryLabels.Add(lbl);
        _cardLabels.Add((lbl, parent));
        parent.Controls.Add(lbl);
        return lbl;
    }

    private Label AddMutedLabel(AgGlassCard parent, string text, int x, int y)
    {
        var lbl = new Label
        {
            Text = text,
            Font = new Font("Microsoft YaHei UI", 9f),
            ForeColor = AgTheme.Muted,
            AutoSize = true,
            BackColor = parent.EffectiveSurfaceColor,
            Location = new Point(x, y)
        };
        _mutedLabels.Add(lbl);
        _cardLabels.Add((lbl, parent));
        parent.Controls.Add(lbl);
        return lbl;
    }

    private AgToggleSwitch AddToggleRow(AgGlassCard parent, string text, bool initial, int y)
    {
        var lbl = new Label
        {
            Text = text,
            Font = new Font("Microsoft YaHei UI", 9f),
            ForeColor = AgTheme.FgSoft,
            AutoSize = true,
            BackColor = parent.EffectiveSurfaceColor,
            Location = new Point(15, y + 3),
            Cursor = Cursors.Hand
        };
        _softLabels.Add(lbl);
        _cardLabels.Add((lbl, parent));

        var toggle = new AgToggleSwitch
        {
            Checked = initial,
            Location = new Point(parent.Width - 57, y)
        };
        lbl.Click += (_, _) => toggle.Checked = !toggle.Checked;

        parent.Controls.Add(lbl);
        parent.Controls.Add(toggle);
        return toggle;
    }

    private void RefreshAllColors()
    {
        BackColor = AgTheme.ModalBg;
        ForeColor = AgTheme.Fg;

        if (IsHandleCreated)
            Win32.ApplyWin11DarkRoundedCorners(Handle, AgTheme.IsLight);

        foreach (var l in _primaryLabels) l.ForeColor = AgTheme.Fg;
        foreach (var l in _softLabels) l.ForeColor = AgTheme.FgSoft;
        foreach (var l in _mutedLabels) l.ForeColor = AgTheme.Muted;
        foreach (var (lbl, card) in _cardLabels) lbl.BackColor = card.EffectiveSurfaceColor;

        _themeBadgeLabel.Text = AgTheme.Current.Name;
        _themeBadgeLabel.ForeColor = AgTheme.Accent;
        _accentNameLabel.Text = $"· {AgTheme.CurrentAccentOption.Name}";
        _accentNameLabel.ForeColor = AgTheme.Accent;

        _tryBox.BackColor = AgTheme.InputBg;
        _tryBox.ForeColor = AgTheme.Fg;
        _footerPanel.BackColor = AgTheme.FooterBg;
        _statusLabel.BackColor = AgTheme.FooterBg;
        _statusLabel.ForeColor = AgTheme.Muted;
        _statusDotColor = AgTheme.Success;

        Invalidate(true);
        _headerPanel.Invalidate();
        _hotkeyCard.Invalidate();
        _popupKeyPill.Invalidate();
        _replaceKeyPill.Invalidate();
        _themeCard.Invalidate();
        _themeGrid.Invalidate();
        _accentPicker.Invalidate();
        _engineCard.Invalidate();
        _engineSeg.Invalidate();
        _langSeg.Invalidate();
        _behaviorCard.Invalidate();
        _autoSelectToggle.Invalidate();
        _restoreClipToggle.Invalidate();
        _autoCopyToggle.Invalidate();
        _autoStartToggle.Invalidate();
        _playgroundCard.Invalidate();
        _footerPanel.Invalidate();
        _sponsorBtn.Invalidate();
        _saveBtn.Invalidate();
        _hideBtn.Invalidate();
    }

    private void SaveClicked(object? sender, EventArgs e)
    {
        _config.PopupHotkey = _popupKeyPill.CurrentHotkey;
        _config.ReplaceHotkey = _replaceKeyPill.CurrentHotkey;
        _config.ThemeIndex = _themeGrid.SelectedIndex;
        _config.AccentIndex = _accentPicker.SelectedIndex;
        _config.Engine = (EngineMode)_engineSeg.SelectedIndex;
        _config.ForeignTargetLang = ForeignLanguages[_langSeg.SelectedIndex].Code;
        _config.AutoSelectAllOnReplace = _autoSelectToggle.Checked;
        _config.RestoreClipboard = _restoreClipToggle.Checked;
        _config.AutoCopyOnPopup = _autoCopyToggle.Checked;
        _config.AutoStart = _autoStartToggle.Checked;

        _config.Save();
        AppConfig.ApplyAutoStart(_config.AutoStart);
        _onSaved();

        _headerPanel.Invalidate();
        _statusDotColor = AgTheme.Success;
        _statusLabel.ForeColor = AgTheme.Success;
        _statusLabel.Text = "✓ 配置已保存并生效！";
        _footerPanel.Invalidate();
    }

    private void WireDrag(Control ctrl)
    {
        ctrl.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStart = e.Location;
            }
        };
        ctrl.MouseMove += (_, e) =>
        {
            if (_dragging)
            {
                Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y);
            }
        };
        ctrl.MouseUp += (_, _) => _dragging = false;
    }
}
