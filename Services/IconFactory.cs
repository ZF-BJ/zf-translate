using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace FlashTranslate.Services;

public static class IconFactory
{
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool DestroyIcon(IntPtr handle);

    /// <summary>
    /// Antigravity Studio 风格高分图标：深空极光紫蓝→冰蓝渐变圆角徽章 + 四芒星闪电
    /// </summary>
    public static Icon CreateAppIcon(int size = 64)
    {
        using var bmp = RenderAppBitmap(size);
        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    public static Bitmap RenderAppBitmap(int size = 256)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        float pad = size * 0.04f;
        var rect = new RectangleF(pad, pad, size - pad * 2, size - pad * 2);
        float radius = size * 0.24f;

        using var path = CreateRoundedRectF(rect, radius);

        // Antigravity Aurora signature gradient (#7C8CFF -> #38BDF8)
        using var bgBrush = new LinearGradientBrush(
            rect,
            Color.FromArgb(255, 124, 140, 255),
            Color.FromArgb(255, 56, 189, 248),
            LinearGradientMode.ForwardDiagonal);
        g.FillPath(bgBrush, path);

        // Subtle glass specular highlight at top
        using var topGlow = new LinearGradientBrush(
            new RectangleF(rect.X, rect.Y, rect.Width, rect.Height * 0.55f),
            Color.FromArgb(95, 255, 255, 255),
            Color.FromArgb(0, 255, 255, 255),
            LinearGradientMode.Vertical);
        g.FillPath(topGlow, path);

        // Crisp 4-point Antigravity star + dynamic bolt feel
        float cx = size * 0.50f;
        float cy = size * 0.50f;
        float outer = size * 0.30f;
        float inner = size * 0.095f;

        PointF[] star =
        [
            new(cx, cy - outer),
            new(cx + inner, cy - inner),
            new(cx + outer, cy),
            new(cx + inner, cy + inner),
            new(cx, cy + outer),
            new(cx - inner, cy + inner),
            new(cx - outer, cy),
            new(cx - inner, cy - inner)
        ];
        using var starBrush = new SolidBrush(Color.White);
        g.FillPolygon(starBrush, star);

        // Tiny companion sparkle dot (top-right)
        float dotR = size * 0.055f;
        g.FillEllipse(starBrush, cx + outer * 0.52f, cy - outer * 0.80f, dotR * 2, dotR * 2);

        // Fine inner rim highlight
        using var rimPen = new Pen(Color.FromArgb(110, 255, 255, 255), Math.Max(1f, size * 0.02f));
        g.DrawPath(rimPen, path);

        return bmp;
    }

    private static GraphicsPath CreateRoundedRectF(RectangleF b, float r)
    {
        float d = r * 2f;
        var p = new GraphicsPath();
        p.AddArc(b.X, b.Y, d, d, 180, 90);
        p.AddArc(b.Right - d, b.Y, d, d, 270, 90);
        p.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
        p.AddArc(b.X, b.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
