using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FlashTranslate.Config;

namespace FlashTranslate.Services;

public sealed record TranslationResult(
    string SourceText,
    string TranslatedText,
    string TargetLang,
    string EngineName,
    long ElapsedMs,
    bool FromCache = false
);

public sealed partial class TranslationService : IDisposable
{
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private readonly HttpClient _googleClient;
    private readonly HttpClient _bingClient;
    private readonly SemaphoreSlim _bingTokenLock = new(1, 1);

    private string? _bingIg;
    private string? _bingIid;
    private string? _bingKey;
    private string? _bingToken;
    private DateTime _bingTokenExpiry = DateTime.MinValue;
    private int _bingCallCounter;

    // Simple bounded cache (text + targetLang -> result)
    private readonly ConcurrentDictionary<string, (string Text, string Engine)> _cache = new();
    private const int MaxCacheEntries = 500;

    public TranslationService()
    {
        var googleHandler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(3),
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
            UseProxy = true
        };
        _googleClient = new HttpClient(googleHandler)
        {
            Timeout = TimeSpan.FromMilliseconds(4500),
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower
        };
        _googleClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUserAgent);

        var bingHandler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(3),
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
            UseCookies = true,
            CookieContainer = new CookieContainer(),
            UseProxy = true
        };
        _bingClient = new HttpClient(bingHandler)
        {
            Timeout = TimeSpan.FromMilliseconds(4500),
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower
        };
        _bingClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
    }

    /// <summary>后台静默预热 TLS 连接和必应 Token，让第一次翻译也极速响应</summary>
    public void StartWarmUp()
    {
        _ = Task.Run(async () =>
        {
            var tasks = new List<Task>
            {
                WarmUpUrlAsync(_googleClient, "https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl=auto&tl=zh-CN&q=ok"),
                WarmUpUrlAsync(_googleClient, "https://translate.googleapis.com/translate_a/t?client=dict-chrome-ex&sl=auto&tl=zh-CN&q=ok"),
                EnsureBingTokenAsync(forceRefresh: true, CancellationToken.None)
            };
            try { await Task.WhenAll(tasks).ConfigureAwait(false); } catch { }
        });
    }

    private static async Task WarmUpUrlAsync(HttpClient client, string url)
    {
        try
        {
            using var cts = new CancellationTokenSource(4000);
            using var _ = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
        }
        catch { }
    }

    public static string ResolveTargetLanguage(string text, AppConfig config)
    {
        int cjk = 0;
        int letters = 0;
        foreach (char ch in text)
        {
            if (ch is >= '\u4E00' and <= '\u9FFF' or >= '\u3400' and <= '\u4DBF')
            {
                cjk++;
                letters++;
            }
            else if (char.IsLetter(ch))
            {
                letters++;
            }
        }

        // 如果有中文且占比 >= 20%，翻译成设定的外语；否则翻译成中文
        bool isMostlyChinese = cjk > 0 && (letters == 0 || (double)cjk / letters >= 0.20);
        return isMostlyChinese ? config.ForeignTargetLang : config.NativeTargetLang;
    }

    /// <summary>
    /// 智能去换行（PDF/论文/代码注释神器）：
    /// 保留空行段落和列表项换行，自动合并英文断词连字符与句中硬回车。
    /// </summary>
    public static string CleanPdfLineBreaks(string raw)
    {
        if (!raw.Contains('\n') && !raw.Contains('\r')) return raw;

        var normalized = raw.Replace("\r\n", "\n").Replace('\r', '\n');
        // Split paragraphs by blank lines
        var paragraphs = BlankLineSplitRegex().Split(normalized);
        var resultParagraphs = new List<string>(paragraphs.Length);

        foreach (var para in paragraphs)
        {
            var lines = para.Split('\n');
            var sb = new System.Text.StringBuilder();

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0) continue;

                if (sb.Length == 0)
                {
                    sb.Append(line);
                    continue;
                }

                // Preserve explicit bullet / numbered list items (including fullwidth ・ and no-space bullets)
                bool isListLine = ListPrefixRegex().IsMatch(line);
                char prevLast = sb[^1];
                bool prevEndedSentence = prevLast is '。' or '！' or '？' or '；' or '：' or '.' or '!' or '?' or ':';

                if (isListLine || prevEndedSentence)
                {
                    sb.Append('\n').Append(line);
                }
                else if (prevLast == '-' && sb.Length >= 2 && char.IsLetter(sb[^2]) && char.IsLetter(line[0]))
                {
                    // Merge hyphenated English word across line break: "transla-\ntion" -> "translation"
                    sb.Length -= 1;
                    sb.Append(line);
                }
                else
                {
                    bool prevIsCjk = prevLast is >= '\u4E00' and <= '\u9FFF' or >= '\u3000' and <= '\u303F';
                    bool nextIsCjk = line[0] is >= '\u4E00' and <= '\u9FFF';
                    if (!prevIsCjk || !nextIsCjk)
                        sb.Append(' ');
                    sb.Append(line);
                }
            }

            if (sb.Length > 0)
                resultParagraphs.Add(sb.ToString());
        }

        return string.Join("\n\n", resultParagraphs);
    }

    public async Task<TranslationResult> TranslateAsync(
        string text,
        AppConfig config,
        string? explicitTargetLang = null,
        CancellationToken ct = default,
        bool preserveRawLayout = false)
    {
        // Keep leading indentation on non-first lines; only trim trailing whitespace & leading blank lines
        text = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n', ' ', '\t');
        if (string.IsNullOrEmpty(text))
        {
            return new TranslationResult("", "", config.NativeTargetLang, "None", 0);
        }

        if (!preserveRawLayout && config.SmartJoinLines)
        {
            text = CleanPdfLineBreaks(text);
        }

        var targetLang = string.IsNullOrWhiteSpace(explicitTargetLang)
            ? ResolveTargetLanguage(text, config)
            : explicitTargetLang;

        var cacheKey = $"{targetLang}\u001F{text}";
        if (_cache.TryGetValue(cacheKey, out var cached))
        {
            return new TranslationResult(text, cached.Text, targetLang, $"{cached.Engine}(缓存)", 0, FromCache: true);
        }

        var sw = Stopwatch.StartNew();
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linkedCts.CancelAfter(5500);

        var candidates = new List<Task<(string Text, string Engine)>>();

        switch (config.Engine)
        {
            case EngineMode.GoogleOnly:
                candidates.Add(TranslateGoogleAsync("https://clients5.google.com/translate_a/t", "Google-Fast", text, targetLang, linkedCts.Token));
                candidates.Add(TranslateGoogleAsync("https://translate.googleapis.com/translate_a/t", "Google-Alt", text, targetLang, linkedCts.Token));
                break;

            case EngineMode.BingOnly:
                candidates.Add(TranslateBingAsync(text, targetLang, linkedCts.Token));
                break;

            case EngineMode.RaceAll:
            default:
                candidates.Add(TranslateGoogleAsync("https://clients5.google.com/translate_a/t", "Google", text, targetLang, linkedCts.Token));
                candidates.Add(TranslateGoogleAsync("https://translate.googleapis.com/translate_a/t", "Google-2", text, targetLang, linkedCts.Token));
                candidates.Add(TranslateBingAsync(text, targetLang, linkedCts.Token));
                break;
        }

        Exception? lastError = null;
        while (candidates.Count > 0)
        {
            var finished = await Task.WhenAny(candidates).ConfigureAwait(false);
            candidates.Remove(finished);

            try
            {
                var (translated, engine) = await finished.ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(translated))
                {
                    sw.Stop();
                    linkedCts.Cancel(); // 取消其余慢的竞速请求

                    if (_cache.Count >= MaxCacheEntries)
                    {
                        _cache.Clear();
                    }
                    _cache[cacheKey] = (translated, engine);

                    return new TranslationResult(text, translated, targetLang, engine, sw.ElapsedMilliseconds);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex;
            }
        }

        throw new InvalidOperationException(
            $"翻译请求失败，请检查网络连接（{lastError?.Message ?? "所有免费接口均超时"}）");
    }

    private async Task<(string Text, string Engine)> TranslateGoogleAsync(
        string baseUrl,
        string engineName,
        string text,
        string targetLang,
        CancellationToken ct)
    {
        var gTarget = MapToGoogleLang(targetLang);
        var url = $"{baseUrl}?client=dict-chrome-ex&sl=auto&tl={Uri.EscapeDataString(gTarget)}";

        // Multi-line layout-preserving mode: send each non-empty line as its own `q` field in a SINGLE HTTP request!
        // This guarantees 1:1 exact preservation of every line break, blank line, and leading indentation.
        if (text.Contains('\n'))
        {
            var rawLines = text.Split('\n');
            var nonEmptyIndices = new List<int>();
            var formPairs = new List<KeyValuePair<string, string>>();
            var indents = new string[rawLines.Length];

            for (int i = 0; i < rawLines.Length; i++)
            {
                var line = rawLines[i];
                int leading = 0;
                while (leading < line.Length && (line[leading] == ' ' || line[leading] == '\t'))
                    leading++;
                indents[i] = line[..leading];
                var body = line[leading..].TrimEnd();
                if (body.Length > 0)
                {
                    nonEmptyIndices.Add(i);
                    formPairs.Add(new KeyValuePair<string, string>("q", body));
                }
            }

            if (formPairs.Count > 0 && formPairs.Count <= 45)
            {
                using var batchContent = new FormUrlEncodedContent(formPairs);
                using var batchResp = await _googleClient.PostAsync(url, batchContent, ct).ConfigureAwait(false);
                batchResp.EnsureSuccessStatusCode();

                var batchJson = await batchResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var translatedLines = ParseGoogleBatchLines(batchJson);
                if (translatedLines.Count == nonEmptyIndices.Count)
                {
                    var outputLines = new string[rawLines.Length];
                    for (int i = 0; i < rawLines.Length; i++) outputLines[i] = "";
                    for (int k = 0; k < nonEmptyIndices.Count; k++)
                    {
                        int idx = nonEmptyIndices[k];
                        outputLines[idx] = indents[idx] + translatedLines[k];
                    }
                    return (string.Join("\n", outputLines), engineName);
                }
            }
        }

        using var content = new FormUrlEncodedContent([new KeyValuePair<string, string>("q", text)]);
        using var resp = await _googleClient.PostAsync(url, content, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();

        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var translated = ParseGoogleDictChromeResponse(json);
        return (translated, engineName);
    }

    private static List<string> ParseGoogleBatchLines(string json)
    {
        var result = new List<string>();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array) return result;

        foreach (var item in root.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() > 0 && item[0].ValueKind == JsonValueKind.String)
                result.Add((item[0].GetString() ?? "").Trim());
            else if (item.ValueKind == JsonValueKind.String)
                result.Add((item.GetString() ?? "").Trim());
        }
        return result;
    }

    private static string ParseGoogleDictChromeResponse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
            return "";

        // Format A: [["translated text", "en"]] or multiple segments
        // Format B: ["translated text"]
        var parts = new List<string>();
        foreach (var item in root.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() > 0 && item[0].ValueKind == JsonValueKind.String)
            {
                parts.Add(item[0].GetString() ?? "");
            }
            else if (item.ValueKind == JsonValueKind.String)
            {
                parts.Add(item.GetString() ?? "");
            }
        }
        return string.Concat(parts).Trim();
    }

    private async Task<(string Text, string Engine)> TranslateBingAsync(
        string text,
        string targetLang,
        CancellationToken ct)
    {
        await EnsureBingTokenAsync(forceRefresh: false, ct).ConfigureAwait(false);
        if (string.IsNullOrEmpty(_bingKey) || string.IsNullOrEmpty(_bingToken))
            throw new InvalidOperationException("Bing token unavailable");

        var bTarget = MapToBingLang(targetLang);
        var res = await CallBingTranslateOnceAsync(text, bTarget, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(res))
        {
            return (res, "Bing");
        }

        // Token 可能已失效，刷新一次重试
        await EnsureBingTokenAsync(forceRefresh: true, ct).ConfigureAwait(false);
        res = await CallBingTranslateOnceAsync(text, bTarget, ct).ConfigureAwait(false);
        return (res, "Bing");
    }

    private async Task<string> CallBingTranslateOnceAsync(string text, string bTarget, CancellationToken ct)
    {
        int seq = Interlocked.Increment(ref _bingCallCounter);
        var url = $"https://cn.bing.com/ttranslatev3?isVertical=1&IG={Uri.EscapeDataString(_bingIg ?? "")}&IID={Uri.EscapeDataString(_bingIid ?? "translator.5023")}.{seq}";

        using var content = new FormUrlEncodedContent([
            new KeyValuePair<string, string>("fromLang", "auto-detect"),
            new KeyValuePair<string, string>("text", text),
            new KeyValuePair<string, string>("to", bTarget),
            new KeyValuePair<string, string>("token", _bingToken!),
            new KeyValuePair<string, string>("key", _bingKey!)
        ]);

        using var resp = await _bingClient.PostAsync(url, content, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode) return "";

        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
        {
            var first = root[0];
            if (first.TryGetProperty("translations", out var arr) && arr.ValueKind == JsonValueKind.Array && arr.GetArrayLength() > 0)
            {
                return arr[0].GetProperty("text").GetString()?.Trim() ?? "";
            }
        }
        return "";
    }

    private async Task EnsureBingTokenAsync(bool forceRefresh, CancellationToken ct)
    {
        if (!forceRefresh && DateTime.UtcNow < _bingTokenExpiry && !string.IsNullOrEmpty(_bingToken))
            return;

        await _bingTokenLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!forceRefresh && DateTime.UtcNow < _bingTokenExpiry && !string.IsNullOrEmpty(_bingToken))
                return;

            var html = await _bingClient.GetStringAsync("https://cn.bing.com/translator", ct).ConfigureAwait(false);
            var ig = IgRegex().Match(html).Groups[1].Value;
            var iid = IidRegex().Match(html).Groups[1].Value;
            var abuse = AbuseRegex().Match(html);
            if (abuse.Success)
            {
                _bingIg = ig;
                _bingIid = string.IsNullOrEmpty(iid) ? "translator.5023" : iid;
                _bingKey = abuse.Groups[1].Value;
                _bingToken = abuse.Groups[2].Value;
                _bingTokenExpiry = DateTime.UtcNow.AddMinutes(20);
            }
        }
        catch
        {
            // Ignore warm-up failures
        }
        finally
        {
            _bingTokenLock.Release();
        }
    }

    private static string MapToGoogleLang(string code) => code switch
    {
        "zh" or "zh-Hans" or "zh-CN" => "zh-CN",
        "zh-Hant" or "zh-TW" => "zh-TW",
        _ => code
    };

    private static string MapToBingLang(string code) => code switch
    {
        "zh" or "zh-CN" or "zh-Hans" => "zh-Hans",
        "zh-TW" or "zh-Hant" => "zh-Hant",
        _ => code
    };

    [GeneratedRegex(@"IG:""([^""]+)""")]
    private static partial Regex IgRegex();

    [GeneratedRegex(@"data-iid=""([^""]+)""")]
    private static partial Regex IidRegex();

    [GeneratedRegex(@"params_AbusePreventionHelper\s*=\s*\[(\d+),""([^""]+)""")]
    private static partial Regex AbuseRegex();

    [GeneratedRegex(@"\n\s*\n+")]
    private static partial Regex BlankLineSplitRegex();

    [GeneratedRegex(@"^([-*•·・○●▪■◆◇▸►]|(\d+[\.\)、]))")]
    private static partial Regex ListPrefixRegex();

    public void Dispose()
    {
        _googleClient.Dispose();
        _bingClient.Dispose();
        _bingTokenLock.Dispose();
    }
}
