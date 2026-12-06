using System.Diagnostics;
using System.Runtime.InteropServices;
using FlashTranslate.Config;
using FlashTranslate.Native;

namespace FlashTranslate.Services;

/// <summary>
/// 统一全局热键管理器：
/// - 支持「` + 字母」自定义前导热键（通过极轻 WH_KEYBOARD_LL 钩子实现，全网零冲突，且完全不影响正常单独敲 ` 或 Shift+~！）
/// - 同时 100% 兼容传统系统修饰键（Alt / Ctrl / Shift + 字母，通过原生 RegisterHotKey 注册）
/// </summary>
public sealed class GlobalHotkeyManager : IDisposable
{
    private readonly HotkeyMessageWindow _msgWindow;
    private readonly Dictionary<uint, int> _tildeBindings = new(); // vk -> hotkeyId
    private readonly Dictionary<int, (uint Mods, uint Key)> _win32Registered = new();

    private IntPtr _kbHook = IntPtr.Zero;
    private Win32.LowLevelKeyboardProc? _kbProc;

    private bool _tildeHeld;
    private bool _tildeConsumed;
    private bool _suspendHook;

    public event Action<int>? HotkeyPressed;

    /// <summary>在用户正在录制快捷键时临时挂起钩子，避免拦截录制输入</summary>
    public bool SuspendBacktickHook
    {
        get => _suspendHook;
        set
        {
            _suspendHook = value;
            if (value) { _tildeHeld = false; _tildeConsumed = false; }
        }
    }

    public GlobalHotkeyManager()
    {
        _msgWindow = new HotkeyMessageWindow();
        _msgWindow.HotkeyPressed += id => HotkeyPressed?.Invoke(id);
    }

    public List<string> RegisterAll(params (int Id, string Label, HotkeySetting Setting)[] bindings)
    {
        UnregisterAll();
        var failed = new List<string>();
        bool needTildeHook = false;

        foreach (var (id, label, setting) in bindings)
        {
            if ((setting.Modifiers & Win32.MOD_TILDE) != 0)
            {
                _tildeBindings[setting.Key] = id;
                needTildeHook = true;
            }
            else
            {
                uint winMods = (setting.Modifiers & 0x000F) | Win32.MOD_NOREPEAT;
                bool ok = Win32.RegisterHotKey(_msgWindow.Handle, id, winMods, setting.Key);
                if (ok)
                    _win32Registered[id] = (setting.Modifiers & 0x000F, setting.Key);
                else
                    failed.Add($"{label} {setting.ToDisplayString()}");
            }
        }

        if (needTildeHook)
            InstallKeyboardHook();
        else
            UninstallKeyboardHook();

        return failed;
    }

    /// <summary>
    /// 实时检测单个快捷键是否与系统保留键或其他正在运行的软件冲突（返回 null 表示无冲突）
    /// </summary>
    public string? ProbeExternalConflict(HotkeySetting setting, int currentId)
    {
        uint mods = setting.Modifiers & ~Win32.MOD_NOREPEAT;
        var key = (Keys)setting.Key;

        // 1. Block dangerous system-reserved combinations
        if (mods == Win32.MOD_CONTROL && key is Keys.C or Keys.V or Keys.X or Keys.A or Keys.Z or Keys.Y)
            return $"「{setting.ToDisplayString()}」是系统常用编辑键，请更换";
        if (mods == Win32.MOD_ALT && key is Keys.F4 or Keys.Tab or Keys.Escape or Keys.Space)
            return $"「{setting.ToDisplayString()}」是 Windows 系统保留键，请更换";

        // 2. Backtick (`) combos use our dedicated hook and never collide with Win32 RegisterHotKey apps
        if ((mods & Win32.MOD_TILDE) != 0)
            return null;

        // 3. If already registered by THIS app under currentId, it's owned by us (no conflict)
        if (_win32Registered.TryGetValue(currentId, out var owned) && owned.Mods == (mods & 0x000F) && owned.Key == setting.Key)
            return null;

        // 4. Probe with a temporary RegisterHotKey id (9999)
        const int probeId = 9999;
        uint winMods = (mods & 0x000F) | Win32.MOD_NOREPEAT;
        bool ok = Win32.RegisterHotKey(_msgWindow.Handle, probeId, winMods, setting.Key);
        if (ok)
        {
            Win32.UnregisterHotKey(_msgWindow.Handle, probeId);
            return null;
        }

        return $"「{setting.ToDisplayString()}」已被其他软件占用，请更换";
    }

