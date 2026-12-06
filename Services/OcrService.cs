using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace FlashTranslate.Services;

/// <summary>
/// Windows 10/11 原生离线 OCR 识别服务（零外部依赖、毫秒级响应）
/// 自动对小字截图做 2x 高质量缩放增强，并智能清理中文字间多余空格。
/// </summary>
public static partial class OcrService
{
    public static async Task<string> RecognizeAsync(Bitmap sourceBitmap)
    {
        var engine = CreateBestEngine();
        if (engine == null)
        {
            throw new InvalidOperationException("未检测到 Windows OCR 语言包，请在 Windows 设置 → 时间和语言 中安装语言包。");
        }

        // Upscale small captures 2x for significantly sharper small-font OCR accuracy
        using var prepared = PrepareBitmapForOcr(sourceBitmap);
        using var softwareBitmap = ConvertToSoftwareBitmap(prepared);

        var result = await engine.RecognizeAsync(softwareBitmap);
        if (result == null || result.Lines.Count == 0)
        {
            return string.Empty;
        }

        var sb = new StringBuilder();
        foreach (var line in result.Lines)
        {
            var cleaned = CleanCjkSpaces(line.Text.Trim());
            if (!string.IsNullOrEmpty(cleaned))
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(cleaned);
            }
        }

        return sb.ToString().Trim();
    }

    private static OcrEngine? CreateBestEngine()
    {
        var available = OcrEngine.AvailableRecognizerLanguages;
        if (available == null || available.Count == 0)
            return OcrEngine.TryCreateFromUserProfileLanguages();

        // zh-Hans engine recognizes BOTH Simplified Chinese and English well on Windows!
        var zh = available.FirstOrDefault(l => l.LanguageTag.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase)
                                            || l.LanguageTag.StartsWith("zh-CN", StringComparison.OrdinalIgnoreCase));
        if (zh != null)
        {
            var e = OcrEngine.TryCreateFromLanguage(zh);
            if (e != null) return e;
        }

        var fromProfile = OcrEngine.TryCreateFromUserProfileLanguages();
        if (fromProfile != null) return fromProfile;

        return OcrEngine.TryCreateFromLanguage(available[0]);
    }

    private static Bitmap PrepareBitmapForOcr(Bitmap src)
    {
        // Windows OCR performs best when text height is >= 24px; upscale small snips up to 2x
        double scale = 1.0;
        int minDim = Math.Min(src.Width, src.Height);
        if (minDim < 180) scale = 2.0;
        else if (minDim < 320) scale = 1.5;

        int maxDim = (int)Math.Max(src.Width * scale, src.Height * scale);
        if (maxDim > OcrEngine.MaxImageDimension)
        {
            scale = (double)OcrEngine.MaxImageDimension / Math.Max(src.Width, src.Height);
        }

        int w = Math.Max(1, (int)Math.Round(src.Width * scale));
        int h = Math.Max(1, (int)Math.Round(src.Height * scale));

        var dst = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(dst);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.DrawImage(src, 0, 0, w, h);
        return dst;
    }

    private static SoftwareBitmap ConvertToSoftwareBitmap(Bitmap bmp)
    {
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int byteCount = Math.Abs(data.Stride) * bmp.Height;
            byte[] pixels = new byte[byteCount];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, pixels, 0, byteCount);

            var sb = new SoftwareBitmap(BitmapPixelFormat.Bgra8, bmp.Width, bmp.Height, BitmapAlphaMode.Premultiplied);
            sb.CopyFromBuffer(pixels.AsBuffer());
            return sb;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }

    /// <summary>Windows OCR 会在中文字与中文标点间插入空格，这里清理汉字间空格同时保留英文词间距</summary>
    private static string CleanCjkSpaces(string line)
    {
        if (string.IsNullOrEmpty(line)) return "";
        // Remove spaces strictly between CJK characters / CJK punctuation
        var s = CjkSpaceRegex().Replace(line, "$1$2");
        // Run twice for adjacent triplets like "你 好 吗"
        s = CjkSpaceRegex().Replace(s, "$1$2");
        return MultiSpaceRegex().Replace(s, " ").Trim();
    }

    [GeneratedRegex(@"([\u4E00-\u9FFF\u3000-\u303F\uFF00-\uFFEF])\s+([\u4E00-\u9FFF\u3000-\u303F\uFF00-\uFFEF])")]
    private static partial Regex CjkSpaceRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiSpaceRegex();
}
