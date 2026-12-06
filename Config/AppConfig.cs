using System.Text.Json;
using Microsoft.Win32;

namespace FlashTranslate.Config;

public enum EngineMode
{
    RaceAll = 0,     // Google + Bing 并发竞速，谁先返回用谁（最快最稳）
    GoogleOnly = 1,  // 仅 Google 双节点竞速
    BingOnly = 2     // 仅微软必应国内直连
}

public sealed class HotkeySetting
{
    public uint Modifiers { get; set; }
    public uint Key { get; set; }

    public HotkeySetting() { }

    public HotkeySetting(uint modifiers, Keys key)
    {
        Modifiers = modifiers;
        Key = (uint)key;
    }

    public string ToDisplayString()
    {
        var parts = new List<string>();
        if ((Modifiers & 0x1000) != 0) parts.Add("`");
        if ((Modifiers & 0x0002) != 0) parts.Add("Ctrl");
        if ((Modifiers & 0x0001) != 0) parts.Add("Alt");
        if ((Modifiers & 0x0004) != 0) parts.Add("Shift");
        if ((Modifiers & 0x0008) != 0) parts.Add("Win");
        parts.Add(((Keys)Key).ToString());
        return string.Join(" + ", parts);
    }
}

public sealed class AppConfig
{
    public const string CurrentVersion = "1.1.6";

    /// <summary>配置热键方案版本：3 = 默认采用黄金左手键位 `+Q / `+W / `+S</summary>
    public int HotkeySchemaVersion { get; set; } = 3;

    public HotkeySetting PopupHotkey { get; set; } = new(0x1000, Keys.Q);   // ` + Q
    public HotkeySetting ReplaceHotkey { get; set; } = new(0x1000, Keys.W); // ` + W
    public HotkeySetting OcrHotkey { get; set; } = new(0x1000, Keys.S);     // ` + S

    /// <summary>中文翻成哪种外语（默认 en）</summary>
    public string ForeignTargetLang { get; set; } = "en";

    /// <summary>外语翻成哪种母语（默认 zh-CN）</summary>
    public string NativeTargetLang { get; set; } = "zh-CN";

    /// <summary>引擎策略</summary>
    public EngineMode Engine { get; set; } = EngineMode.RaceAll;

    /// <summary>反重力 8 套架构主题索引（0~4深色，5~7浅色）</summary>
    public int ThemeIndex { get; set; } = 0;

    /// <summary>强调色调色索引（0=跟随主题，1~6=独立调色）</summary>
    public int AccentIndex { get; set; } = 0;

    /// <summary>划词翻译后自动复制到剪贴板</summary>
    public bool AutoCopyOnPopup { get; set; } = false;

    /// <summary>原地替换前如果没有选中文本，自动全选当前输入框</summary>
    public bool AutoSelectAllOnReplace { get; set; } = true;

    /// <summary>翻译完成后恢复原剪贴板内容</summary>
    public bool RestoreClipboard { get; set; } = true;

    /// <summary>PDF/文档智能去换行（默认关闭，优先 100% 原样保留原始换行与排版；阅读 PDF 断行文档时可开启）</summary>
    public bool SmartJoinLines { get; set; } = false;

    /// <summary>启动时静默检查 GitHub 新版本</summary>
    public bool AutoCheckUpdate { get; set; } = true;

    /// <summary>开机自动启动</summary>
    public bool AutoStart { get; set; } = false;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true
    };

    public static string ConfigPath =>
        Path.Combine(AppContext.BaseDirectory, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                if (cfg != null)
                {
                    cfg.PopupHotkey ??= new(0x1000, Keys.Q);
                    cfg.ReplaceHotkey ??= new(0x1000, Keys.W);
                    cfg.OcrHotkey ??= new(0x1000, Keys.S);

                    // Auto-migrate legacy defaults to `+Q / `+W / `+S
                    if (cfg.HotkeySchemaVersion < 3)
                    {
                        if (cfg.PopupHotkey.Modifiers == 0x0001 && cfg.PopupHotkey.Key == (uint)Keys.Q)
                            cfg.PopupHotkey = new(0x1000, Keys.Q);
                        if ((cfg.ReplaceHotkey.Modifiers == 0x0001 || cfg.ReplaceHotkey.Modifiers == 0x1000) && cfg.ReplaceHotkey.Key == (uint)Keys.T)
                            cfg.ReplaceHotkey = new(0x1000, Keys.W);
                        if (cfg.OcrHotkey.Modifiers == 0x0001 && cfg.OcrHotkey.Key == (uint)Keys.S)
                            cfg.OcrHotkey = new(0x1000, Keys.S);
                        cfg.HotkeySchemaVersion = 3;
                        cfg.Save();
                    }
                    return cfg;
                }
            }
        }
        catch { }

        var defaults = new AppConfig();
        defaults.Save();
        return defaults;
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(this, JsonOpts);
            File.WriteAllText(ConfigPath, json);
        }
        catch { }
    }

    public static void ApplyAutoStart(bool enable)
    {
        const string runKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string appName = "ZF翻译";
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(runKeyPath, writable: true);
            if (key == null) return;
            key.DeleteValue("FlashTranslate", throwOnMissingValue: false);
            if (enable)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                    key.SetValue(appName, $"\"{exePath}\"");
            }
            else
            {
                key.DeleteValue(appName, throwOnMissingValue: false);
            }
        }
        catch { }
    }
}
