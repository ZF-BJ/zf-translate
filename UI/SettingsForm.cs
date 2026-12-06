using System.Drawing.Drawing2D;
using FlashTranslate.Config;
using FlashTranslate.Native;
using FlashTranslate.Services;

namespace FlashTranslate.UI;

/// <summary>
/// ZF翻译 · Antigravity Studio 极光控制中心
/// 全窗 WS_EX_COMPOSITED 零屏闪合成 + 120fps 高帧率主题/控件动效 + 实时热键冲突预警
/// </summary>
public sealed class SettingsForm : Form
{
    private readonly AppConfig _config;
    private readonly Action _onSaved;
    private readonly Action _onThemeChanged;
    private readonly Func<bool, Task> _onCheckUpdate;
    private readonly Action<bool> _onRecordingStateChanged;
    private readonly Func<HotkeySetting, int, string?> _probeConflict;

    private readonly Panel _headerPanel;
    private readonly AgTrafficLights _trafficLights;
    private readonly AgPillButton _updateBtn;
    private readonly AgGlassCard _hotkeyCard;
    private readonly AgHotkeyPill _popupKeyPill;
    private readonly AgHotkeyPill _replaceKeyPill;
    private readonly AgHotkeyPill _ocrKeyPill;
    private readonly AgGlassCard _themeCard;
    private readonly AgThemeGrid _themeGrid;
    private readonly AgAccentPicker _accentPicker;
    private readonly AgCardText _themeBadgeLabel;
    private readonly AgCardText _accentNameLabel;
    private readonly AgGlassCard _engineCard;
    private readonly AgSegmentedControl _engineSeg;
    private readonly AgSegmentedControl _langSeg;
    private readonly AgGlassCard _behaviorCard;
    private readonly AgToggleSwitch _autoSelectToggle;
    private readonly AgToggleSwitch _smartJoinToggle;
    private readonly AgToggleSwitch _restoreClipToggle;
    private readonly AgToggleSwitch _autoCopyToggle;
    private readonly AgToggleSwitch _autoStartToggle;
    private readonly AgGlassCard _playgroundCard;
    private readonly TextBox _tryBox;
    private readonly Panel _footerPanel;
    private string _statusText = "三热键已就绪 · 实时生效";
    private bool _statusUseMuted = true;
    private Color _statusTextColor = AgTheme.Muted;
    private readonly AgPillButton _sponsorBtn;
    private readonly AgPillButton _hideBtn;
    private readonly AgPillButton _saveBtn;

    private Point _dragStart;
    private bool _dragging;
    private bool _tryBoxFocused;
    private Color _statusDotColor = AgTheme.Success;
    private bool _lastDwmIsLight;

    private static readonly Font HeaderTitleFont = new("Microsoft YaHei UI", 13f, FontStyle.Bold);
    private static readonly Font HeaderSubFont = new("Microsoft YaHei UI", 9f);
    private static readonly Font CardBodyFont = new("Microsoft YaHei UI", 9f, FontStyle.Regular);
    private static readonly Font CardBoldFont = new("Microsoft YaHei UI", 9f, FontStyle.Bold);
    private static readonly Font CardTitleFont = new("Microsoft YaHei UI", 9.5f, FontStyle.Bold);

