using System.IO.Pipes;
using FlashTranslate.Config;
using FlashTranslate.Native;
using FlashTranslate.Services;

namespace FlashTranslate.UI;

public sealed class TrayAppContext : ApplicationContext
{
    public const string PipeName = "FlashTranslate_WakePipe_v1";

    private const int HotkeyIdPopup = 1001;
    private const int HotkeyIdReplace = 1002;
    private const int HotkeyIdOcr = 1003;

    private readonly AppConfig _config;
    private readonly TranslationService _translator;
    private readonly SpeechService _speech;
    private readonly Icon _appIcon;
    private readonly NotifyIcon _trayIcon;
    private readonly HotkeyMessageWindow _hotkeyWindow;
    private readonly PopupForm _popupForm;
    private readonly StatusPillForm _statusPill;
    private readonly SettingsForm _settingsForm;
    private readonly CancellationTokenSource _appCts = new();

    private CancellationTokenSource? _activeOpCts;
    private UpdateCheckResult? _cachedUpdateInfo;
    private bool _isBusy;

    public TrayAppContext()
    {
        _config = AppConfig.Load();
        AgTheme.ActiveThemeIndex = _config.ThemeIndex;
        AgTheme.ActiveAccentIndex = _config.AccentIndex;

        _translator = new TranslationService();
        _translator.StartWarmUp();
        _speech = new SpeechService();

        _appIcon = IconFactory.CreateAppIcon(64);
        _popupForm = new PopupForm();
        _statusPill = new StatusPillForm();
        _settingsForm = new SettingsForm(_config, _appIcon, OnSettingsUpdated, OnThemeChanged, CheckUpdateAsync);

        _speech.PlayingStateChanged += playing => _popupForm.SetSpeakingState(playing);

        _popupForm.RetranslateRequested += async (source, targetLang) =>
        {
            await RunRetranslateInPopupAsync(source, targetLang);
        };
        _popupForm.ReplaceRequested += async translatedText =>
        {
            await Task.Delay(40);
            await ClipboardHelper.PasteAndRestoreAsync(translatedText, null, restoreClipboard: false);
        };
        _popupForm.SpeakRequested += async (text, lang) =>
        {
            if (_speech.IsPlaying)
                _speech.Stop();
            else
                await _speech.SpeakAsync(text, lang);
        };
        _popupForm.StopSpeakRequested += () => _speech.Stop();

        _hotkeyWindow = new HotkeyMessageWindow();
        _hotkeyWindow.HotkeyPressed += OnHotkeyPressed;

        _trayIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Visible = true,
            Text = BuildTooltip(),
            ContextMenuStrip = BuildTrayMenu()
        };
        _trayIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                ShowSettings();
        };

        RegisterAllHotkeys(showErrorBalloon: true);
        StartSingleInstancePipeListener();

        if (_config.AutoCheckUpdate)
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(3500);
                if (!_appCts.IsCancellationRequested)
                    await CheckUpdateAsync(interactive: false);
            });
        }

        ShowSettings();
    }

    private string BuildTooltip()
    {
        var tip = $"ZF翻译 v{AppConfig.CurrentVersion}\n划词:{_config.PopupHotkey.ToDisplayString()} 替换:{_config.ReplaceHotkey.ToDisplayString()}";
        return tip.Length <= 63 ? tip : $"ZF翻译 v{AppConfig.CurrentVersion}";
    }

    private ContextMenuStrip BuildTrayMenu()
    {
        var menu = new ContextMenuStrip();

        var openItem = new ToolStripMenuItem("⚙ 打开 ZF翻译 设置");
        openItem.Click += (_, _) => ShowSettings();
        menu.Items.Add(openItem);

        var ocrItem = new ToolStripMenuItem($"📷 截图 OCR 翻译 ({_config.OcrHotkey.ToDisplayString()})");
        ocrItem.Click += (_, _) => _ = HandleOcrTranslateAsync();
        menu.Items.Add(ocrItem);

        var engineMenu = new ToolStripMenuItem("✦ 翻译引擎模式");
        AddEngineOption(engineMenu, "三引擎并发竞速（推荐）", EngineMode.RaceAll);
        AddEngineOption(engineMenu, "仅 Google 双节点", EngineMode.GoogleOnly);
        AddEngineOption(engineMenu, "仅微软 Bing 直连", EngineMode.BingOnly);
        menu.Items.Add(engineMenu);

        var updateItem = new ToolStripMenuItem("🔄 检查更新 (GitHub)");
        updateItem.Click += (_, _) =>
        {
            ShowSettings();
            _ = CheckUpdateAsync(interactive: true);
        };
        menu.Items.Add(updateItem);

        var sponsorItem = new ToolStripMenuItem("✦ 赞助作者");
        sponsorItem.Click += (_, _) =>
        {
            ShowSettings();
            using var dlg = new SponsorForm(_appIcon);
            dlg.ShowDialog(_settingsForm);
        };
        menu.Items.Add(sponsorItem);

        var feedbackItem = new ToolStripMenuItem("💬 问题反馈 / 提建议 (GitHub)");
        feedbackItem.Click += (_, _) => SponsorForm.OpenUrl(SponsorForm.IssuesUrl);
        menu.Items.Add(feedbackItem);

        menu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("退出 ZF翻译");
        exitItem.Click += (_, _) => ExitApp();
        menu.Items.Add(exitItem);

        return menu;
    }

    private void AddEngineOption(ToolStripMenuItem parent, string label, EngineMode mode)
    {
        var item = new ToolStripMenuItem(label) { Checked = _config.Engine == mode };
        item.Click += (_, _) =>
        {
            _config.Engine = mode;
            _config.Save();
            foreach (ToolStripMenuItem sub in parent.DropDownItems)
                sub.Checked = sub == item;
        };
        parent.DropDownItems.Add(item);
    }

    private void OnSettingsUpdated()
    {
        RegisterAllHotkeys(showErrorBalloon: true);
        _trayIcon.Text = BuildTooltip();
        _popupForm.RefreshTheme();
    }

    private void OnThemeChanged()
    {
        _config.Save();
        _popupForm.RefreshTheme();
    }

    private async Task CheckUpdateAsync(bool interactive)
    {
        try
        {
            var result = await UpdateService.CheckForUpdateAsync(_appCts.Token);
            _cachedUpdateInfo = result;
            _settingsForm.SetUpdateStatusBadge(result);

            if (interactive)
            {
                _settingsForm.BeginInvoke(() =>
                {
                    using var dlg = new UpdateDialogForm(result, _appIcon, ExitApp);
                    dlg.ShowDialog(_settingsForm);
                });
            }
            else if (result.HasUpdate)
            {
                _trayIcon.ShowBalloonTip(
                    4000,
                    $"ZF翻译 发现新版本 v{result.LatestVersion}",
                    "点击托盘图标打开设置，即可一键原地自动升级！",
                    ToolTipIcon.Info);
            }
        }
        catch (Exception ex)
        {
            if (interactive)
            {
                _settingsForm.SetUpdateStatusBadge(null, $"检查更新失败：{ex.Message}");
            }
        }
    }

    private void RegisterAllHotkeys(bool showErrorBalloon)
    {
        Win32.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyIdPopup);
        Win32.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyIdReplace);
        Win32.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyIdOcr);

        bool ok1 = Win32.RegisterHotKey(
            _hotkeyWindow.Handle,
            HotkeyIdPopup,
            _config.PopupHotkey.Modifiers | Win32.MOD_NOREPEAT,
            _config.PopupHotkey.Key);

        bool ok2 = Win32.RegisterHotKey(
            _hotkeyWindow.Handle,
            HotkeyIdReplace,
            _config.ReplaceHotkey.Modifiers | Win32.MOD_NOREPEAT,
            _config.ReplaceHotkey.Key);

        bool ok3 = Win32.RegisterHotKey(
            _hotkeyWindow.Handle,
            HotkeyIdOcr,
            _config.OcrHotkey.Modifiers | Win32.MOD_NOREPEAT,
            _config.OcrHotkey.Key);

        if (showErrorBalloon && (!ok1 || !ok2 || !ok3))
        {
            var failed = new List<string>();
            if (!ok1) failed.Add($"划词 {_config.PopupHotkey.ToDisplayString()}");
            if (!ok2) failed.Add($"替换 {_config.ReplaceHotkey.ToDisplayString()}");
            if (!ok3) failed.Add($"截图OCR {_config.OcrHotkey.ToDisplayString()}");
            _trayIcon.ShowBalloonTip(
                3000,
                "ZF翻译 快捷键冲突",
                $"以下快捷键已被其他软件占用：{string.Join("、", failed)}。请在设置里修改。",
                ToolTipIcon.Warning);
        }
    }

    private void OnHotkeyPressed(int hotkeyId)
    {
        if (_isBusy) return;

        if (hotkeyId == HotkeyIdPopup)
            _ = HandlePopupTranslateAsync();
        else if (hotkeyId == HotkeyIdReplace)
            _ = HandleInPlaceReplaceAsync();
        else if (hotkeyId == HotkeyIdOcr)
            _ = HandleOcrTranslateAsync();
    }

    private async Task HandlePopupTranslateAsync()
    {
        _isBusy = true;
        _activeOpCts?.Cancel();
        _activeOpCts = new CancellationTokenSource();
        var ct = _activeOpCts.Token;

        var cursorPos = Cursor.Position;
        try
        {
            var (text, prevClip, _) = await ClipboardHelper.CaptureSelectionFastAsync(allowSelectAllFallback: false);
            uint seqAfterCopy = Win32.GetClipboardSequenceNumber();

            if (string.IsNullOrWhiteSpace(text))
            {
                _statusPill.ShowStatus("未检测到选中文字", cursorPos, AgTheme.Warning, 1100);
                return;
            }

            if (_config.RestoreClipboard && !_config.AutoCopyOnPopup)
            {
                ClipboardHelper.RestoreIfUnchanged(prevClip, seqAfterCopy);
            }

            await ShowAndTranslateInPopupAsync(cursorPos, text, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _popupForm.ShowError(ex.Message);
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task HandleOcrTranslateAsync()
    {
        _isBusy = true;
        _activeOpCts?.Cancel();
        _activeOpCts = new CancellationTokenSource();
        var ct = _activeOpCts.Token;

        try
        {
            _popupForm.HidePopup();
            await ClipboardHelper.WaitModifiersReleasedAsync(100);

            OcrCaptureResult? capture;
            using (var captureForm = new OcrCaptureForm())
            {
                var dr = captureForm.ShowDialog();
                capture = dr == DialogResult.OK ? captureForm.CaptureResult : null;
            }

            if (capture == null) return;

            using (capture.CroppedBitmap)
            {
                _statusPill.ShowStatus("✦ 正在 PP-OCRv5 高精度识字...", capture.ScreenAnchor, AgTheme.Accent);
                var recognized = await OcrService.RecognizeAsync(
                    capture.CroppedBitmap,
                    msg => _settingsForm.BeginInvoke(() => _statusPill.ShowStatus(msg, capture.ScreenAnchor, AgTheme.Accent)),
                    ct);
                _statusPill.Hide();

                if (string.IsNullOrWhiteSpace(recognized))
                {
                    _statusPill.ShowStatus("未在截图区域识别到文字", capture.ScreenAnchor, AgTheme.Warning, 1400);
                    return;
                }

                await ShowAndTranslateInPopupAsync(capture.ScreenAnchor, recognized, ct, preserveRawLayout: true);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _statusPill.ShowStatus($"OCR 失败：{ex.Message}", Cursor.Position, AgTheme.Error, 2400);
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task ShowAndTranslateInPopupAsync(Point anchor, string text, CancellationToken ct, bool preserveRawLayout = false)
    {
        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n', ' ', '\t');
        var displaySource = (!preserveRawLayout && _config.SmartJoinLines)
            ? TranslationService.CleanPdfLineBreaks(normalized)
            : normalized;
        var targetLang = TranslationService.ResolveTargetLanguage(displaySource, _config);
        _popupForm.ShowLoading(anchor, displaySource, targetLang);

        var result = await _translator.TranslateAsync(displaySource, _config, targetLang, ct, preserveRawLayout: true);
        _popupForm.ShowResult(result);

        if (_config.AutoCopyOnPopup && !string.IsNullOrEmpty(result.TranslatedText))
        {
            ClipboardHelper.SafeSetText(result.TranslatedText);
        }
    }

    private async Task HandleInPlaceReplaceAsync()
    {
        _isBusy = true;
        _activeOpCts?.Cancel();
        _activeOpCts = new CancellationTokenSource();
        var ct = _activeOpCts.Token;

        var anchor = Win32.GetCaretOrMouseScreenPoint();
        try
        {
            var (text, prevClip, _) = await ClipboardHelper.CaptureSelectionFastAsync(
                allowSelectAllFallback: _config.AutoSelectAllOnReplace);

            if (string.IsNullOrWhiteSpace(text))
            {
                _statusPill.ShowStatus("输入框为空或未选中文字", anchor, AgTheme.Warning, 1100);
                return;
            }

            _statusPill.ShowStatus("极光多引擎翻译替换中...", anchor, AgTheme.Accent);

            var result = await _translator.TranslateAsync(text, _config, explicitTargetLang: null, ct);

            await ClipboardHelper.PasteAndRestoreAsync(
                result.TranslatedText,
                prevClip,
                _config.RestoreClipboard);

            var speedText = result.FromCache
                ? "已替换 · 缓存 0ms"
                : $"已替换 · {result.EngineName} {result.ElapsedMs}ms";
            _statusPill.ShowStatus(speedText, anchor, AgTheme.Success, 1100);
        }
        catch (OperationCanceledException)
        {
            _statusPill.Hide();
        }
        catch (Exception ex)
        {
            _statusPill.ShowStatus($"× {ex.Message}", anchor, AgTheme.Error, 2200);
        }
        finally
        {
            _isBusy = false;
        }
    }

    private async Task RunRetranslateInPopupAsync(string sourceText, string targetLang)
    {
        _activeOpCts?.Cancel();
        _activeOpCts = new CancellationTokenSource();
        try
        {
            var result = await _translator.TranslateAsync(sourceText, _config, targetLang, _activeOpCts.Token, preserveRawLayout: true);
            _popupForm.ShowResult(result);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _popupForm.ShowError(ex.Message);
        }
    }

    public void ShowSettings()
    {
        if (!_settingsForm.Visible) _settingsForm.Show();
        if (_settingsForm.WindowState == FormWindowState.Minimized) _settingsForm.WindowState = FormWindowState.Normal;
        _settingsForm.Activate();
        _settingsForm.BringToFront();
    }

    private void StartSingleInstancePipeListener()
    {
        _ = Task.Run(async () =>
        {
            while (!_appCts.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync(_appCts.Token);
                    _settingsForm.BeginInvoke(ShowSettings);
                }
                catch (OperationCanceledException) { break; }
                catch { await Task.Delay(300); }
            }
        });
    }

    private void ExitApp()
    {
        _appCts.Cancel();
        Win32.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyIdPopup);
        Win32.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyIdReplace);
        Win32.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyIdOcr);
        _hotkeyWindow.DestroyHandle();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _popupForm.Dispose();
        _statusPill.Dispose();
        _settingsForm.Dispose();
        _speech.Dispose();
        _translator.Dispose();
        OcrService.DisposeEngine();
        _appIcon.Dispose();
        ExitThread();
    }

    private sealed class HotkeyMessageWindow : NativeWindow
    {
        public event Action<int>? HotkeyPressed;
        public HotkeyMessageWindow() => CreateHandle(new CreateParams());

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32.WM_HOTKEY)
            {
                HotkeyPressed?.Invoke(m.WParam.ToInt32());
                return;
            }
            base.WndProc(ref m);
        }
    }
}
