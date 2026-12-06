using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using FlashTranslate.Native;
using FlashTranslate.Services;

namespace FlashTranslate.UI;

/// <summary>
/// ZF翻译 极光双语对照浮岛：上方完整原文（可滚动/复制/改字重翻），下方完整译文（可朗读/替换/复制）
/// </summary>
public sealed class PopupForm : Form
{
    private readonly Panel _headerPanel;
    private readonly AgSegmentedControl _quickLangSeg;
    private readonly AgPillButton _pinButton;
    private readonly AgPillButton _closeButton;

    private readonly AgGlassCard _sourceCard;
    private readonly Label _sourceTagLabel;
    private readonly AgPillButton _copySourceBtn;
    private readonly RichTextBox _sourceBox;

    private readonly AgGlassCard _resultCard;
    private readonly Label _resultTagLabel;
    private readonly RichTextBox _resultBox;

    private readonly Panel _footerPanel;
    private readonly Label _metaLabel;
    private readonly AgPillButton _speakButton;
    private readonly AgPillButton _copyButton;
    private readonly AgPillButton _replaceButton;

    private bool _pinned;
    private string _currentSourceText = "";
    private string _currentTranslatedText = "";
    private string _currentTargetLang = "zh-CN";
    private bool _suppressLangChange;
    private Point _dragStart;
    private bool _dragging;
    private Color _statusDotColor = AgTheme.Accent;

    private IntPtr _mouseHook = IntPtr.Zero;
    private Win32.LowLevelMouseProc? _mouseHookDelegate;

    public event Func<string, string, Task>? RetranslateRequested;
    public event Func<string, Task>? ReplaceRequested;
    public event Func<string, string, Task>? SpeakRequested;
    public event Action? StopSpeakRequested;

