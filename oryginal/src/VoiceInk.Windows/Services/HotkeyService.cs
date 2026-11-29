using VoiceInk.Windows.Core;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VoiceInk.Windows.Services;

/// <summary>
/// Global low-level input hub: keyboard hook (always) + mouse hook (on demand).
/// Still exposes the legacy single-key API (Vk/Hold/Pressed/Released/CaptureNextKey) used by the old settings window;
/// ShortcutService subscribes to <see cref="RawKey"/> / <see cref="RawMouse"/> for the real shortcut engine.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14;
    const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    const int WM_MBUTTONDOWN = 0x0207, WM_MBUTTONUP = 0x0208, WM_XBUTTONDOWN = 0x020B, WM_XBUTTONUP = 0x020C;
    const int LLKHF_INJECTED = 0x10, LLMHF_INJECTED = 0x01;

    delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? name);

    readonly HookProc _kbProc, _mouseProc;
    IntPtr _kbHook, _mouseHook;
    bool _down;
    int _vk;
    bool _hold;

    /// <summary>Raised when the legacy Vk/Hold properties are assigned (lets ShortcutService migrate them).</summary>
    public event Action? LegacyChanged;

    public int Vk { get => _vk; set { _vk = value; LegacyChanged?.Invoke(); } }
    public bool Hold { get => _hold; set { _hold = value; LegacyChanged?.Invoke(); } }
    public event Action? Pressed;   // legacy: start (hold) or toggle
    public event Action? Released;  // legacy: stop (hold mode only)

    /// <summary>(vk, isDown, injected) -> return true to swallow the key. Called inside the hook; keep it fast.</summary>
    public Func<int, bool, bool, bool>? RawKey;
    /// <summary>(button: 4=middle,5=X1,6=X2 (VK_* values), isDown, injected) -> true to swallow.</summary>
    public Func<int, bool, bool, bool>? RawMouse;

    Action<int>? _capture;

    public HotkeyService(int vk, bool hold)
    {
        _vk = vk; _hold = hold;
        _kbProc = KbCallback;
        _mouseProc = MouseCallback;
        using var p = Process.GetCurrentProcess();
        using var m = p.MainModule!;
        _kbHook = SetWindowsHookEx(WH_KEYBOARD_LL, _kbProc, GetModuleHandle(m.ModuleName), 0);
    }

    /// <summary>Silently sets the legacy key without raising LegacyChanged.</summary>
    public void SetLegacySilently(int vk, bool hold) { _vk = vk; _hold = hold; }

    public void SetMouseHookEnabled(bool on)
    {
        if (on && _mouseHook == IntPtr.Zero)
        {
            using var p = Process.GetCurrentProcess();
            using var m = p.MainModule!;
            _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, GetModuleHandle(m.ModuleName), 0);
        }
        else if (!on && _mouseHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
    }

    /// <summary>Next key press is reported to the callback instead of triggering dictation.</summary>
    public void CaptureNextKey(Action<int> onKey) => _capture = onKey;

    IntPtr KbCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                int vk = Marshal.ReadInt32(lParam);
                int flags = Marshal.ReadInt32(lParam, 8);
                int msg = (int)wParam;
                bool isDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
                bool isUp = msg == WM_KEYUP || msg == WM_SYSKEYUP;
                bool injected = (flags & LLKHF_INJECTED) != 0;

                if (_capture != null && isDown && !injected)
                {
                    var cb = _capture; _capture = null;
                    cb(vk);
                    return (IntPtr)1; // swallow the captured key
                }

                var raw = RawKey;
                if (raw != null && (isDown || isUp) && raw(vk, isDown, injected)) return (IntPtr)1;

                if (_vk != 0 && vk == _vk && !injected)
                {
                    if (isDown && !_down) { _down = true; Pressed?.Invoke(); }
                    else if (isUp) { _down = false; if (_hold) Released?.Invoke(); }
                }
            }
            catch { }
        }
        return CallNextHookEx(_kbHook, nCode, wParam, lParam);
    }

    IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                int msg = (int)wParam;
                int button = 0; bool down = false;
                switch (msg)
                {
                    case WM_MBUTTONDOWN: button = 4; down = true; break;
                    case WM_MBUTTONUP: button = 4; break;
                    case WM_XBUTTONDOWN:
                    case WM_XBUTTONUP:
                        {
                            int data = Marshal.ReadInt32(lParam, 8);
                            int which = (data >> 16) & 0xFFFF;
                            button = which == 1 ? 5 : which == 2 ? 6 : 0;
                            down = msg == WM_XBUTTONDOWN;
                            break;
                        }
                }
                if (button != 0)
                {
                    int flags = Marshal.ReadInt32(lParam, 12);
                    var raw = RawMouse;
                    if (raw != null && raw(button, down, (flags & LLMHF_INJECTED) != 0)) return (IntPtr)1;
                }
            }
            catch { }
        }
        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    public static string KeyName(int vk) => vk switch
    {
        0xA0 => Loc.T("Left Shift"), 0xA1 => Loc.T("Right Shift"), 0xA2 => Loc.T("Left Ctrl"), 0xA3 => Loc.T("Right Ctrl"),
        0xA4 => Loc.T("Left Alt"), 0xA5 => Loc.T("Right Alt"), 0x5B => Loc.T("Left Win"), 0x5C => Loc.T("Right Win"),
        0x14 => "Caps Lock", 0x13 => "Pause", 0x91 => "Scroll Lock",
        _ => ((System.Windows.Forms.Keys)vk).ToString()
    };

    public void Dispose()
    {
        if (_kbHook != IntPtr.Zero) { UnhookWindowsHookEx(_kbHook); _kbHook = IntPtr.Zero; }
        SetMouseHookEnabled(false);
    }
}
