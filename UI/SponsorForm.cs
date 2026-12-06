using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Reflection;
using FlashTranslate.Native;

namespace FlashTranslate.UI;

/// <summary>
/// Antigravity Studio 同款赞赏支持弹窗（同步当前 8 套主题与 7 色调色）
/// </summary>
public sealed class SponsorForm : Form
{
    public const string RepoUrl = "https://github.com/ZF-BJ/zf-translate";
    public const string IssuesUrl = "https://github.com/ZF-BJ/zf-translate/issues/new/choose";

    private readonly Image? _qrImage;
    private Point _dragStart;
    private bool _dragging;

    public SponsorForm(Icon appIcon)
    {
        Text = "赞赏支持 · ZF翻译";
        Icon = appIcon;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = AgTheme.ModalBg;
        ForeColor = AgTheme.Fg;
        Font = new Font("Microsoft YaHei UI", 9.25f);
        ClientSize = new Size(364, 466);

        _qrImage = LoadEmbeddedQr();

        // Top traffic lights (close only)
        var lights = new AgTrafficLights { Location = new Point(16, 12) };
        lights.CloseClicked += (_, _) => Close();
        lights.MinimizeClicked += (_, _) => Close();

        var titleLbl = new Label
        {
            Text = "✦ 赞赏支持 · 蛋维尼亚",
            Font = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold),
            ForeColor = AgTheme.Fg,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Location = new Point(20, 42),
            Size = new Size(ClientSize.Width - 40, 26)
        };

        var quoteLbl = new Label
        {
            Text = "“感谢各位大佬的馈赠，大佬 2027 年铁定是崛起势不可挡”",
            Font = new Font("Microsoft YaHei UI", 8.25f),
            ForeColor = AgTheme.Muted,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            Location = new Point(20, 72),
            Size = new Size(ClientSize.Width - 40, 34)
        };

        // White rounded card frame for crisp QR scanning under both dark & light themes
        var qrFrame = new Panel
        {
            Location = new Point((ClientSize.Width - 246) / 2, 114),
            Size = new Size(246, 246),
            BackColor = Color.Transparent
        };
        qrFrame.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            var rect = new RectangleF(0.5f, 0.5f, qrFrame.Width - 1.5f, qrFrame.Height - 1.5f);
            using var path = AgTheme.RoundedRect(rect, 16f);
            using var bg = new SolidBrush(Color.White);
            g.FillPath(bg, path);

            if (_qrImage != null)
            {
                var imgRect = new Rectangle(12, 12, qrFrame.Width - 24, qrFrame.Height - 24);
                g.DrawImage(_qrImage, imgRect);
            }
            else
            {
                TextRenderer.DrawText(g, "赞赏码加载中", Font, qrFrame.ClientRectangle, Color.Gray,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            using var pen = new Pen(AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.45f), 1.4f);
            g.DrawPath(pen, path);
        };

        var feedbackBtn = new AgPillButton
        {
            Text = "GitHub 提建议 / 反馈 Bug",
            Variant = AgButtonVariant.Secondary,
            CornerRadius = 9,
            Size = new Size(246, 32),
            Location = new Point((ClientSize.Width - 246) / 2, 374),
            Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Regular)
        };
        feedbackBtn.Click += (_, _) => OpenUrl(IssuesUrl);

        var closeBtn = new AgPillButton
        {
            Text = "感谢支持 · 关闭",
            Variant = AgButtonVariant.Primary,
            CornerRadius = 10,
            Size = new Size(246, 36),
            Location = new Point((ClientSize.Width - 246) / 2, 414)
        };
        closeBtn.Click += (_, _) => Close();

        Controls.AddRange([lights, titleLbl, quoteLbl, qrFrame, feedbackBtn, closeBtn]);
        WireDrag(this);
        WireDrag(titleLbl);
        WireDrag(quoteLbl);

        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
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
        AgTheme.PaintThemeBackdrop(g, ClientRectangle);
        AgTheme.PaintAuroraHeaderGlow(g, new Rectangle(0, 0, Width, 120), 0.24f);

        using var border = new Pen(AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.38f), 1.2f);
        g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    private static Image? LoadEmbeddedQr()
    {
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            using var stream = asm.GetManifestResourceStream("FlashTranslate.assets.sponsor-qr.jpg");
            if (stream != null)
            {
                using var temp = Image.FromStream(stream);
                return new Bitmap(temp);
            }

            var diskPath = Path.Combine(AppContext.BaseDirectory, "assets", "sponsor-qr.jpg");
            if (File.Exists(diskPath))
            {
                using var temp = Image.FromFile(diskPath);
                return new Bitmap(temp);
            }
        }
        catch { }
        return null;
    }

    public static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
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
        if (disposing) _qrImage?.Dispose();
        base.Dispose(disposing);
    }
}
