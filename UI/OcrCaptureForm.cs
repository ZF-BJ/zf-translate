using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using FlashTranslate.UI;

namespace FlashTranslate.UI;

public sealed record OcrCaptureResult(Bitmap CroppedBitmap, Point ScreenAnchor);

/// <summary>
/// 极速全屏/多屏遮罩截图框选窗体（支持任意显示器、强调色发光选框、实时尺寸胶囊、Esc/右键取消）
/// </summary>
public sealed class OcrCaptureForm : Form
{
    private readonly Bitmap _screenSnapshot;
    private readonly Rectangle _virtualBounds;
    private Point _startPt;
    private Point _currentPt;
    private bool _selecting;

    public OcrCaptureResult? CaptureResult { get; private set; }

    public OcrCaptureForm()
    {
        _virtualBounds = SystemInformation.VirtualScreen;
        _screenSnapshot = new Bitmap(_virtualBounds.Width, _virtualBounds.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(_screenSnapshot))
        {
            g.CopyFromScreen(_virtualBounds.Left, _virtualBounds.Top, 0, 0, _virtualBounds.Size, CopyPixelOperation.SourceCopy);
        }

        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = _virtualBounds;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Cursor = Cursors.Cross;
        KeyPreview = true;

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        };
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }
        if (e.Button == MouseButtons.Left)
        {
            _selecting = true;
            _startPt = e.Location;
            _currentPt = e.Location;
            Invalidate();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_selecting)
        {
            _currentPt = e.Location;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_selecting || e.Button != MouseButtons.Left) return;
        _selecting = false;

        var sel = GetSelectionRect();
        if (sel.Width >= 8 && sel.Height >= 8)
        {
            var cropped = _screenSnapshot.Clone(sel, PixelFormat.Format32bppArgb);
            var anchor = new Point(_virtualBounds.Left + sel.Right, _virtualBounds.Top + sel.Bottom);
            CaptureResult = new OcrCaptureResult(cropped, anchor);
            DialogResult = DialogResult.OK;
        }
        else
        {
            DialogResult = DialogResult.Cancel;
        }
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImageUnscaled(_screenSnapshot, 0, 0);

        // Semi-transparent dark veil
        using var veil = new SolidBrush(Color.FromArgb(118, 6, 10, 20));
        if (!_selecting)
        {
            g.FillRectangle(veil, ClientRectangle);
            DrawTopHint(g);
            return;
        }

        var sel = GetSelectionRect();
        if (sel.Width > 0 && sel.Height > 0)
        {
            // Darken outside selection using Region exclude
            using var region = new Region(ClientRectangle);
            region.Exclude(sel);
            g.FillRegion(veil, region);

            // Crisp accent glowing selection border
            AgTheme.ConfigureHighQuality(g);
            using var outerGlow = new Pen(Color.FromArgb(90, AgTheme.Accent), 4f);
            g.DrawRectangle(outerGlow, sel);
            using var border = new Pen(AgTheme.Accent, 1.8f);
            g.DrawRectangle(border, sel);

            // Live dimension pill above selection
            string dimText = $"{sel.Width} × {sel.Height} · 松开即识别翻译";
            using var pillFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            var textSize = TextRenderer.MeasureText(dimText, pillFont);
            int pw = textSize.Width + 18;
            int ph = 26;
            int px = Math.Clamp(sel.Left, 8, Width - pw - 8);
            int py = sel.Top - ph - 8;
            if (py < 8) py = sel.Bottom + 8;

            var pillRect = new RectangleF(px, py, pw, ph);
            var pillFill = Color.FromArgb(16, 22, 36);
            using var path = AgTheme.RoundedRect(pillRect, 8f);
            using var pb = new SolidBrush(pillFill);
            g.FillPath(pb, path);
            using var pp = new Pen(AgTheme.Accent, 1f);
            g.DrawPath(pp, path);
            AgTheme.DrawSharpText(g, dimText, pillFont, Rectangle.Round(pillRect), Color.White, pillFill);
        }
        else
        {
            g.FillRectangle(veil, ClientRectangle);
            DrawTopHint(g);
        }
    }

    private void DrawTopHint(Graphics g)
    {
        AgTheme.ConfigureHighQuality(g);
        var primary = Screen.FromPoint(Cursor.Position).Bounds;
        int localLeft = primary.Left - _virtualBounds.Left;
        int localTop = primary.Top - _virtualBounds.Top;

        const string tip = "✦ ZF翻译 OCR · 拖动框选要识别翻译的区域（右键 / Esc 取消）";
        using var f = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        var sz = TextRenderer.MeasureText(tip, f);
        int pw = sz.Width + 28;
        int ph = 34;
        var rect = new RectangleF(localLeft + (primary.Width - pw) / 2f, localTop + 26, pw, ph);
        var fill = Color.FromArgb(15, 21, 36);
        using var path = AgTheme.RoundedRect(rect, 17f);
        using var b = new SolidBrush(fill);
        g.FillPath(b, path);
        using var p = new Pen(AgTheme.Accent, 1.2f);
        g.DrawPath(p, path);
        AgTheme.DrawSharpText(g, tip, f, Rectangle.Round(rect), Color.White, fill);
    }

    private Rectangle GetSelectionRect()
    {
        int x = Math.Min(_startPt.X, _currentPt.X);
        int y = Math.Min(_startPt.Y, _currentPt.Y);
        int w = Math.Abs(_currentPt.X - _startPt.X);
        int h = Math.Abs(_currentPt.Y - _startPt.Y);
        return new Rectangle(x, y, w, h);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _screenSnapshot.Dispose();
        base.Dispose(disposing);
    }
}
