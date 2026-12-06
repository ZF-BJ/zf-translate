using FlashTranslate.Native;

namespace FlashTranslate.Services;

public sealed record ClipboardBackup(bool HasText, string? Text, uint SeqAfterOp);

public static class ClipboardHelper
{
    public static string? SafeGetText()
    {
        for (int i = 0; i < 6; i++)
        {
            try
            {
                if (Clipboard.ContainsText())
                    return Clipboard.GetText();
                return null;
            }
            catch
            {
                Thread.Sleep(12);
            }
        }
        return null;
    }

    public static bool SafeSetText(string text)
    {
        for (int i = 0; i < 6; i++)
        {
            try
            {
                Clipboard.SetText(text, TextDataFormat.UnicodeText);
                return true;
            }
            catch
            {
                Thread.Sleep(15);
            }
        }
        return false;
    }

    /// <summary>等待热键修饰键释放（最多 120ms），避免 Ctrl+C 变成 Ctrl+Alt+C</summary>
    public static async Task WaitModifiersReleasedAsync(int maxMs = 120)
    {
        int waited = 0;
        while (waited < maxMs)
        {
            bool anyDown = Win32.IsKeyDown(Win32.VK_MENU) ||
                           Win32.IsKeyDown(Win32.VK_CONTROL) ||
                           Win32.IsKeyDown(Win32.VK_SHIFT) ||
                           Win32.IsKeyDown(Win32.VK_LWIN) ||
                           Win32.IsKeyDown(Win32.VK_RWIN);
            if (!anyDown) break;
            await Task.Delay(12);
            waited += 12;
        }
        // 保险起见，若用户仍按住 Alt，强制抬起修饰键状态
        Win32.ReleaseModifierKeys();
        await Task.Delay(12);
    }

    /// <summary>
    /// 极速抓取选中文本（通过剪贴板序列号 10ms 轮询，通常 20~35ms 即拿到结果）。
    /// 当 allowSelectAllFallback=true 且当前没有选中文本时，自动发送 Ctrl+A 再 Ctrl+C 抓取整个输入框。
    /// </summary>
    public static async Task<(string? Text, string? PreviousClipboard, bool UsedSelectAll)> CaptureSelectionFastAsync(
        bool allowSelectAllFallback)
    {
        string? previousText = SafeGetText();
        await WaitModifiersReleasedAsync();

        var text = await SendCopyAndWaitAsync(timeoutMs: allowSelectAllFallback ? 140 : 240);
        if (!string.IsNullOrWhiteSpace(text))
        {
            return (text, previousText, false);
        }

        if (allowSelectAllFallback)
        {
            // 用户在输入框打完字直接按 Alt+T（未手动框选），自动全选当前输入框内容
            Win32.SendKeyCombo(Win32.VK_CONTROL, Win32.VK_A);
            await Task.Delay(35);
            text = await SendCopyAndWaitAsync(timeoutMs: 220);
            if (!string.IsNullOrWhiteSpace(text))
            {
                return (text, previousText, true);
            }
        }

        return (null, previousText, false);
    }

    private static async Task<string?> SendCopyAndWaitAsync(int timeoutMs)
    {
        uint seqBefore = Win32.GetClipboardSequenceNumber();
        Win32.SendKeyCombo(Win32.VK_CONTROL, Win32.VK_C);

        int elapsed = 0;
        while (elapsed < timeoutMs)
        {
            await Task.Delay(10);
            elapsed += 10;
            if (Win32.GetClipboardSequenceNumber() != seqBefore)
            {
                // 给目标程序极短缓冲完成剪贴板数据写入
                await Task.Delay(8);
                return SafeGetText();
            }
        }
        return null;
    }

    /// <summary>写入译文并发送 Ctrl+V 原地替换，随后静默恢复用户原本剪贴板</summary>
    public static async Task PasteAndRestoreAsync(string textToPaste, string? previousText, bool restoreClipboard)
    {
        if (!SafeSetText(textToPaste)) return;
        uint seqAfterSet = Win32.GetClipboardSequenceNumber();

        await Task.Delay(15);
        Win32.SendKeyCombo(Win32.VK_CONTROL, Win32.VK_V);

        if (restoreClipboard && previousText != null)
        {
            await Task.Delay(180);
            // 仅在剪贴板未被用户再次修改时才恢复
            if (Win32.GetClipboardSequenceNumber() == seqAfterSet)
            {
                SafeSetText(previousText);
            }
        }
    }

    public static void RestoreIfUnchanged(string? previousText, uint expectedSeq)
    {
        if (previousText == null) return;
        if (Win32.GetClipboardSequenceNumber() == expectedSeq)
        {
            SafeSetText(previousText);
        }
    }
}
