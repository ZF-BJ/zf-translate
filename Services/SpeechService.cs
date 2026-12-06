using System.Net;
using System.Runtime.InteropServices;
using System.Text;

namespace FlashTranslate.Services;

/// <summary>
/// 零依赖语音朗读服务：优先使用免费 Google TTS（发音自然），离线或失败自动无缝降级到 Windows 本地 SAPI 语音合成。
/// </summary>
public sealed class SpeechService : IDisposable
{
    private const string MciAlias = "zf_tts_audio";
    private readonly HttpClient _http;
    private readonly string _tempMp3Path;
    private CancellationTokenSource? _playCts;
    private dynamic? _sapiVoice;

    public bool IsPlaying { get; private set; }
    public event Action<bool>? PlayingStateChanged;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, StringBuilder? buffer, int bufferSize, IntPtr hwndCallback);

    public SpeechService()
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            UseProxy = true
        };
        _http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(5)
        };
        _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0.0.0 Safari/537.36");
        _tempMp3Path = Path.Combine(Path.GetTempPath(), "zf_translate_tts.mp3");
    }

    public void Stop()
    {
        _playCts?.Cancel();
        _playCts = null;

        try { mciSendString($"close {MciAlias}", null, 0, IntPtr.Zero); } catch { }

        try
        {
            if (_sapiVoice != null)
            {
                // SVSFPurgeBeforeSpeak = 2 | SVSFlagsAsync = 1
                _sapiVoice.Speak("", 3);
            }
        }
        catch { }

        SetPlaying(false);
    }

    public async Task SpeakAsync(string text, string langCode)
    {
        Stop();
        text = text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        // Trim overly long text to first ~280 chars for snappy playback
        if (text.Length > 280) text = text[..280];

        var cts = new CancellationTokenSource();
        _playCts = cts;
        var ct = cts.Token;

        SetPlaying(true);
        try
        {
            bool playedOnline = await TryPlayGoogleTtsAsync(text, langCode, ct).ConfigureAwait(false);
            if (!playedOnline && !ct.IsCancellationRequested)
            {
                await PlayWindowsSapiFallbackAsync(text, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
            // Swallow playback errors cleanly
        }
        finally
        {
            if (_playCts == cts)
            {
                SetPlaying(false);
            }
        }
    }

    private async Task<bool> TryPlayGoogleTtsAsync(string text, string langCode, CancellationToken ct)
    {
        try
        {
            var tl = NormalizeTtsLang(langCode);
            var url = $"https://translate.googleapis.com/translate_tts?ie=UTF-8&client=gtx&tl={Uri.EscapeDataString(tl)}&q={Uri.EscapeDataString(text)}";
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return false;

            var bytes = await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            if (bytes.Length < 256) return false;

            mciSendString($"close {MciAlias}", null, 0, IntPtr.Zero);
            await File.WriteAllBytesAsync(_tempMp3Path, bytes, ct).ConfigureAwait(false);

            int openErr = mciSendString($"open \"{_tempMp3Path}\" type mpegvideo alias {MciAlias}", null, 0, IntPtr.Zero);
            if (openErr != 0) return false;

            mciSendString($"play {MciAlias}", null, 0, IntPtr.Zero);

            // Poll playback status until done or cancelled
            var sb = new StringBuilder(64);
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(120, ct).ConfigureAwait(false);
                sb.Clear();
                int stErr = mciSendString($"status {MciAlias} mode", sb, sb.Capacity, IntPtr.Zero);
                if (stErr != 0 || !sb.ToString().Equals("playing", StringComparison.OrdinalIgnoreCase))
                    break;
            }

            mciSendString($"close {MciAlias}", null, 0, IntPtr.Zero);
            return true;
        }
        catch (OperationCanceledException)
        {
            mciSendString($"close {MciAlias}", null, 0, IntPtr.Zero);
            throw;
        }
        catch
        {
            mciSendString($"close {MciAlias}", null, 0, IntPtr.Zero);
            return false;
        }
    }

    private Task PlayWindowsSapiFallbackAsync(string text, CancellationToken ct)
    {
        return Task.Run(() =>
        {
            try
            {
                if (ct.IsCancellationRequested) return;
                var sapiType = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (sapiType == null) return;
                _sapiVoice ??= Activator.CreateInstance(sapiType);
                _sapiVoice?.Speak(text, 0); // synchronous in background thread; Stop() purges it
            }
            catch { }
        }, ct);
    }

    private static string NormalizeTtsLang(string code) => code.ToLowerInvariant() switch
    {
        "zh" or "zh-cn" or "zh-hans" => "zh-CN",
        "zh-tw" or "zh-hant" => "zh-TW",
        "ja" => "ja",
        "ko" => "ko",
        "fr" => "fr",
        "de" => "de",
        "es" => "es",
        "ru" => "ru",
        _ => "en"
    };

    private void SetPlaying(bool playing)
    {
        if (IsPlaying == playing) return;
        IsPlaying = playing;
        PlayingStateChanged?.Invoke(playing);
    }

    public void Dispose()
    {
        Stop();
        _http.Dispose();
        try { if (File.Exists(_tempMp3Path)) File.Delete(_tempMp3Path); } catch { }
    }
}
