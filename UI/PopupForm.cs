using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using FlashTranslate.Native;
using FlashTranslate.Services;

namespace FlashTranslate.UI;

public sealed class PopupForm : Form
{
    private readonly Panel _headerPanel;
    private readonly AgSegmentedControl _quickLangSeg;
    private readonly AgPillButton _pinButton;
    private readonly AgPillButton _closeButton;
    private readonly AgGlassCard _bodyCard;
    private readonly Label _sourcePreviewLabel;
    private readonly Panel _dividerLine;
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

    private static readonly (string Code, string ShortLabel)[] QuickLangs =
    [
        ("zh-CN", "中"),
        ("en", "EN"),
        ("ja", "日"),
        ("ko", "韩")
    ];

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Win32.WS_EX_TOPMOST | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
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
        Font = new Font("Microsoft YaHei UI", 10f);
        Width = 448;
        Height = 220;
        Padding = new Padding(14, 12, 14, 12);

        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = Color.Transparent,
            Cursor = Cursors.SizeAll
        };
        _headerPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            AgTheme.ConfigureHighQuality(g);
            AgTheme.PaintLogoBadge(g, new RectangleF(0, 5, 24, 24));

            using var titleFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            AgTheme.DrawSharpTransparentText(g, "ZF翻译", titleFont, new Rectangle(31, 6, 120, 22), AgTheme.Fg);
        };

        _closeButton = new AgPillButton
        {
            Text = "×",
            Variant = AgButtonVariant.Ghost,
            CornerRadius = 8,
            Width = 28,
            Height = 28,
            Font = new Font("Segoe UI", 12f),
            Dock = DockStyle.Right
        };
        _closeButton.Click += (_, _) => HidePopup();

        _pinButton = new AgPillButton
        {
            Text = "📌",
            Variant = AgButtonVariant.Ghost,
            CornerRadius = 8,
            Width = 30,
            Height = 28,
            Font = new Font("Segoe UI Emoji", 8.5f),
            Dock = DockStyle.Right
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
            Width = 148,
            Height = 28,
            Font = new Font("Microsoft YaHei UI", 8.25f)
        };
        _quickLangSeg.SelectedIndexChanged += async (_, _) =>
        {
            if (_suppressLangChange || string.IsNullOrEmpty(_currentSourceText)) return;
            var code = QuickLangs[_quickLangSeg.SelectedIndex].Code;
            if (RetranslateRequested != null)
                await RetranslateRequested(_currentSourceText, code);
        };

        var segHost = new Panel { Dock = DockStyle.Right, Width = 156, Padding = new Padding(0, 3, 8, 5), BackColor = Color.Transparent };
        segHost.Controls.Add(_quickLangSeg);

        var pinHost = new Panel { Dock = DockStyle.Right, Width = 32, Padding = new Padding(0, 3, 2, 5), BackColor = Color.Transparent };
        pinHost.Controls.Add(_pinButton);

        var closeHost = new Panel { Dock = DockStyle.Right, Width = 30, Padding = new Padding(0, 3, 0, 5), BackColor = Color.Transparent };
        closeHost.Controls.Add(_closeButton);

        _headerPanel.Controls.Add(segHost);
        _headerPanel.Controls.Add(pinHost);
        _headerPanel.Controls.Add(closeHost);
        WireDrag(_headerPanel);

        _bodyCard = new AgGlassCard
        {
            Dock = DockStyle.Fill,
            CornerRadius = 13,
            Padding = new Padding(12, 9, 10, 10)
        };

        _sourcePreviewLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 20,
            ForeColor = AgTheme.Muted,
            Font = new Font("Microsoft YaHei UI", 9f),
            AutoEllipsis = true,
            BackColor = _bodyCard.EffectiveSurfaceColor
        };

        _dividerLine = new Panel { Dock = DockStyle.Top, Height = 9, BackColor = Color.Transparent };
        _dividerLine.Paint += (_, e) =>
        {
            using var pen = new Pen(AgTheme.Border, 1f);
            e.Graphics.DrawLine(pen, 0, 4, _dividerLine.Width, 4);
        };

        _resultBox = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = AgTheme.TintedCardBg,
            ForeColor = AgTheme.Fg,
            Font = new Font("Microsoft YaHei UI", 11f),
            ScrollBars = RichTextBoxScrollBars.Vertical,
            WordWrap = true,
            DetectUrls = false,
            TabStop = false
        };
        _resultBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) HidePopup();
        };

        _bodyCard.Controls.Add(_resultBox);
        _bodyCard.Controls.Add(_dividerLine);
        _bodyCard.Controls.Add(_sourcePreviewLabel);

        _footerPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            Padding = new Padding(0, 10, 0, 0),
            BackColor = Color.Transparent
        };
        _footerPanel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cy = 10 + (_footerPanel.Height - 10) / 2;
            using var glow = new SolidBrush(Color.FromArgb(65, _statusDotColor));
            g.FillEllipse(glow, 0, cy - 6, 12, 12);
            using var dot = new SolidBrush(_statusDotColor);
            g.FillEllipse(dot, 2.5f, cy - 3.5f, 7, 7);
        };

        _metaLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = AgTheme.Muted,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 0, 0),
            BackColor = Color.Transparent
        };

        _copyButton = new AgPillButton
        {
            Text = "复制",
            Variant = AgButtonVariant.Primary,
            CornerRadius = 9,
            Width = 74,
            Height = 30,
            Dock = DockStyle.Right
        };
        _copyButton.Click += async (_, _) =>
        {
            if (string.IsNullOrEmpty(_currentTranslatedText)) return;
            ClipboardHelper.SafeSetText(_currentTranslatedText);
            _copyButton.Text = "✓ 已复制";
            await Task.Delay(900);
            if (!IsDisposed) _copyButton.Text = "复制";
        };

        _replaceButton = new AgPillButton
        {
            Text = "替换",
            Variant = AgButtonVariant.Secondary,
            CornerRadius = 9,
            Width = 60,
            Height = 30,
            Dock = DockStyle.Right
        };
        _replaceButton.Click += async (_, _) =>
        {
            if (string.IsNullOrEmpty(_currentTranslatedText)) return;
            var text = _currentTranslatedText;
            HidePopup();
            if (ReplaceRequested != null)
                await ReplaceRequested(text);
        };

        _speakButton = new AgPillButton
        {
            Text = "朗读",
            Variant = AgButtonVariant.Secondary,
            CornerRadius = 9,
            Width = 58,
            Height = 30,
            Dock = DockStyle.Right
        };
        _speakButton.Click += async (_, _) =>
        {
            if (string.IsNullOrEmpty(_currentTranslatedText)) return;
            if (SpeakRequested != null)
                await SpeakRequested(_currentTranslatedText, _currentTargetLang);
        };

        var gap1 = new Panel { Dock = DockStyle.Right, Width = 6, BackColor = Color.Transparent };
        var gap2 = new Panel { Dock = DockStyle.Right, Width = 6, BackColor = Color.Transparent };

        _footerPanel.Controls.Add(_metaLabel);
        _footerPanel.Controls.Add(_speakButton);
        _footerPanel.Controls.Add(gap2);
        _footerPanel.Controls.Add(_replaceButton);
        _footerPanel.Controls.Add(gap1);
        _footerPanel.Controls.Add(_copyButton);

        var bodyHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0), BackColor = Color.Transparent };
        bodyHost.Controls.Add(_bodyCard);

        Controls.Add(bodyHost);
        Controls.Add(_headerPanel);
        Controls.Add(_footerPanel);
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

        // Full theme backdrop (gradient + dual nebula blobs)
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
        _sourcePreviewLabel.ForeColor = AgTheme.Muted;
        _sourcePreviewLabel.BackColor = _bodyCard.EffectiveSurfaceColor;
        _resultBox.BackColor = AgTheme.TintedCardBg;
        _resultBox.ForeColor = AgTheme.Fg;
        _metaLabel.ForeColor = AgTheme.Muted;

        if (IsHandleCreated)
            Win32.ApplyWin11DarkRoundedCorners(Handle, AgTheme.IsLight);

        Invalidate(true);
        _headerPanel.Invalidate();
        _quickLangSeg.Invalidate();
        _bodyCard.Invalidate();
        _dividerLine.Invalidate();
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
        _sourcePreviewLabel.Text = sourceText.Replace('\r', ' ').Replace('\n', ' ');
        _resultBox.ForeColor = AgTheme.Muted;
        _resultBox.Text = "✦ 极光多引擎并发翻译中...";
        _metaLabel.Text = "Google + Bing 竞速中...";
        _copyButton.Text = "复制";
        _copyButton.Enabled = false;
        _replaceButton.Enabled = false;
        _speakButton.Enabled = false;
        _speakButton.Text = "朗读";
        _speakButton.ActiveHighlight = false;

        ResizeToFit("✦ 极光多引擎并发翻译中...");
        PositionNearAnchor(anchor);

        if (!Visible)
        {
            Win32.ShowWindow(Handle, Win32.SW_SHOWNOACTIVATE);
            Visible = true;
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
        _sourcePreviewLabel.Text = result.SourceText.Replace('\r', ' ').Replace('\n', ' ');
        _resultBox.ForeColor = AgTheme.Fg;
        _resultBox.Text = result.TranslatedText;
        _metaLabel.Text = result.FromCache
            ? $"{result.EngineName} · 0ms 瞬出"
            : $"{result.EngineName} · {result.ElapsedMs}ms";
        _copyButton.Enabled = true;
        _replaceButton.Enabled = true;
        _speakButton.Enabled = true;

        ResizeToFit(result.TranslatedText);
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
        ResizeToFit(message);
        KeepInsideScreen();
        _footerPanel.Invalidate();
    }

    public void HidePopup()
    {
        StopSpeakRequested?.Invoke();
        UninstallOutsideClickHook();
        Hide();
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

    private void ResizeToFit(string text)
    {
        int targetWidth = text.Length > 110 ? 500 : 448;
        int innerWidth = targetWidth - 62;
        var measured = TextRenderer.MeasureText(
            text,
            _resultBox.Font,
            new Size(innerWidth, int.MaxValue),
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

        int contentHeight = Math.Clamp(measured.Height + 22, 54, 280);
        int totalHeight = contentHeight + 148;
        Size = new Size(targetWidth, totalHeight);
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

    protected override void Dispose(bool disposing)
    {
        UninstallOutsideClickHook();
        base.Dispose(disposing);
    }
}
