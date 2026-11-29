using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace VoiceScr.Windows.Services;

/// <summary>Low-level keyboard injection (SendInput) used by PasteService. Kept as a thin compatibility wrapper for the old API.</summary>
public static class TextPaster
{
    [StructLayout(LayoutKind.Sequential)]
    struct INPUT { public uint type; public InputUnion u; }
    [StructLayout(LayoutKind.Explicit)]
    struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint n, INPUT[] inputs, int size);

    const uint KEYEVENTF_KEYUP = 0x0002, KEYEVENTF_UNICODE = 0x0004, KEYEVENTF_EXTENDEDKEY = 0x0001;
    public const ushort VK_CONTROL = 0x11, VK_SHIFT = 0x10, VK_RETURN = 0x0D, VK_V = 0x56;

    static INPUT Key(ushort vk, bool up) => new()
    {
        type = 1,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = (up ? KEYEVENTF_KEYUP : 0) } }
    };

    static INPUT Uni(char c, bool up) => new()
    {
        type = 1,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = 0, wScan = c, dwFlags = KEYEVENTF_UNICODE | (up ? KEYEVENTF_KEYUP : 0) } }
    };

    static bool Send(List<INPUT> l) => l.Count == 0 || SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf<INPUT>()) == l.Count;

    /// <summary>Press modifiers (in order), tap key, release modifiers (reverse).</summary>
    public static bool Chord(ushort key, params ushort[] modifiers)
    {
        var l = new List<INPUT>();
        foreach (var m in modifiers) l.Add(Key(m, false));
        l.Add(Key(key, false)); l.Add(Key(key, true));
        for (int i = modifiers.Length - 1; i >= 0; i--) l.Add(Key(modifiers[i], true));
        return Send(l);
    }

    public static bool CtrlV() => Chord(VK_V, VK_CONTROL);
    public static bool CtrlShiftV() => Chord(VK_V, VK_CONTROL, VK_SHIFT);

    /// <summary>Types text as Unicode key events. Newlines are sent as Shift+Enter or Enter.</summary>
    public static async Task<bool> TypeAsync(string text, bool newlineAsShiftEnter, int delayPerChunkMs = 2)
    {
        var batch = new List<INPUT>();
        bool ok = true;
        int count = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\r') continue;
            if (c == '\n')
            {
                if (newlineAsShiftEnter) { batch.Add(Key(VK_SHIFT, false)); }
                batch.Add(Key(VK_RETURN, false)); batch.Add(Key(VK_RETURN, true));
                if (newlineAsShiftEnter) { batch.Add(Key(VK_SHIFT, true)); }
            }
            else if (c == '\t') { batch.Add(Key(0x09, false)); batch.Add(Key(0x09, true)); }
            else { batch.Add(Uni(c, false)); batch.Add(Uni(c, true)); }
            if (++count >= 40) { ok &= Send(batch); batch.Clear(); count = 0; if (delayPerChunkMs > 0) await Task.Delay(delayPerChunkMs); }
        }
        ok &= Send(batch);
        return ok;
    }

    /// <summary>Legacy entry point (clipboard paste).</summary>
    public static Task PasteAsync(string text, bool restoreClipboard)
        => PasteService.PasteClipboardAsync(text, restoreClipboard, false);
}
