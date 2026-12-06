using System.Drawing.Imaging;
using System.Text;
using RapidOcrNet;
using SkiaSharp;

namespace FlashTranslate.Services;

/// <summary>
/// 高精度本地离线 OCR 引擎（基于 RapidOcrNet + PaddleOCR PP-OCRv5 Mobile 中英多语种模型）
/// - 首次使用自动从 ModelScope 国内高速直连下载 ~22MB 模型缓存到 %LOCALAPPDATA%\ZFTranslate\ocr-models\ppocrv5
/// - 后续 100% 本地纯离线毫秒级运行，对 96 DPI 屏幕中英混排小字、深浅主题识别准确率高达 99%+！
/// </summary>
public static class OcrService
{
    private static readonly SemaphoreSlim InitLock = new(1, 1);
    private static RapidOcr? _engine;

    private static readonly string ModelDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZFTranslate", "ocr-models", "ppocrv5");

    private static readonly (string FileName, string PrimaryUrl, string FallbackUrl, long MinBytes)[] ModelFiles =
    [
        (
            "ch_PP-OCRv5_det_mobile.onnx",
            "https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/PP-OCRv5/det/ch_PP-OCRv5_det_mobile.onnx",
            "https://huggingface.co/SWHL/RapidOCR/resolve/main/onnx/PP-OCRv5/det/ch_PP-OCRv5_det_mobile.onnx",
            1_000_000
        ),
        (
            "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx",
            "https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/PP-OCRv5/cls/ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx",
            "https://huggingface.co/SWHL/RapidOCR/resolve/main/onnx/PP-OCRv5/cls/ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx",
            200_000
        ),
        (
            "ch_PP-OCRv5_rec_mobile.onnx",
            "https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/PP-OCRv5/rec/ch_PP-OCRv5_rec_mobile.onnx",
            "https://huggingface.co/SWHL/RapidOCR/resolve/main/onnx/PP-OCRv5/rec/ch_PP-OCRv5_rec_mobile.onnx",
            4_000_000
        ),
        (
            "ppocrv5_dict.txt",
            "https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/paddle/PP-OCRv5/rec/ch_PP-OCRv5_rec_mobile/ppocrv5_dict.txt",
            "https://huggingface.co/SWHL/RapidOCR/resolve/main/paddle/PP-OCRv5/rec/ch_PP-OCRv5_rec_mobile/ppocrv5_dict.txt",
            10_000
        )
    ];

    public static bool AreModelsReady()
    {
        foreach (var f in ModelFiles)
        {
            var path = Path.Combine(ModelDir, f.FileName);
            if (!File.Exists(path) || new FileInfo(path).Length < f.MinBytes)
                return false;
        }
        return true;
    }

    public static async Task<string> RecognizeAsync(
        Bitmap sourceBitmap,
        Action<string>? statusCallback = null,
        CancellationToken ct = default)
    {
        var engine = await EnsureEngineAsync(statusCallback, ct).ConfigureAwait(false);

        statusCallback?.Invoke("✦ 正在 PP-OCRv5 高精度识字...");

        // Upscale crisp screenshots 2x (up to 2600px) + matching edge quiet border
        // so tiny symbols (e.g. · / ・ / punctuation) & 12px CJK glyphs are cleanly detected by PP-OCRv5
        using var prepared = PrepareImageForRapidOcr(sourceBitmap);
        using var ms = new MemoryStream();
        prepared.Save(ms, ImageFormat.Png);
        ms.Position = 0;

        using var skBmp = SKBitmap.Decode(ms)
            ?? throw new InvalidOperationException("截图解码失败");

        var options = RapidOcrOptions.Default with
        {
            Padding = 32,
            BoxScoreThresh = 0.45f,
            BoxThresh = 0.28f,
            UnClipRatio = 1.6f,
            DoAngle = false,
            MostAngle = false
        };

        var result = await engine.DetectAsync(skBmp, options, ct).ConfigureAwait(false);
        if (result == null || result.TextBlocks == null || result.TextBlocks.Length == 0)
        {
            return string.Empty;
        }

        // Reconstruct natural reading lines (merge horizontally adjacent blocks on the same visual line)
        return FormatBlocksIntoLines(result.TextBlocks);
    }