    private static readonly (string Code, string ShortLabel, string FullLabel)[] QuickLangs =
    [
        ("zh-CN", "中", "简体中文"),
        ("en", "EN", "English"),
        ("ja", "日", "日本語"),
        ("ko", "韩", "한국어")
    ];

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Win32.WS_EX_TOPMOST | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_COMPOSITED;
            return cp;
        }
    }

    public PopupForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = AgTheme.ModalBg;
        ForeColor = AgTheme.Fg;
        Font = new Font("Microsoft YaHei UI", 9.5f);
        Width = 468;
        Height = 320;

        // === 1. Header Bar ===
        _headerPanel = new Panel
        {
            Location = new Point(14, 10),
            Size = new Size(Width - 28, 34),
            BackColor = Color.Transparent,
            Cursor = Cursors.SizeAll
        };
        _headerPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            AgTheme.ConfigureHighQuality(g);
            AgTheme.PaintLogoBadge(g, new RectangleF(0, 5, 24, 24));

            using var titleFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            AgTheme.DrawSharpTransparentText(g, "ZF翻译 · 双语对照", titleFont, new Rectangle(31, 6, 150, 22), AgTheme.Fg);
        };

        _closeButton = new AgPillButton
        {
            Text = "×",
            Variant = AgButtonVariant.Ghost,
            CornerRadius = 8,
            Size = new Size(28, 26),
            Font = new Font("Segoe UI", 11.5f)
        };
        _closeButton.Click += (_, _) => HidePopup();

        _pinButton = new AgPillButton
        {
            Text = "📌",
            Variant = AgButtonVariant.Ghost,
            CornerRadius = 8,
            Size = new Size(28, 26),
            Font = new Font("Segoe UI Emoji", 8.5f)
        };
        _pinButton.Click += (_, _) =>
        {
            _pinned = !_pinned;
            _pinButton.ActiveHighlight = _pinned;
            _pinButton.Invalidate();
        };

        _quickLangSeg = new AgSegmentedControl
        {
            Items = QuickLangs.Select(x => x.ShortLabel).ToArray(),
            Size = new Size(148, 26),
            Font = new Font("Microsoft YaHei UI", 8.5f)
        };
        _quickLangSeg.SelectedIndexChanged += async (_, _) =>
        {
            if (_suppressLangChange || string.IsNullOrEmpty(_currentSourceText)) return;
            var code = QuickLangs[_quickLangSeg.SelectedIndex].Code;
            if (RetranslateRequested != null)
                await RetranslateRequested(_currentSourceText, code);
        };

        _headerPanel.Controls.AddRange([_quickLangSeg, _pinButton, _closeButton]);
        WireDrag(_headerPanel);

        // === 2. Source Text Card (Full scrollable original text) ===
        _sourceCard = new AgGlassCard
        {
            CornerRadius = 12,
            UseInputSurface = true
        };

        _sourceTagLabel = new Label
        {
            Text = "原文（可修改 · Ctrl+Enter 重翻）",
            Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
            ForeColor = AgTheme.Muted,
            BackColor = _sourceCard.EffectiveSurfaceColor,
            AutoSize = true,
            Location = new Point(11, 7)
        };

        _copySourceBtn = new AgPillButton
        {
            Text = "复制原文",
            Variant = AgButtonVariant.Ghost,
            CornerRadius = 6,
            Size = new Size(64, 20),
            Font = new Font("Microsoft YaHei UI", 8.25f, FontStyle.Regular)
        };
        _copySourceBtn.Click += async (_, _) =>
        {
            if (string.IsNullOrEmpty(_currentSourceText)) return;
            ClipboardHelper.SafeSetText(_currentSourceText);
            _copySourceBtn.Text = "✓ 已复制";
            await Task.Delay(800);
            if (!IsDisposed) _copySourceBtn.Text = "复制原文";
        };

        _sourceBox = new RichTextBox
        {
            ReadOnly = false,
            BorderStyle = BorderStyle.None,
            BackColor = _sourceCard.EffectiveSurfaceColor,
            ForeColor = AgTheme.FgSoft,
            Font = new Font("Microsoft YaHei UI", 9.5f),
            ScrollBars = RichTextBoxScrollBars.Vertical,
            WordWrap = true,
            DetectUrls = false,
            TabStop = false
        };
        _sourceBox.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                HidePopup();
            }
            else if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                var edited = _sourceBox.Text.Trim();
                if (!string.IsNullOrEmpty(edited) && RetranslateRequested != null)
                {
                    _currentSourceText = edited;
                    await RetranslateRequested(edited, _currentTargetLang);
                }
            }
        };

        _sourceCard.Controls.AddRange([_sourceTagLabel, _copySourceBtn, _sourceBox]);

        // === 3. Translated Result Card (Full scrollable translated text) ===
        _resultCard = new AgGlassCard
        {
            CornerRadius = 12
        };

        _resultTagLabel = new Label
        {
            Text = "译文",
            Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
            ForeColor = AgTheme.Accent,
            BackColor = _resultCard.EffectiveSurfaceColor,
            AutoSize = true,
            Location = new Point(11, 7)
        };

        _resultBox = new RichTextBox
        {
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = _resultCard.EffectiveSurfaceColor,
            ForeColor = AgTheme.Fg,
            Font = new Font("Microsoft YaHei UI", 10.75f),
            ScrollBars = RichTextBoxScrollBars.Vertical,
            WordWrap = true,
            DetectUrls = false,
            TabStop = false
        };
        _resultBox.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) HidePopup(); };

        _resultCard.Controls.AddRange([_resultTagLabel, _resultBox]);

        // === 4. Footer Bar ===
        _footerPanel = new Panel
        {
            Height = 32,
            BackColor = Color.Transparent
        };
        _footerPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            AgTheme.ConfigureHighQuality(g);
            int cy = _footerPanel.Height / 2;
            using var glow = new SolidBrush(Color.FromArgb(65, _statusDotColor));
            g.FillEllipse(glow, 0, cy - 6, 12, 12);
            using var dot = new SolidBrush(_statusDotColor);
            g.FillEllipse(dot, 2.5f, cy - 3.5f, 7, 7);
        };

        _metaLabel = new Label
        {
            ForeColor = AgTheme.Muted,
            Font = new Font("Microsoft YaHei UI", 8.75f),
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            BackColor = Color.Transparent,
            Location = new Point(16, 4),
            Height = 24
        };

        _speakButton = new AgPillButton
        {
            Text = "朗读",
            Variant = AgButtonVariant.Secondary,
            CornerRadius = 8,
            Size = new Size(56, 28)
        };
        _speakButton.Click += async (_, _) =>
        {
            if (string.IsNullOrEmpty(_currentTranslatedText)) return;
            if (SpeakRequested != null)
                await SpeakRequested(_currentTranslatedText, _currentTargetLang);
        };

        _replaceButton = new AgPillButton
        {
            Text = "替换",
            Variant = AgButtonVariant.Secondary,
            CornerRadius = 8,
            Size = new Size(58, 28)
        };
        _replaceButton.Click += async (_, _) =>
        {
            if (string.IsNullOrEmpty(_currentTranslatedText)) return;
            var text = _currentTranslatedText;
            HidePopup();
            if (ReplaceRequested != null)
                await ReplaceRequested(text);
        };

        _copyButton = new AgPillButton
        {
            Text = "复制译文",
            Variant = AgButtonVariant.Primary,
            CornerRadius = 8,
            Size = new Size(82, 28)
        };
        _copyButton.Click += async (_, _) =>
        {
            if (string.IsNullOrEmpty(_currentTranslatedText)) return;
            ClipboardHelper.SafeSetText(_currentTranslatedText);
            _copyButton.Text = "✓ 已复制";
            await Task.Delay(900);
            if (!IsDisposed) _copyButton.Text = "复制译文";
        };

        _footerPanel.Controls.AddRange([_metaLabel, _speakButton, _replaceButton, _copyButton]);
        Controls.AddRange([_headerPanel, _sourceCard, _resultCard, _footerPanel]);

        LayoutCards("...", "...");
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Win32.ApplyWin11DarkRoundedCorners(Handle, AgTheme.IsLight);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);
        AgTheme.PaintThemeBackdrop(g, ClientRectangle);

        using var borderPen = new Pen(AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.34f), 1f);
        g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);

        int sheenAlpha = AgTheme.IsLight ? 180 : 45;
        using var sheen = new Pen(Color.FromArgb(sheenAlpha, 255, 255, 255), 1f);
        g.DrawLine(sheen, 10, 1, Width - 10, 1);
    }

    public void RefreshTheme()
    {
        BackColor = AgTheme.ModalBg;
        ForeColor = AgTheme.Fg;

        var srcBg = _sourceCard.EffectiveSurfaceColor;
        var resBg = _resultCard.EffectiveSurfaceColor;

        _sourceTagLabel.ForeColor = AgTheme.Muted;
        _sourceTagLabel.BackColor = srcBg;
        _sourceBox.BackColor = srcBg;
        _sourceBox.ForeColor = AgTheme.FgSoft;

        _resultTagLabel.ForeColor = AgTheme.Accent;
        _resultTagLabel.BackColor = resBg;
        _resultBox.BackColor = resBg;
        _resultBox.ForeColor = AgTheme.Fg;

        _metaLabel.ForeColor = AgTheme.Muted;

        if (IsHandleCreated)
            Win32.ApplyWin11DarkRoundedCorners(Handle, AgTheme.IsLight);

        Invalidate(true);
        _headerPanel.Invalidate();
        _quickLangSeg.Invalidate();
        _sourceCard.Invalidate();
        _copySourceBtn.Invalidate();
        _resultCard.Invalidate();
        _copyButton.Invalidate();
        _replaceButton.Invalidate();
        _speakButton.Invalidate();
        _footerPanel.Invalidate();
    }

    public void SetSpeakingState(bool playing)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(() => SetSpeakingState(playing)); return; }
        _speakButton.Text = playing ? "停止" : "朗读";
        _speakButton.ActiveHighlight = playing;
        _speakButton.Invalidate();
    }

    public void ShowLoading(Point anchor, string sourceText, string targetLang)
    {
        RefreshTheme();
        _currentSourceText = sourceText;
        _currentTranslatedText = "";
        _currentTargetLang = targetLang;
        _statusDotColor = AgTheme.Accent;

        SelectQuickLang(targetLang);
        UpdateTargetTagLabel(targetLang);
        _sourceBox.Text = sourceText;
        _resultBox.ForeColor = AgTheme.Muted;
        _resultBox.Text = "✦ 极光多引擎并发翻译中...";
        _metaLabel.Text = "Google + Bing 竞速中...";
        _copyButton.Text = "复制译文";
        _copyButton.Enabled = false;
        _replaceButton.Enabled = false;
        _speakButton.Enabled = false;
        _speakButton.Text = "朗读";
        _speakButton.ActiveHighlight = false;

        LayoutCards(sourceText, "✦ 极光多引擎并发翻译中...");
        PositionNearAnchor(anchor);

        if (!Visible)
        {
            Win32.ShowWindow(Handle, Win32.SW_SHOWNOACTIVATE);
            Visible = true;
            AgTheme.FadeInForm(this, 130);
        }
        Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, Left, Top, Width, Height,
            Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
        _footerPanel.Invalidate();

        InstallOutsideClickHook();
    }

    public void ShowResult(TranslationResult result)
    {
        _currentSourceText = result.SourceText;
        _currentTranslatedText = result.TranslatedText;
        _currentTargetLang = result.TargetLang;
        _statusDotColor = AgTheme.Success;

        SelectQuickLang(result.TargetLang);
        UpdateTargetTagLabel(result.TargetLang);
        _sourceBox.Text = result.SourceText;
        _resultBox.ForeColor = AgTheme.Fg;
        _resultBox.Text = result.TranslatedText;
        _metaLabel.Text = result.FromCache
            ? $"{result.EngineName} · 0ms 瞬出"
            : $"{result.EngineName} · {result.ElapsedMs}ms";
        _copyButton.Enabled = true;
        _replaceButton.Enabled = true;
        _speakButton.Enabled = true;

        LayoutCards(result.SourceText, result.TranslatedText);
        KeepInsideScreen();
        _footerPanel.Invalidate();
    }

    public void ShowError(string message)
    {
        _currentTranslatedText = "";
        _statusDotColor = AgTheme.Error;
        _resultBox.ForeColor = AgTheme.Error;
        _resultBox.Text = message;
        _metaLabel.Text = "请求失败";
        _copyButton.Enabled = false;
        _replaceButton.Enabled = false;
        _speakButton.Enabled = false;
        LayoutCards(_currentSourceText, message);
        KeepInsideScreen();
        _footerPanel.Invalidate();
    }

    public void HidePopup()
    {
        StopSpeakRequested?.Invoke();
        UninstallOutsideClickHook();
        Hide();
    }

    private void UpdateTargetTagLabel(string langCode)
    {
        var match = QuickLangs.FirstOrDefault(x => x.Code.Equals(langCode, StringComparison.OrdinalIgnoreCase));
        var label = string.IsNullOrEmpty(match.FullLabel) ? langCode : match.FullLabel;
        _resultTagLabel.Text = $"译文 · {label}";
    }

    private void SelectQuickLang(string langCode)
    {
        _suppressLangChange = true;
        try
        {
            int idx = Array.FindIndex(QuickLangs, x => x.Code.Equals(langCode, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) _quickLangSeg.SelectedIndex = idx;
        }
        finally
        {
            _suppressLangChange = false;
        }
    }

    /// <summary>根据原文与译文实际长度自适应双卡高度，长文自动出现滚动条，绝不截断成单行</summary>
    private void LayoutCards(string sourceText, string translatedText)
    {
        int maxLen = Math.Max(sourceText.Length, translatedText.Length);
        int targetWidth = maxLen > 120 ? 520 : 468;
        int padX = 14;
        int cardW = targetWidth - padX * 2;
        int innerTextW = cardW - 24;

        var (srcTextH, srcNeedScroll) = MeasureBoxHeight(sourceText, _sourceBox.Font, innerTextW, minH: 42, maxH: 185);
        var (resTextH, resNeedScroll) = MeasureBoxHeight(translatedText, _resultBox.Font, innerTextW, minH: 52, maxH: 260);

        _sourceBox.ScrollBars = srcNeedScroll ? RichTextBoxScrollBars.Vertical : RichTextBoxScrollBars.None;
        _resultBox.ScrollBars = resNeedScroll ? RichTextBoxScrollBars.Vertical : RichTextBoxScrollBars.None;

        int srcCardH = srcTextH + 38;
        int resCardH = resTextH + 40;

        // Header positions
        _headerPanel.SetBounds(padX, 10, cardW, 34);
        _closeButton.Location = new Point(cardW - 28, 4);
        _pinButton.Location = new Point(cardW - 60, 4);
        _quickLangSeg.Location = new Point(cardW - 216, 4);

        // Source Card
        int y = 50;
        _sourceCard.SetBounds(padX, y, cardW, srcCardH);
        _copySourceBtn.Location = new Point(cardW - 72, 5);
        _sourceBox.SetBounds(11, 27, cardW - 22, srcTextH);
        y += srcCardH + 8;

        // Result Card
        _resultCard.SetBounds(padX, y, cardW, resCardH);
        _resultBox.SetBounds(11, 28, cardW - 22, resTextH);
        y += resCardH + 10;

        // Footer Bar
        _footerPanel.SetBounds(padX, y, cardW, 32);
        _copyButton.Location = new Point(cardW - 82, 2);
        _replaceButton.Location = new Point(cardW - 146, 2);
        _speakButton.Location = new Point(cardW - 208, 2);
        _metaLabel.Width = Math.Max(80, cardW - 230);

        Size = new Size(targetWidth, y + 42);
    }

    private static (int Height, bool NeedsScroll) MeasureBoxHeight(string text, Font font, int maxWidth, int minH, int maxH)
    {
        if (string.IsNullOrEmpty(text)) return (minH, false);
        // Reserve ~14px horizontal slack for RichTextBox internal margins & CJK word-wrap differences
        int effectiveW = Math.Max(120, maxWidth - 16);
        var measured = TextRenderer.MeasureText(
            text,
            font,
            new Size(effectiveW, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        int padded = (int)Math.Ceiling(measured.Height * 1.28) + 20;
        if (padded > maxH) return (maxH, true);
        return (Math.Max(padded, minH), false);
    }

    private void PositionNearAnchor(Point anchor)
    {
        var area = Screen.FromPoint(anchor).WorkingArea;
        int x = anchor.X + 14;
        int y = anchor.Y + 20;

        if (x + Width > area.Right - 8) x = area.Right - Width - 8;
        if (x < area.Left + 8) x = area.Left + 8;

        if (y + Height > area.Bottom - 8) y = anchor.Y - Height - 14;
        if (y < area.Top + 8) y = area.Top + 8;

        Location = new Point(x, y);
    }

    private void KeepInsideScreen()
    {
        var area = Screen.FromPoint(Location).WorkingArea;
        int x = Math.Clamp(Left, area.Left + 8, Math.Max(area.Left + 8, area.Right - Width - 8));
        int y = Math.Clamp(Top, area.Top + 8, Math.Max(area.Top + 8, area.Bottom - Height - 8));
        Location = new Point(x, y);
    }

    private void InstallOutsideClickHook()
    {
        if (_mouseHook != IntPtr.Zero) return;
        _mouseHookDelegate = MouseHookCallback;
        using var curProcess = System.Diagnostics.Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        _mouseHook = Win32.SetWindowsHookEx(
            Win32.WH_MOUSE_LL,
            _mouseHookDelegate,
            Win32.GetModuleHandle(curModule?.ModuleName),
            0);
    }

    private void UninstallOutsideClickHook()
    {
        if (_mouseHook != IntPtr.Zero)
        {
            Win32.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
            _mouseHookDelegate = null;
        }
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && Visible && !_pinned)
        {
            int msg = wParam.ToInt32();
            if (msg is Win32.WM_LBUTTONDOWN or Win32.WM_RBUTTONDOWN or Win32.WM_MBUTTONDOWN)
            {
                var hookStruct = Marshal.PtrToStructure<Win32.MSLLHOOKSTRUCT>(lParam);
                var pt = new Point(hookStruct.pt.x, hookStruct.pt.y);
                if (!Bounds.Contains(pt))
                {
                    BeginInvoke(HidePopup);
                }
            }
        }
        return Win32.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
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

    protected override void Dispose(bool disposing)
    {
        UninstallOutsideClickHook();
        base.Dispose(disposing);
    }
}