    private static readonly (string Code, string Label)[] ForeignLanguages =
    [
        ("en", "EN 英语"),
        ("ja", "JA 日语"),
        ("ko", "KO 韩语"),
        ("fr", "FR 法语"),
        ("de", "DE 德语")
    ];

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // Full-window atomic compositing: eliminates all flicker/tearing across children!
            cp.ExStyle |= Win32.WS_EX_COMPOSITED;
            return cp;
        }
    }

    public SettingsForm(
        AppConfig config,
        Icon appIcon,
        Action onSaved,
        Action onThemeChanged,
        Func<bool, Task> onCheckUpdate,
        Action<bool> onRecordingStateChanged,
        Func<HotkeySetting, int, string?> probeConflict)
    {
        _config = config;
        _onSaved = onSaved;
        _onThemeChanged = onThemeChanged;
        _onCheckUpdate = onCheckUpdate;
        _onRecordingStateChanged = onRecordingStateChanged;
        _probeConflict = probeConflict;
        _lastDwmIsLight = AgTheme.IsLight;

        Text = "ZF翻译 · Antigravity Control Center";
        Icon = appIcon;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque, true);
        DoubleBuffered = true;
        BackColor = AgTheme.ModalBg;
        ForeColor = AgTheme.Fg;
        Font = new Font("Microsoft YaHei UI", 9f);
        ClientSize = new Size(572, 782);

        // === 1. Top Aurora Header ===
        _headerPanel = new DoubleBufferedPanel
        {
            Location = new Point(1, 1),
            Size = new Size(ClientSize.Width - 2, 86),
            Tag = "header",
            Cursor = Cursors.SizeAll
        };
        _headerPanel.Paint += PaintHeader;

        _trafficLights = new AgTrafficLights { Location = new Point(18, 11) };
        _trafficLights.CloseClicked += (_, _) => Hide();
        _trafficLights.MinimizeClicked += (_, _) => WindowState = FormWindowState.Minimized;

        _updateBtn = new AgPillButton
        {
            Text = $"✦ 检查更新 v{AppConfig.CurrentVersion}",
            Variant = AgButtonVariant.Secondary,
            CornerRadius = 12,
            Size = new Size(148, 28),
            Location = new Point(_headerPanel.Width - 166, 38),
            Font = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Bold)
        };
        _updateBtn.Click += async (_, _) =>
        {
            _updateBtn.Enabled = false;
            _updateBtn.Text = "正在检查...";
            try { await _onCheckUpdate(true); }
            finally { if (!IsDisposed) _updateBtn.Enabled = true; }
        };

        _headerPanel.Controls.AddRange([_trafficLights, _updateBtn]);
        WireDrag(_headerPanel);

        int padX = 18;
        int cardW = ClientSize.Width - padX * 2;
        int y = 96;

        // === 2. Highlighted Tri-Hotkey Card ===
        _hotkeyCard = new AgGlassCard
        {
            Location = new Point(padX, y),
            Size = new Size(cardW, 86),
            CornerRadius = 14,
            Highlighted = true
        };

        int colW = (cardW - 30 - 20) / 3;
        int x1 = 15;
        int x2 = x1 + colW + 10;
        int x3 = x2 + colW + 10;

        AddLabel(_hotkeyCard, "看别人 · 划词", x1, 9, colW, 20, AgTextRole.Primary, bold: true, size: 9.5f);
        AddLabel(_hotkeyCard, "选中秒弹浮岛", x1, 28, colW, 18, AgTextRole.Muted);
        _popupKeyPill = new AgHotkeyPill(_config.PopupHotkey) { Location = new Point(x1, 48), Size = new Size(colW, 29) };

        AddLabel(_hotkeyCard, "发自己 · 替换", x2, 9, colW, 20, AgTextRole.Primary, bold: true, size: 9.5f);
        AddLabel(_hotkeyCard, "输入框原地翻译", x2, 28, colW, 18, AgTextRole.Muted);
        _replaceKeyPill = new AgHotkeyPill(_config.ReplaceHotkey) { Location = new Point(x2, 48), Size = new Size(colW, 29) };

        AddLabel(_hotkeyCard, "看图片 · OCR", x3, 9, colW, 20, AgTextRole.Primary, bold: true, size: 9.5f);
        AddLabel(_hotkeyCard, "截图离线识字翻", x3, 28, colW, 18, AgTextRole.Muted);
        _ocrKeyPill = new AgHotkeyPill(_config.OcrHotkey) { Location = new Point(x3, 48), Size = new Size(colW, 29) };

        _popupKeyPill.RecordingStateChanged += r => _onRecordingStateChanged(r);
        _replaceKeyPill.RecordingStateChanged += r => _onRecordingStateChanged(r);
        _ocrKeyPill.RecordingStateChanged += r => _onRecordingStateChanged(r);

        _popupKeyPill.HotkeyChanged += (_, _) => ValidateHotkeysRealtime(showOkMessage: true);
        _replaceKeyPill.HotkeyChanged += (_, _) => ValidateHotkeysRealtime(showOkMessage: true);
        _ocrKeyPill.HotkeyChanged += (_, _) => ValidateHotkeysRealtime(showOkMessage: true);

        _hotkeyCard.Controls.AddRange([_popupKeyPill, _replaceKeyPill, _ocrKeyPill]);
        y += _hotkeyCard.Height + 10;

        // === 3. Antigravity 8-Theme + 7-Accent Live Palette Card ===
        _themeCard = new AgGlassCard
        {
            Location = new Point(padX, y),
            Size = new Size(cardW, 158),
            CornerRadius = 14
        };

        AddLabel(_themeCard, "架构主题 · 8 套预设（深/浅背景同步切换）", 15, 9, 340, 20, AgTextRole.Muted);
        _themeBadgeLabel = AddLabel(_themeCard, AgTheme.Current.Name, cardW - 115, 9, 100, 20, AgTextRole.Accent, bold: true,
            align: TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

        _themeGrid = new AgThemeGrid
        {
            Location = new Point(13, 31),
            Size = new Size(cardW - 26, 82),
            SelectedIndex = _config.ThemeIndex
        };
        _themeGrid.ThemeChanged += (_, _) =>
        {
            _config.ThemeIndex = _themeGrid.SelectedIndex;
            _themeBadgeLabel.Text = AgTheme.Themes[_themeGrid.SelectedIndex].Name;
            AgTheme.AnimateTo(this, _themeGrid.SelectedIndex, _accentPicker?.SelectedIndex ?? _config.AccentIndex,
                RenderAnimationFrame, OnThemeTransitionFinished, durationMs: 250);
        };

        AddLabel(_themeCard, "强调色调色", 15, 123, 76, 20, AgTextRole.Muted);
        _accentNameLabel = AddLabel(_themeCard, $"· {AgTheme.CurrentAccentOption.Name}", 92, 123, 120, 20, AgTextRole.Accent, bold: true);

        _accentPicker = new AgAccentPicker
        {
            Location = new Point(cardW - 236, 118),
            SelectedIndex = _config.AccentIndex
        };
        _accentPicker.AccentChanged += (_, _) =>
        {
            _config.AccentIndex = _accentPicker.SelectedIndex;
            _accentNameLabel.Text = $"· {AgTheme.Accents[_accentPicker.SelectedIndex].Name}";
            AgTheme.AnimateTo(this, _themeGrid.SelectedIndex, _accentPicker.SelectedIndex,
                RenderAnimationFrame, OnThemeTransitionFinished, durationMs: 220);
        };

        _themeCard.Controls.AddRange([_themeGrid, _accentPicker]);
        y += _themeCard.Height + 10;

        // === 4. Engine & Target Language Card ===
        _engineCard = new AgGlassCard
        {
            Location = new Point(padX, y),
            Size = new Size(cardW, 120),
            CornerRadius = 14
        };

        AddLabel(_engineCard, "免费翻译引擎策略（免 API Key）", 15, 8, 300, 20, AgTextRole.Muted);
        _engineSeg = new AgSegmentedControl
        {
            Location = new Point(15, 30),
            Size = new Size(cardW - 30, 30),
            Font = new Font("Microsoft YaHei UI", 9f),
            Items = ["✦ 三引擎竞速（推荐）", "Google 双节点", "微软 Bing 直连"],
            SelectedIndex = Math.Clamp((int)_config.Engine, 0, 2)
        };

        AddLabel(_engineCard, "中文翻译目标外语（外语自动译为简体中文）", 15, 64, 340, 20, AgTextRole.Muted);
        _langSeg = new AgSegmentedControl
        {
            Location = new Point(15, 85),
            Size = new Size(cardW - 30, 27),
            Font = new Font("Microsoft YaHei UI", 9f),
            Items = ForeignLanguages.Select(x => x.Label).ToArray()
        };
        int langIdx = Array.FindIndex(ForeignLanguages, l => l.Code == _config.ForeignTargetLang);
        _langSeg.SelectedIndex = langIdx >= 0 ? langIdx : 0;

        _engineCard.Controls.AddRange([_engineSeg, _langSeg]);
        y += _engineCard.Height + 10;

        // === 5. Behavior Toggle Switches Card (5 rows) ===
        _behaviorCard = new AgGlassCard
        {
            Location = new Point(padX, y),
            Size = new Size(cardW, 146),
            CornerRadius = 14
        };

        int rowY = 9;
        _autoSelectToggle = AddToggleRow(_behaviorCard, "输入框未选中文字时，按替换键自动全选整框", _config.AutoSelectAllOnReplace, rowY);
        rowY += 26;
        _smartJoinToggle = AddToggleRow(_behaviorCard, "PDF / 论文智能去换行（自动合并句中硬回车）", _config.SmartJoinLines, rowY);
        rowY += 26;
        _restoreClipToggle = AddToggleRow(_behaviorCard, "翻译 / 替换完成后自动恢复原剪贴板内容", _config.RestoreClipboard, rowY);
        rowY += 26;
        _autoCopyToggle = AddToggleRow(_behaviorCard, "划词浮岛翻译完成后自动复制译文", _config.AutoCopyOnPopup, rowY);
        rowY += 26;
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
            AgTheme.ConfigureHighQuality(g);
            var r = new RectangleF(1f, 1f, _playgroundCard.Width - 2.5f, _playgroundCard.Height - 2.5f);
            using var p = AgTheme.RoundedRect(r, 12.5f);
            using var pen = new Pen(AgTheme.Accent, 1.5f);
            g.DrawPath(pen, p);
        };

        AddLabel(_playgroundCard, "✦ 体验舱 · 按 `+W 秒替换，选中按 `+Q 双语弹窗，任意处按 `+S 截图 OCR", 12, 6, cardW - 24, 18, AgTextRole.Muted);

        _tryBox = new TextBox
        {
            Location = new Point(12, 26),
            Size = new Size(cardW - 24, 41),
            Multiline = true,
            BorderStyle = BorderStyle.None,
            BackColor = AgTheme.InputBg,
            ForeColor = AgTheme.Fg,
            Font = new Font("Microsoft YaHei UI", 9.5f),
            Text = "你好，把光标放这里直接按 `+W 试试秒变英文！（键盘左上角波浪键 ` + W）\r\nSelect this line and press `+Q to preview bilingual popup & speech."
        };
        _tryBox.GotFocus += (_, _) => { _tryBoxFocused = true; _playgroundCard.Invalidate(); };
        _tryBox.LostFocus += (_, _) => { _tryBoxFocused = false; _playgroundCard.Invalidate(); };
        _playgroundCard.Controls.Add(_tryBox);

        // === 7. Bottom Footer Bar ===
        _footerPanel = new DoubleBufferedPanel
        {
            Location = new Point(1, ClientSize.Height - 50),
            Size = new Size(ClientSize.Width - 2, 49),
            Tag = "footer"
        };
        _footerPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            AgTheme.ConfigureHighQuality(g);
            using var bg = new SolidBrush(AgTheme.FooterBg);
            g.FillRectangle(bg, _footerPanel.ClientRectangle);

            using var line = new Pen(AgTheme.Border, 1f);
            g.DrawLine(line, 0, 0, _footerPanel.Width, 0);

            int cy = _footerPanel.Height / 2;
            using var halo = new SolidBrush(Color.FromArgb(65, _statusDotColor));
            g.FillEllipse(halo, 18, cy - 6, 12, 12);
            using var dot = new SolidBrush(_statusDotColor);
            g.FillEllipse(dot, 20.5f, cy - 3.5f, 7, 7);

            var statusFg = _statusUseMuted ? AgTheme.Muted : _statusTextColor;
            AgTheme.DrawSharpText(g, _statusText, CardBodyFont, new Rectangle(36, 13, 204, 22),
                statusFg, AgTheme.FooterBg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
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

        _footerPanel.Controls.AddRange([_sponsorBtn, _hideBtn, _saveBtn]);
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

    public void SetUpdateStatusBadge(UpdateCheckResult? result, string? errorText = null)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(() => SetUpdateStatusBadge(result, errorText)); return; }

        if (errorText != null)
        {
            _updateBtn.Text = $"✦ 检查更新 v{AppConfig.CurrentVersion}";
            _updateBtn.ActiveHighlight = false;
            SetFooterStatus(errorText, AgTheme.Warning);
            return;
        }

        if (result == null) return;

        if (result.HasUpdate)
        {
            _updateBtn.Text = $"✦ 发现新版 v{result.LatestVersion}";
            _updateBtn.ActiveHighlight = true;
            SetFooterStatus($"发现新版本 v{result.LatestVersion}，点右上角更新", AgTheme.Success);
        }
        else
        {
            _updateBtn.Text = $"✓ 已是最新 v{AppConfig.CurrentVersion}";
            _updateBtn.ActiveHighlight = false;
        }
        _updateBtn.Invalidate();
    }

    private void SetFooterStatus(string text, Color color, bool mutedText = false)
    {
        _statusDotColor = color;
        _statusUseMuted = mutedText;
        _statusTextColor = color;
        _statusText = text;
        _footerPanel.Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Win32.ApplyWin11DarkRoundedCorners(Handle, AgTheme.IsLight);
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var state = g.Save();
        // Exclude all opaque top-level cards/header/footer so GDI+ only scales the 8% visible margin gutters!
        for (int i = 0; i < Controls.Count; i++)
        {
            var c = Controls[i];
            if (c.Visible) g.ExcludeClip(c.Bounds);
        }
        AgTheme.DrawCachedBackdrop(g, ClientRectangle);
        g.Restore(state);

        using var borderPen = new Pen(AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.28f), 1f);
        g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
    }

    private void PaintHeader(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.DrawCachedHeaderBackdrop(g, _headerPanel.ClientRectangle);

        AgTheme.ConfigureHighQuality(g);

        int sheenAlpha = AgTheme.IsLight ? 160 : 40;
        using var sheen = new Pen(Color.FromArgb(sheenAlpha, 255, 255, 255), 1f);
        g.DrawLine(sheen, 12, 0.5f, _headerPanel.Width - 12, 0.5f);

        using var div = new Pen(AgTheme.Border, 1f);
        g.DrawLine(div, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);

        AgTheme.PaintLogoBadge(g, new RectangleF(18, 37, 34, 34));

        AgTheme.DrawSharpTransparentText(g, "ZF翻译", HeaderTitleFont, new Rectangle(61, 33, 200, 24), AgTheme.Fg);
        AgTheme.DrawSharpTransparentText(g, $"Antigravity 极光风格 · {AgTheme.Current.Name} · 全局双向 + OCR", HeaderSubFont, new Rectangle(61, 57, 340, 20), AgTheme.Muted);
    }

    public bool ValidateHotkeysRealtime(bool showOkMessage = false)
    {
        var pills = new (AgHotkeyPill Pill, int Id, string Name)[]
        {
            (_popupKeyPill, 1001, "划词"),
            (_replaceKeyPill, 1002, "替换"),
            (_ocrKeyPill, 1003, "截图OCR")
        };

        foreach (var (pill, _, _) in pills)
            pill.SetConflict(null);

        string? firstError = null;

        for (int i = 0; i < pills.Length; i++)
        {
            for (int j = i + 1; j < pills.Length; j++)
            {
                var a = pills[i].Pill.CurrentHotkey;
                var b = pills[j].Pill.CurrentHotkey;
                if (a.Modifiers == b.Modifiers && a.Key == b.Key)
                {
                    string msg = $"「{pills[i].Name}」与「{pills[j].Name}」热键重复，请更换";
                    pills[i].Pill.SetConflict(msg);
                    pills[j].Pill.SetConflict(msg);
                    firstError ??= msg;
                }
            }
        }

        foreach (var (pill, id, _) in pills)
        {
            if (pill.HasConflict) continue;
            var extErr = _probeConflict(pill.CurrentHotkey, id);
            if (!string.IsNullOrEmpty(extErr))
            {
                pill.SetConflict(extErr);
                firstError ??= extErr;
            }
        }

        if (firstError != null)
        {
            SetFooterStatus($"⚠ {firstError}", AgTheme.Error);
            return false;
        }

        if (showOkMessage)
        {
            SetFooterStatus("✓ 热键检测通过，无冲突（点保存生效）", AgTheme.Success);
        }
        return true;
    }

    private static AgCardText AddLabel(
        AgGlassCard parent,
        string text,
        int x,
        int y,
        int w,
        int h,
        AgTextRole role,
        bool bold = false,
        float size = 9f,
        TextFormatFlags align = TextFormatFlags.Left | TextFormatFlags.VerticalCenter,
        Action? onClick = null)
    {
        var font = size > 9.1f ? CardTitleFont : (bold ? CardBoldFont : CardBodyFont);
        return parent.AddText(text, x, y, w, h, role, font, align, onClick);
    }

    private static AgToggleSwitch AddToggleRow(AgGlassCard parent, string text, bool initial, int y)
    {
        var toggle = new AgToggleSwitch
        {
            Checked = initial,
            Location = new Point(parent.Width - 57, y)
        };
        AddLabel(parent, text, 15, y + 2, parent.Width - 78, 20, AgTextRole.Soft,
            onClick: () => toggle.Checked = !toggle.Checked);

        parent.Controls.Add(toggle);
        return toggle;
    }

    /// <summary>
    /// 120fps 动画单帧刷新：零子控件属性抖动、零 DWM 重入、整窗 WS_EX_COMPOSITED 原子合成，彻底消灭屏闪！
    /// </summary>
    private void RenderAnimationFrame()
    {
        if (IsDisposed) return;

        // Only update native TextBox when color visibly changes
        var inputBg = AgTheme.InputBg;
        var fg = AgTheme.Fg;
        if (_tryBox.BackColor != inputBg) _tryBox.BackColor = inputBg;
        if (_tryBox.ForeColor != fg) _tryBox.ForeColor = fg;

        Invalidate(true);
        Update();
    }

    private void OnThemeTransitionFinished()
    {
        if (IsDisposed) return;

        // Update Win11 DWM shadow/frame mode ONLY ONCE at end of transition to avoid DWM frame flicker
        if (IsHandleCreated && _lastDwmIsLight != AgTheme.IsLight)
        {
            _lastDwmIsLight = AgTheme.IsLight;
            Win32.ApplyWin11DarkRoundedCorners(Handle, AgTheme.IsLight);
        }

        RenderAnimationFrame();
        _onThemeChanged();
    }

    private void SaveClicked(object? sender, EventArgs e)
    {
        if (!ValidateHotkeysRealtime(showOkMessage: false))
        {
            System.Media.SystemSounds.Beep.Play();
            return;
        }

        _config.PopupHotkey = _popupKeyPill.CurrentHotkey;
        _config.ReplaceHotkey = _replaceKeyPill.CurrentHotkey;
        _config.OcrHotkey = _ocrKeyPill.CurrentHotkey;
        _config.ThemeIndex = _themeGrid.SelectedIndex;
        _config.AccentIndex = _accentPicker.SelectedIndex;
        _config.Engine = (EngineMode)_engineSeg.SelectedIndex;
        _config.ForeignTargetLang = ForeignLanguages[_langSeg.SelectedIndex].Code;
        _config.AutoSelectAllOnReplace = _autoSelectToggle.Checked;
        _config.SmartJoinLines = _smartJoinToggle.Checked;
        _config.RestoreClipboard = _restoreClipToggle.Checked;
        _config.AutoCopyOnPopup = _autoCopyToggle.Checked;
        _config.AutoStart = _autoStartToggle.Checked;

        _config.Save();
        AppConfig.ApplyAutoStart(_config.AutoStart);
        _onSaved();

        _headerPanel.Invalidate();
        SetFooterStatus("✓ 配置已保存并生效！", AgTheme.Success);
    }

    private void WireDrag(Control ctrl)
    {
        ctrl.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) { _dragging = true; _dragStart = e.Location; }
        };
        ctrl.MouseMove += (_, e) =>
        {
            if (_dragging) Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y);
        };
        ctrl.MouseUp += (_, _) => _dragging = false;
    }

    private sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.Opaque |
                     ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
    }
}