    public void UnregisterAll()
    {
        foreach (var id in _win32Registered.Keys)
            Win32.UnregisterHotKey(_msgWindow.Handle, id);
        _win32Registered.Clear();
        _tildeBindings.Clear();
        _tildeHeld = false;
        _tildeConsumed = false;
    }

    private void InstallKeyboardHook()
    {
        if (_kbHook != IntPtr.Zero) return;
        _kbProc = KeyboardHookCallback;
        using var proc = Process.GetCurrentProcess();
        using var mod = proc.MainModule;
        _kbHook = Win32.SetWindowsHookEx(
            Win32.WH_KEYBOARD_LL,
            _kbProc,
            Win32.GetModuleHandle(mod?.ModuleName),
            0);
    }

    private void UninstallKeyboardHook()
    {
        if (_kbHook != IntPtr.Zero)
        {
            Win32.UnhookWindowsHookEx(_kbHook);
            _kbHook = IntPtr.Zero;
            _kbProc = null;
        }
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !_suspendHook && _tildeBindings.Count > 0)
        {
            var info = Marshal.PtrToStructure<Win32.KBDLLHOOKSTRUCT>(lParam);

            // Ignore our own re-injected keystrokes to prevent recursion
            if (info.dwExtraInfo == Win32.SelfInjectedExtraInfo)
                return Win32.CallNextHookEx(_kbHook, nCode, wParam, lParam);

            int msg = wParam.ToInt32();
            bool isDown = msg == Win32.WM_KEYDOWN || msg == Win32.WM_SYSKEYDOWN;
            bool isUp = msg == Win32.WM_KEYUP || msg == Win32.WM_SYSKEYUP;

            if (info.vkCode == Win32.VK_OEM_3)
            {
                bool otherModDown = Win32.IsKeyDown(Win32.VK_SHIFT) ||
                                    Win32.IsKeyDown(Win32.VK_CONTROL) ||
                                    Win32.IsKeyDown(Win32.VK_MENU) ||
                                    Win32.IsKeyDown(Win32.VK_LWIN) ||
                                    Win32.IsKeyDown(Win32.VK_RWIN);

                if (isDown)
                {
                    if (otherModDown && !_tildeHeld)
                    {
                        // Let Shift+~ or Ctrl+` pass through untouched!
                        return Win32.CallNextHookEx(_kbHook, nCode, wParam, lParam);
                    }

                    if (!_tildeHeld)
                    {
                        _tildeHeld = true;
                        _tildeConsumed = false;
                    }
                    // Swallow initial ` down and auto-repeats while waiting for combo key
                    return (IntPtr)1;
                }

                if (isUp && _tildeHeld)
                {
                    bool wasConsumed = _tildeConsumed;
                    _tildeHeld = false;
                    _tildeConsumed = false;

                    if (!wasConsumed)
                    {
                        // User tapped ` alone (e.g. typing markdown backtick) -> emit cleanly!
                        Win32.SendTaggedKeyPress(Win32.VK_OEM_3);
                    }
                    return (IntPtr)1;
                }
            }
            else if (_tildeHeld && isDown)
            {
                if (_tildeBindings.TryGetValue(info.vkCode, out int hotkeyId))
                {
                    _tildeConsumed = true;
                    // Dispatch asynchronously off the LL hook thread so Windows hook never stalls
                    var idToFire = hotkeyId;
                    Task.Run(() => HotkeyPressed?.Invoke(idToFire));
                    return (IntPtr)1; // Swallow the combo letter so it isn't typed!
                }
                else
                {
                    // Unbound key pressed while holding `: flush the literal ` first so fast typing works naturally
                    if (!_tildeConsumed)
                    {
                        _tildeConsumed = true;
                        Win32.SendTaggedKeyPress(Win32.VK_OEM_3);
                    }
                }
            }
        }

        return Win32.CallNextHookEx(_kbHook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        UnregisterAll();
        UninstallKeyboardHook();
        _msgWindow.DestroyHandle();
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