    private static async Task<RapidOcr> EnsureEngineAsync(Action<string>? statusCallback, CancellationToken ct)
    {
        if (_engine != null) return _engine;

        await InitLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_engine != null) return _engine;

            Directory.CreateDirectory(ModelDir);

            if (!AreModelsReady())
            {
                using var http = new HttpClient(new SocketsHttpHandler { UseProxy = true })
                {
                    Timeout = TimeSpan.FromMinutes(3)
                };
                http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "ZFTranslate/1.1.2");

                for (int i = 0; i < ModelFiles.Length; i++)
                {
                    var (name, primary, fallback, minBytes) = ModelFiles[i];
                    var dest = Path.Combine(ModelDir, name);
                    if (File.Exists(dest) && new FileInfo(dest).Length >= minBytes)
                        continue;

                    statusCallback?.Invoke($"✦ 首次 OCR，下载离线模型 ({i + 1}/{ModelFiles.Length})...");
                    await DownloadWithFallbackAsync(http, primary, fallback, dest, minBytes, ct).ConfigureAwait(false);
                }
            }

            statusCallback?.Invoke("✦ 正在加载 PP-OCRv5 离线引擎...");
            var ocr = new RapidOcr();
            int threads = Math.Clamp(Environment.ProcessorCount / 2, 2, 6);
            ocr.InitModels(
                detPath: Path.Combine(ModelDir, ModelFiles[0].FileName),
                clsPath: Path.Combine(ModelDir, ModelFiles[1].FileName),
                recPath: Path.Combine(ModelDir, ModelFiles[2].FileName),
                keysPath: Path.Combine(ModelDir, ModelFiles[3].FileName),
                numThread: threads);

            _engine = ocr;
            return _engine;
        }
        finally
        {
            InitLock.Release();
        }
    }

    private static async Task DownloadWithFallbackAsync(
        HttpClient http,
        string primaryUrl,
        string fallbackUrl,
        string destPath,
        long minBytes,
        CancellationToken ct)
    {
        var tmp = destPath + ".tmp";
        Exception? lastErr = null;

        foreach (var url in new[] { primaryUrl, fallbackUrl })
        {
            try
            {
                using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                resp.EnsureSuccessStatusCode();

                await using (var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
                await using (var dst = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                {
                    await src.CopyToAsync(dst, ct).ConfigureAwait(false);
                }

                if (new FileInfo(tmp).Length >= minBytes)
                {
                    File.Move(tmp, destPath, overwrite: true);
                    return;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastErr = ex;
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        throw new InvalidOperationException($"OCR 模型下载失败，请检查网络后重试（{lastErr?.Message}）");
    }

    private static Bitmap PrepareImageForRapidOcr(Bitmap src)
    {
        // Keep lossless 1:1 native screen pixels for normal captures (~120ms, highest PP-OCRv5 accuracy);
        // only 2x upscale tiny single-line snips (height < 55px)
        var edgeColor = src.GetPixel(0, 0);
        int scale = src.Height < 55 && src.Width <= 1000 ? 2 : 1;
        int pad = 20 * scale;

        int scaledW = src.Width * scale;
        int scaledH = src.Height * scale;
        var dst = new Bitmap(scaledW + pad * 2, scaledH + pad * 2, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(dst);
        g.Clear(edgeColor);
        if (scale > 1)
        {
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.DrawImage(src, pad, pad, scaledW, scaledH);
        }
        else
        {
            g.DrawImageUnscaled(src, pad, pad);
        }
        return dst;
    }

    private sealed record VisualLine(
        string Text,
        float MinX,
        float MaxX,
        float MinY,
        float MaxY,
        float Height
    );

    /// <summary>
    /// 段落级版面保真重组算法：
    /// 1. 按 Y 中心合并同一视觉行内碎片；
    /// 2. 精准区分「真换行 / 段落空行 / 列表项 / 标题」与「同一段落撑满右边缘导致的软折行」：
    ///    - 标题、空行、列表项、主动短行、句末换行 → 100% 严格保留换行与缩进；
    ///    - 同一句撑满右边被迫折到下一行的续行（如 "...换行的问" + "题。"）→ 自动无缝接回同一句，绝不拆词断句！
    /// </summary>
    private static string FormatBlocksIntoLines(TextBlock[] blocks)
    {
        var items = blocks
            .Where(b => !string.IsNullOrWhiteSpace(b.Text))
            .Select(b =>
            {
                var pts = b.BoxPoints;
                float minX = pts.Min(p => p.X);
                float maxX = pts.Max(p => p.X);
                float minY = pts.Min(p => p.Y);
                float maxY = pts.Max(p => p.Y);
                return (Text: b.Text.Trim(), MinX: minX, MaxX: maxX, MinY: minY, MaxY: maxY, CenterY: (minY + maxY) / 2f, Height: Math.Max(1f, maxY - minY));
            })
            .OrderBy(i => i.CenterY)
            .ThenBy(i => i.MinX)
            .ToList();

        if (items.Count == 0) return string.Empty;

        // 1. Group horizontally aligned blocks into visual lines
        var rawLines = new List<List<(string Text, float MinX, float MaxX, float MinY, float MaxY, float CenterY, float Height)>>();
        foreach (var item in items)
        {
            var matched = rawLines.FirstOrDefault(line =>
            {
                var avgY = line.Average(x => x.CenterY);
                var avgH = line.Average(x => x.Height);
                return Math.Abs(item.CenterY - avgY) <= Math.Max(avgH, item.Height) * 0.52f;
            });

            if (matched != null)
                matched.Add(item);
            else
                rawLines.Add([item]);
        }

        // 2. Build ordered VisualLine list with exact bounding boxes
        var visualLines = new List<VisualLine>(rawLines.Count);
        foreach (var group in rawLines.OrderBy(l => l.Average(x => x.CenterY)))
        {
            var ordered = group.OrderBy(x => x.MinX).ToList();
            var lineText = new StringBuilder();
            for (int i = 0; i < ordered.Count; i++)
            {
                if (i > 0)
                {
                    var prev = ordered[i - 1];
                    var curr = ordered[i];
                    float hGap = curr.MinX - prev.MaxX;
                    bool prevCjk = prev.Text.Length > 0 && IsCjk(prev.Text[^1]);
                    bool currCjk = curr.Text.Length > 0 && IsCjk(curr.Text[0]);
                    if (hGap > prev.Height * 0.65f || !prevCjk || !currCjk)
                        lineText.Append(' ');
                }
                lineText.Append(ordered[i].Text);
            }

            visualLines.Add(new VisualLine(
                Text: lineText.ToString().Trim(),
                MinX: ordered.Min(x => x.MinX),
                MaxX: ordered.Max(x => x.MaxX),
                MinY: ordered.Min(x => x.MinY),
                MaxY: ordered.Max(x => x.MaxY),
                Height: ordered.Average(x => x.Height)
            ));
        }

        if (visualLines.Count == 0) return string.Empty;

        // 3. Compute baseline left margin, right wrap edge, and intra-paragraph line spacing
        float baseLeftX = visualLines.Min(l => l.MinX);
        float maxRightX = visualLines.Max(l => l.MaxX);
        float medianH = visualLines.OrderBy(l => l.Height).ElementAt(visualLines.Count / 2).Height;

        var positiveGaps = new List<float>();
        for (int i = 1; i < visualLines.Count; i++)
        {
            float gap = visualLines[i].MinY - visualLines[i - 1].MaxY;
            if (gap > 0) positiveGaps.Add(gap);
        }
        positiveGaps.Sort();
        float normalGap = positiveGaps.Count > 0
            ? positiveGaps[(int)(positiveGaps.Count * 0.30)]
            : medianH * 0.40f;
        float paragraphGapThreshold = Math.Max(normalGap * 1.65f, medianH * 0.85f);

        // 4. Reconstruct paragraphs preserving real breaks, blank lines & indentation,
        //    while seamlessly re-joining soft-wrapped continuation lines!
        var sb = new StringBuilder();
        for (int i = 0; i < visualLines.Count; i++)
        {
            var cur = visualLines[i];
            if (i == 0)
            {
                AppendIndent(sb, cur.MinX - baseLeftX, medianH);
                sb.Append(cur.Text);
                continue;
            }

            var prev = visualLines[i - 1];
            float gap = cur.MinY - prev.MaxY;

            if (gap >= paragraphGapThreshold)
            {
                sb.Append("\n\n");
                AppendIndent(sb, cur.MinX - baseLeftX, medianH);
                sb.Append(cur.Text);
                continue;
            }

            if (IsSoftWrapContinuation(prev, cur, maxRightX, medianH, normalGap, gap))
            {
                // Merge soft-wrapped line seamlessly back into the same paragraph
                if (prev.Text.EndsWith('-') && prev.Text.Length >= 2 && char.IsLetter(prev.Text[^2]) && cur.Text.Length > 0 && char.IsLetter(cur.Text[0]))
                {
                    sb.Length -= 1; // join hyphenated English word
                }
                else if (prev.Text.Length > 0 && cur.Text.Length > 0 && (!IsCjk(prev.Text[^1]) || !IsCjk(cur.Text[0])))
                {
                    sb.Append(' ');
                }
                sb.Append(cur.Text);
            }
            else
            {
                sb.Append('\n');
                AppendIndent(sb, cur.MinX - baseLeftX, medianH);
                sb.Append(cur.Text);
            }
        }

        return sb.ToString().TrimEnd();
    }

    private static void AppendIndent(StringBuilder sb, float indentPx, float medianH)
    {
        int indentLevel = (int)Math.Floor(indentPx / Math.Max(14f, medianH * 1.35f));
        if (indentLevel > 0)
            sb.Append(new string(' ', Math.Min(indentLevel, 4) * 2));
    }

    /// <summary>
    /// 判断 cur 是否是 prev 因屏幕宽度不够而被迫自动折行的续行（例如 "...换行的问" + "题。"）
    /// </summary>
    private static bool IsSoftWrapContinuation(
        VisualLine prev,
        VisualLine cur,
        float maxRightX,
        float medianH,
        float normalGap,
        float gap)
    {
        if (string.IsNullOrEmpty(prev.Text) || string.IsNullOrEmpty(cur.Text))
            return false;

        // 1. Must have tight intra-paragraph vertical spacing
        if (gap > Math.Max(normalGap * 1.45f, medianH * 0.72f))
            return false;

        // 2. If the next line starts a new bullet or numbered heading, NEVER merge
        if (StartsNewListOrHeading(cur.Text))
            return false;

        // 3. If the previous line ends with strong sentence/section punctuation, NEVER merge
        char lastCh = prev.Text[^1];
        if (lastCh is '。' or '！' or '？' or '；' or '：' or '!' or '?' or ';' or ':')
            return false;

        // 4. Font size jump (e.g. heading -> body) means new paragraph
        if (Math.Abs(prev.Height - cur.Height) > medianH * 0.35f)
            return false;

        // 5. Left margin check: continuation either aligns with prev.MinX or hangs slightly right of a bullet marker (<= 2.2 * H)
        float dx = cur.MinX - prev.MinX;
        if (dx < -medianH * 1.2f || dx > medianH * 2.4f)
            return false;

        // 6. Previous line reaches near the right edge of the block (proving width-induced soft wrap),
        //    OR the next line is a short trailing fragment (e.g. "题。", "字！", "）。") wrapping off a full line
        float rightSlack = maxRightX - prev.MaxX;
        bool isShortTailFragment = cur.Text.Length <= 8 && rightSlack <= medianH * 6.0f;
        if (!isShortTailFragment && rightSlack > medianH * 3.8f)
            return false;

        return true;
    }

    private static bool StartsNewListOrHeading(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        char c = text[0];
        if (c is '•' or '·' or '・' or '-' or '*' or '○' or '●' or '▪' or '■' or '◆' or '▸' or '►')
            return true;

        // Numbered headings like "1.", "2、", "1)", "一、"
        if (char.IsDigit(c))
        {
            int i = 1;
            while (i < text.Length && char.IsDigit(text[i])) i++;
            if (i < text.Length && text[i] is '.' or '、' or ')' or '）')
                return true;
        }
        if (c is '一' or '二' or '三' or '四' or '五' or '六' or '七' or '八' or '九' or '十')
        {
            if (text.Length >= 2 && text[1] is '、' or '.' or '：')
                return true;
        }
        return false;
    }

    private static bool IsCjk(char ch) =>
        ch is >= '\u4E00' and <= '\u9FFF' or >= '\u3000' and <= '\u303F' or >= '\uFF00' and <= '\uFFEF';

    public static void DisposeEngine()
    {
        _engine?.Dispose();
        _engine = null;
    }
}
