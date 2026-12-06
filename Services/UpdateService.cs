using System.Diagnostics;
using System.Text;
using System.Text.Json;
using FlashTranslate.Config;

namespace FlashTranslate.Services;

public sealed record UpdateCheckResult(
    bool HasUpdate,
    string CurrentVersion,
    string LatestVersion,
    string ReleaseNotes,
    string ReleasePageUrl,
    string? DownloadUrl,
    string? AssetName,
    long AssetSizeBytes
);

/// <summary>
/// GitHub Releases 自动检查更新 & 一键原地替换热更新服务
/// 自动识别当前是轻量版还是独立免环境版，精准匹配对应安装包。
/// </summary>
public static class UpdateService
{
    public const string LatestReleaseApi = "https://api.github.com/repos/ZF-BJ/zf-translate/releases/latest";
    public const string ReleasesPageUrl = "https://github.com/ZF-BJ/zf-translate/releases";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            UseProxy = true
        };
        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(12)
        };
        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"ZFTranslate/{AppConfig.CurrentVersion}");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");
        return client;
    }

    public static bool IsCurrentStandalone()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
            {
                // Standalone self-contained builds are ~75 MB; Lite builds with WinRT OCR projection are ~25 MB
                return new FileInfo(exe).Length >= 45L * 1024 * 1024;
            }
        }
        catch { }
        return false;
    }

    public static async Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken ct = default)
    {
        using var resp = await Http.GetAsync(LatestReleaseApi, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();

        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string tagName = root.TryGetProperty("tag_name", out var tagEl) ? (tagEl.GetString() ?? "") : "";
        string latestVer = tagName.TrimStart('v', 'V').Trim();
        string pageUrl = root.TryGetProperty("html_url", out var urlEl) ? (urlEl.GetString() ?? ReleasesPageUrl) : ReleasesPageUrl;
        string notes = root.TryGetProperty("body", out var bodyEl) ? (bodyEl.GetString() ?? "") : "";

        bool hasUpdate = IsNewerVersion(latestVer, AppConfig.CurrentVersion);

        // Pick best matching .exe asset (Lite vs Standalone)
        string? downloadUrl = null;
        string? assetName = null;
        long assetSize = 0;

        bool wantStandalone = IsCurrentStandalone();
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            string? fallbackUrl = null;
            string? fallbackName = null;
            long fallbackSize = 0;

            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? (n.GetString() ?? "") : "";
                var dl = asset.TryGetProperty("browser_download_url", out var d) ? (d.GetString() ?? "") : "";
                var sz = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var l) ? l : 0L;

                if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(dl))
                    continue;

                if (fallbackUrl == null)
                {
                    fallbackUrl = dl;
                    fallbackName = name;
                    fallbackSize = sz;
                }

                bool isAssetStandalone = name.Contains("Standalone", StringComparison.OrdinalIgnoreCase);
                bool isAssetLite = name.Contains("Lite", StringComparison.OrdinalIgnoreCase);

                if ((wantStandalone && isAssetStandalone) || (!wantStandalone && isAssetLite))
                {
                    downloadUrl = dl;
                    assetName = name;
                    assetSize = sz;
                    break;
                }
            }

            if (downloadUrl == null)
            {
                downloadUrl = fallbackUrl;
                assetName = fallbackName;
                assetSize = fallbackSize;
            }
        }

        return new UpdateCheckResult(
            HasUpdate: hasUpdate,
            CurrentVersion: AppConfig.CurrentVersion,
            LatestVersion: string.IsNullOrEmpty(latestVer) ? AppConfig.CurrentVersion : latestVer,
            ReleaseNotes: notes,
            ReleasePageUrl: pageUrl,
            DownloadUrl: downloadUrl,
            AssetName: assetName,
            AssetSizeBytes: assetSize);
    }

    public static bool IsNewerVersion(string latest, string current)
    {
        if (Version.TryParse(NormalizeVer(latest), out var vLatest) &&
            Version.TryParse(NormalizeVer(current), out var vCurrent))
        {
            return vLatest > vCurrent;
        }
        return !string.IsNullOrWhiteSpace(latest) &&
               !latest.Equals(current, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeVer(string v)
    {
        var clean = v.Trim().TrimStart('v', 'V').Split('-')[0];
        var parts = clean.Split('.');
        return parts.Length == 2 ? $"{clean}.0" : clean;
    }

    /// <summary>
    /// 下载新版 exe 到临时目录，并生成自清理热替换脚本：等待当前进程退出 -> 覆盖当前 exe -> 重启新版！
    /// </summary>
    public static async Task DownloadAndLaunchUpdaterAsync(
        string downloadUrl,
        IProgress<int>? progress,
        CancellationToken ct)
    {
        var currentExe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(currentExe) || !File.Exists(currentExe))
            throw new InvalidOperationException("无法定位当前程序路径，请前往 GitHub 手动下载。");

        var tempExe = Path.Combine(Path.GetTempPath(), $"ZFTranslate_new_{Guid.NewGuid():N}.exe");

        using var dlClient = new HttpClient(new SocketsHttpHandler { UseProxy = true })
        {
            Timeout = TimeSpan.FromMinutes(3)
        };
        dlClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", $"ZFTranslate/{AppConfig.CurrentVersion}");

        using (var resp = await dlClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
        {
            resp.EnsureSuccessStatusCode();
            long totalBytes = resp.Content.Headers.ContentLength ?? -1;

            await using var srcStream = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var dstStream = new FileStream(tempExe, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

            var buffer = new byte[81920];
            long copied = 0;
            int read;
            int lastPercent = -1;
            while ((read = await srcStream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                await dstStream.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                copied += read;
                if (totalBytes > 0)
                {
                    int pct = (int)Math.Clamp(copied * 100L / totalBytes, 0, 100);
                    if (pct != lastPercent)
                    {
                        lastPercent = pct;
                        progress?.Report(pct);
                    }
                }
            }
        }

        if (new FileInfo(tempExe).Length < 100_000)
        {
            try { File.Delete(tempExe); } catch { }
            throw new InvalidOperationException("下载的新版本文件不完整，已取消替换。");
        }

        progress?.Report(100);

        // Write a clean UTF-8 batch script to swap the running exe once we exit
        var batPath = Path.Combine(Path.GetTempPath(), $"zf_update_{Guid.NewGuid():N}.cmd");
        int pid = Environment.ProcessId;
        var script = new StringBuilder();
        script.AppendLine("@echo off");
        script.AppendLine("chcp 65001 >nul");
        script.AppendLine("set RETRIES=0");
        script.AppendLine(":waitloop");
        script.AppendLine($"tasklist /FI \"PID eq {pid}\" 2>nul | find \"{pid}\" >nul");
        script.AppendLine("if %ERRORLEVEL%==0 (");
        script.AppendLine("  set /a RETRIES+=1");
        script.AppendLine("  if %RETRIES% LSS 20 (");
        script.AppendLine("    timeout /t 1 /nobreak >nul");
        script.AppendLine("    goto waitloop");
        script.AppendLine("  )");
        script.AppendLine(")");
        script.AppendLine($"copy /Y \"{tempExe}\" \"{currentExe}\" >nul");
        script.AppendLine($"del /F /Q \"{tempExe}\" >nul 2>&1");
        script.AppendLine($"start \"\" \"{currentExe}\"");
        script.AppendLine("del \"%~f0\" >nul 2>&1");

        File.WriteAllText(batPath, script.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{batPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }
}
