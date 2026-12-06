using System.Drawing.Drawing2D;
using FlashTranslate.Native;

namespace FlashTranslate.UI;

/// <summary>
/// Antigravity Studio 同款全圆角极光胶囊（自动同步当前深浅色主题与强调色调色）
/// </summary>
public sealed class StatusPillForm : Form
{
    private readonly System.Windows.Forms.Timer _hideTimer;
    private string _text = "";
    private Color _dotColor = AgTheme.Accent;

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

    public StatusPillForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = AgTheme.ModalBg;
        Font = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Bold);
        Height = 34;
        Width = 180;

        _hideTimer = new System.Windows.Forms.Timer();
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Hide();
        };
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        using var path = AgTheme.RoundedRect(new RectangleF(0, 0, Width, Height), Height / 2f);
        Region = new Region(path);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = AgTheme.RoundedRect(rect, rect.Height / 2f);

        using var bg = new LinearGradientBrush(rect, AgTheme.TintedBgStart, AgTheme.CardBg, LinearGradientMode.Horizontal);
        g.FillPath(bg, path);

        var borderColor = AgTheme.Blend(_dotColor, AgTheme.Border, 0.55f);
        using var borderPen = new Pen(borderColor, 1.2f);
        g.DrawPath(borderPen, path);

        float cy = Height / 2f;
        using var halo = new SolidBrush(Color.FromArgb(70, _dotColor));
        g.FillEllipse(halo, 10, cy - 6.5f, 13, 13);
        using var dot = new SolidBrush(_dotColor);
        g.FillEllipse(dot, 12.5f, cy - 4f, 8, 8);

        var textRect = new Rectangle(27, 0, Width - 36, Height);
        TextRenderer.DrawText(g, _text, Font, textRect, AgTheme.Fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    public void ShowStatus(string text, Point anchor, Color dotColor, int autoHideMs = 0)
    {
        _hideTimer.Stop();
        _text = text;
        _dotColor = dotColor;

        var measured = TextRenderer.MeasureText(text, Font);
        Width = Math.Clamp(measured.Width + 46, 128, 360);
        Height = 34;

        var area = Screen.FromPoint(anchor).WorkingArea;
        int x = Math.Clamp(anchor.X + 8, area.Left + 8, area.Right - Width - 8);
        int y = anchor.Y - Height - 14;
        if (y < area.Top + 8) y = anchor.Y + 18;

        Location = new Point(x, y);

        if (!Visible)
        {
            Win32.ShowWindow(Handle, Win32.SW_SHOWNOACTIVATE);
            Visible = true;
        }
        Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST, Left, Top, Width, Height,
            Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
        Invalidate();

        if (autoHideMs > 0)
        {
            _hideTimer.Interval = autoHideMs;
            _hideTimer.Start();
        }
    }

    protected override void Dispose(bool disposing)
    {
        _hideTimer.Dispose();
        base.Dispose(disposing);
    }
}
