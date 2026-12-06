using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace FlashTranslate.UI;

public sealed record OcrCaptureResult(Bitmap CroppedBitmap, Point ScreenAnchor);

/// <summary>
/// 微信 / Snipaste 级全屏截图框选窗体：
/// 1. 首次拖出选区后自动进入「微调态」，不会一松手就误识别
/// 2. 8 个控制手柄圆点支持任意拖拉修改宽高，拖选区内部可整体平移，拖外部可重画
/// 3. 选区下方自动浮动极光工具条：实时尺寸 / 重选 / 取消 / ✓ 识别翻译（也支持 Enter、Space、双击选区快速确认）
/// </summary>
public sealed class OcrCaptureForm : Form
{
    private enum DragMode
    {
        None,
        DrawingNew,
        Moving,
        ResizeNW, ResizeN, ResizeNE,
        ResizeE, ResizeSE, ResizeS,
        ResizeSW, ResizeW
    }

    private readonly Bitmap _screenSnapshot;
    private readonly Rectangle _virtualBounds;
    private Rectangle _selection;
    private bool _hasSelection;

    private DragMode _dragMode = DragMode.None;
    private Point _dragAnchor;
    private Rectangle _dragOriginRect;

    // Floating toolbar hit rects
    private Rectangle _toolbarRect;
    private Rectangle _btnConfirmRect;
    private Rectangle _btnRedrawRect;
    private Rectangle _btnCancelRect;
    private int _hoveredBtn; // 0=none, 1=redraw, 2=cancel, 3=confirm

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
            else if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && _hasSelection)
            {
                ConfirmCapture();
            }
        };
    }

    private void ConfirmCapture()
    {
        var sel = NormalizeRect(_selection);
        sel.Intersect(new Rectangle(0, 0, _screenSnapshot.Width, _screenSnapshot.Height));
        if (sel.Width < 8 || sel.Height < 8)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        var cropped = _screenSnapshot.Clone(sel, PixelFormat.Format32bppArgb);
        var anchor = new Point(_virtualBounds.Left + sel.Right, _virtualBounds.Top + sel.Bottom);
        CaptureResult = new OcrCaptureResult(cropped, anchor);
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left && _hasSelection && _selection.Contains(e.Location))
        {
            ConfirmCapture();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button == MouseButtons.Right)
        {
            if (_hasSelection)
            {
                // Right-click while adjusting resets selection first; second right-click exits
                _hasSelection = false;
                _selection = Rectangle.Empty;
                _dragMode = DragMode.None;
                Cursor = Cursors.Cross;
                Invalidate();
            }
            else
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
            return;
        }

        if (e.Button != MouseButtons.Left) return;

        // Check floating toolbar clicks first
        if (_hasSelection && _toolbarRect.Contains(e.Location))
        {
            if (_btnConfirmRect.Contains(e.Location))
            {
                ConfirmCapture();
                return;
            }
            if (_btnCancelRect.Contains(e.Location))
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }
            if (_btnRedrawRect.Contains(e.Location))
            {
                _hasSelection = false;
                _selection = Rectangle.Empty;
                _dragMode = DragMode.None;
                Cursor = Cursors.Cross;
                Invalidate();
                return;
            }
            return;
        }

        if (_hasSelection)
        {
            var hit = HitTestSelection(e.Location);
            if (hit != DragMode.None)
            {
                _dragMode = hit;
                _dragAnchor = e.Location;
                _dragOriginRect = _selection;
                return;
            }
        }

        // Start drawing a brand new selection
        _hasSelection = false;
        _dragMode = DragMode.DrawingNew;
        _dragAnchor = e.Location;
        _selection = new Rectangle(e.Location, Size.Empty);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_dragMode == DragMode.DrawingNew)
        {
            _selection = NormalizeRect(Rectangle.FromLTRB(_dragAnchor.X, _dragAnchor.Y, e.X, e.Y));
            Invalidate();
            return;
        }

        if (_dragMode == DragMode.Moving)
        {
            int dx = e.X - _dragAnchor.X;
            int dy = e.Y - _dragAnchor.Y;
            int nx = Math.Clamp(_dragOriginRect.X + dx, 0, Width - _dragOriginRect.Width);
            int ny = Math.Clamp(_dragOriginRect.Y + dy, 0, Height - _dragOriginRect.Height);
            _selection = new Rectangle(nx, ny, _dragOriginRect.Width, _dragOriginRect.Height);
            UpdateToolbarRects();
            Invalidate();
            return;
        }

        if (_dragMode != DragMode.None)
        {
            ApplyResize(e.Location);
            UpdateToolbarRects();
            Invalidate();
            return;
        }

        // Idle hover cursor & toolbar hover state
        if (_hasSelection)
        {
            int newHover = 0;
            if (_btnRedrawRect.Contains(e.Location)) newHover = 1;
            else if (_btnCancelRect.Contains(e.Location)) newHover = 2;
            else if (_btnConfirmRect.Contains(e.Location)) newHover = 3;

            if (newHover != _hoveredBtn)
            {
                _hoveredBtn = newHover;
                Invalidate();
            }

            if (newHover > 0 || _toolbarRect.Contains(e.Location))
            {
                Cursor = Cursors.Hand;
                return;
            }

            var hit = HitTestSelection(e.Location);
            Cursor = hit switch
            {
                DragMode.ResizeNW or DragMode.ResizeSE => Cursors.SizeNWSE,
                DragMode.ResizeNE or DragMode.ResizeSW => Cursors.SizeNESW,
                DragMode.ResizeN or DragMode.ResizeS => Cursors.SizeNS,
                DragMode.ResizeE or DragMode.ResizeW => Cursors.SizeWE,
                DragMode.Moving => Cursors.SizeAll,
                _ => Cursors.Cross
            };
        }
        else
        {
            Cursor = Cursors.Cross;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;

        if (_dragMode == DragMode.DrawingNew)
        {
            _dragMode = DragMode.None;
            _selection = NormalizeRect(_selection);
            if (_selection.Width >= 10 && _selection.Height >= 10)
            {
                _hasSelection = true;
                UpdateToolbarRects();
            }
            else
            {
                _hasSelection = false;
                _selection = Rectangle.Empty;
            }
            Invalidate();
        }
        else if (_dragMode != DragMode.None)
        {
            _dragMode = DragMode.None;
            _selection = NormalizeRect(_selection);
            UpdateToolbarRects();
            Invalidate();
        }
    }

    private void ApplyResize(Point pt)
    {
        int left = _dragOriginRect.Left;
        int top = _dragOriginRect.Top;
        int right = _dragOriginRect.Right;
        int bottom = _dragOriginRect.Bottom;

        switch (_dragMode)
        {
            case DragMode.ResizeNW: left = pt.X; top = pt.Y; break;
            case DragMode.ResizeN: top = pt.Y; break;
            case DragMode.ResizeNE: right = pt.X; top = pt.Y; break;
            case DragMode.ResizeE: right = pt.X; break;
            case DragMode.ResizeSE: right = pt.X; bottom = pt.Y; break;
            case DragMode.ResizeS: bottom = pt.Y; break;
            case DragMode.ResizeSW: left = pt.X; bottom = pt.Y; break;
            case DragMode.ResizeW: left = pt.X; break;
        }

        var r = NormalizeRect(Rectangle.FromLTRB(left, top, right, bottom));
        r.Intersect(new Rectangle(0, 0, Width, Height));
        if (r.Width >= 12 && r.Height >= 12)
            _selection = r;
    }

    private DragMode HitTestSelection(Point pt)
    {
        const int r = 8; // handle hit radius
        var s = _selection;

        if (Near(pt, s.Left, s.Top, r)) return DragMode.ResizeNW;
        if (Near(pt, s.Right, s.Top, r)) return DragMode.ResizeNE;
        if (Near(pt, s.Right, s.Bottom, r)) return DragMode.ResizeSE;
        if (Near(pt, s.Left, s.Bottom, r)) return DragMode.ResizeSW;

        int midX = (s.Left + s.Right) / 2;
        int midY = (s.Top + s.Bottom) / 2;
        if (Near(pt, midX, s.Top, r) || (Math.Abs(pt.Y - s.Top) <= 5 && pt.X >= s.Left && pt.X <= s.Right))
            return DragMode.ResizeN;
        if (Near(pt, midX, s.Bottom, r) || (Math.Abs(pt.Y - s.Bottom) <= 5 && pt.X >= s.Left && pt.X <= s.Right))
            return DragMode.ResizeS;
        if (Near(pt, s.Left, midY, r) || (Math.Abs(pt.X - s.Left) <= 5 && pt.Y >= s.Top && pt.Y <= s.Bottom))
            return DragMode.ResizeW;
        if (Near(pt, s.Right, midY, r) || (Math.Abs(pt.X - s.Right) <= 5 && pt.Y >= s.Top && pt.Y <= s.Bottom))
            return DragMode.ResizeE;

        if (s.Contains(pt)) return DragMode.Moving;
        return DragMode.None;
    }

    private static bool Near(Point p, int x, int y, int tol) =>
        Math.Abs(p.X - x) <= tol && Math.Abs(p.Y - y) <= tol;

    private static Rectangle NormalizeRect(Rectangle r)
    {
        int x = Math.Min(r.Left, r.Right);
        int y = Math.Min(r.Top, r.Bottom);
        int w = Math.Abs(r.Right - r.Left);
        int h = Math.Abs(r.Bottom - r.Top);
        return new Rectangle(x, y, w, h);
    }

    private void UpdateToolbarRects()
    {
        const int tbW = 318;
        const int tbH = 38;
        int x = Math.Clamp(_selection.Right - tbW, 8, Width - tbW - 8);
        int y = _selection.Bottom + 10;
        if (y + tbH > Height - 8)
            y = _selection.Top - tbH - 10;
        if (y < 8)
            y = Math.Clamp(_selection.Bottom - tbH - 8, 8, Height - tbH - 8);

        _toolbarRect = new Rectangle(x, y, tbW, tbH);
        _btnRedrawRect = new Rectangle(x + 80, y + 5, 52, 28);
        _btnCancelRect = new Rectangle(x + 138, y + 5, 52, 28);
        _btnConfirmRect = new Rectangle(x + 196, y + 5, 114, 28);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImageUnscaled(_screenSnapshot, 0, 0);

        using var veil = new SolidBrush(Color.FromArgb(118, 6, 10, 20));
        bool showRect = (_dragMode == DragMode.DrawingNew || _hasSelection) && _selection.Width > 0 && _selection.Height > 0;

        if (!showRect)
        {
            g.FillRectangle(veil, ClientRectangle);
            DrawTopHint(g);
            return;
        }

        var sel = _selection;
        using var region = new Region(ClientRectangle);
        region.Exclude(sel);
        g.FillRegion(veil, region);

        AgTheme.ConfigureHighQuality(g);

        // Glowing accent border
        using var outerGlow = new Pen(Color.FromArgb(85, AgTheme.Accent), 4f);
        g.DrawRectangle(outerGlow, sel);
        using var border = new Pen(AgTheme.Accent, 1.8f);
        g.DrawRectangle(border, sel);

        // 8 resize handle circles when ready for adjustment
        if (_hasSelection)
        {
            DrawResizeHandles(g, sel);
            DrawFloatingToolbar(g, sel);
        }
        else
        {
            // While drawing initial rectangle, show live dimension pill
            DrawLiveSizePill(g, sel, $"{sel.Width} × {sel.Height} · 松手可微调大小");
        }
    }

    private static void DrawResizeHandles(Graphics g, Rectangle s)
    {
        int midX = (s.Left + s.Right) / 2;
        int midY = (s.Top + s.Bottom) / 2;
        Point[] pts =
        [
            new(s.Left, s.Top), new(midX, s.Top), new(s.Right, s.Top),
            new(s.Right, midY), new(s.Right, s.Bottom), new(midX, s.Bottom),
            new(s.Left, s.Bottom), new(s.Left, midY)
        ];

        using var fill = new SolidBrush(Color.White);
        using var stroke = new Pen(AgTheme.Accent, 1.8f);
        foreach (var p in pts)
        {
            var r = new RectangleF(p.X - 4.5f, p.Y - 4.5f, 9f, 9f);
            g.FillEllipse(fill, r);
            g.DrawEllipse(stroke, r);
        }
    }

    private void DrawFloatingToolbar(Graphics g, Rectangle sel)
    {
        var fill = Color.FromArgb(14, 19, 34);
        using var tbPath = AgTheme.RoundedRect(_toolbarRect, 11f);
        using var tbBrush = new SolidBrush(fill);
        g.FillPath(tbBrush, tbPath);
        using var tbBorder = new Pen(AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.45f), 1.2f);
        g.DrawPath(tbBorder, tbPath);

        // Dimensions text on the left
        using var dimFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        var dimRect = new Rectangle(_toolbarRect.X + 8, _toolbarRect.Y, 68, _toolbarRect.Height);
        AgTheme.DrawSharpText(g, $"{sel.Width}×{sel.Height}", dimFont, dimRect, Color.FromArgb(165, 180, 210), fill);

        using var btnFont = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Bold);

        // Redraw button
        DrawBarButton(g, _btnRedrawRect, "重选", btnFont, _hoveredBtn == 1, isPrimary: false);
        // Cancel button
        DrawBarButton(g, _btnCancelRect, "取消", btnFont, _hoveredBtn == 2, isPrimary: false);
        // Confirm button (Aurora gradient)
        DrawBarButton(g, _btnConfirmRect, "✓ 识别翻译", btnFont, _hoveredBtn == 3, isPrimary: true);
    }

    private static void DrawBarButton(Graphics g, Rectangle rect, string text, Font font, bool hovered, bool isPrimary)
    {
        using var path = AgTheme.RoundedRect(rect, 7.5f);
        if (isPrimary)
        {
            var c1 = hovered ? AgTheme.Blend(Color.White, AgTheme.Accent, 0.14f) : AgTheme.Accent;
            var c2 = hovered ? AgTheme.Blend(Color.White, AgTheme.Accent2, 0.14f) : AgTheme.Accent2;
            using var grad = new LinearGradientBrush(rect, c1, c2, LinearGradientMode.ForwardDiagonal);
            g.FillPath(grad, path);
            AgTheme.DrawSharpTransparentText(g, text, font, rect, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        else
        {
            var bg = hovered ? Color.FromArgb(36, 46, 72) : Color.FromArgb(24, 32, 52);
            using var b = new SolidBrush(bg);
            g.FillPath(b, path);
            using var p = new Pen(Color.FromArgb(52, 66, 98), 1f);
            g.DrawPath(p, path);
            AgTheme.DrawSharpText(g, text, font, rect, Color.FromArgb(226, 232, 240), bg);
        }
    }

    private void DrawLiveSizePill(Graphics g, Rectangle sel, string dimText)
    {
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

    private void DrawTopHint(Graphics g)
    {
        AgTheme.ConfigureHighQuality(g);
        var primary = Screen.FromPoint(Cursor.Position).Bounds;
        int localLeft = primary.Left - _virtualBounds.Left;
        int localTop = primary.Top - _virtualBounds.Top;

        const string tip = "✦ ZF翻译 OCR · 拖动框选区域（松手可拖动边角微调 · 双击/回车确认 · Esc 取消）";
        using var f = new Font("Microsoft YaHei UI", 9.25f, FontStyle.Bold);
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

    protected override void Dispose(bool disposing)
    {
        if (disposing) _screenSnapshot.Dispose();
        base.Dispose(disposing);
    }
}
