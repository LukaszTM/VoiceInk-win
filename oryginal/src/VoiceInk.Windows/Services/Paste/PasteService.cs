using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

/// <summary>
/// Delivers the final text into the focused application: clipboard paste (Ctrl+V / Ctrl+Shift+V in terminals),
/// direct Unicode typing, clipboard restore, smart punctuation / capitalization / trailing space, auto-send keys
/// and focus-safety checks. Must be called on the UI thread.
/// </summary>
public static class PasteService
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr proc, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr token, int cls, out int info, int len, out int ret);

    sealed record Target(IntPtr Hwnd, uint Pid, string Exe, string ClassName, bool Elevated);

    public static async Task PasteAsync(string text, ResolvedConfig cfg)
    {
        if (string.IsNullOrEmpty(text)) return;
        var s = PasteSettings.Current;
        var app = App.Instance?.Settings;
        bool restore = app?.RestoreClipboard ?? true;

        var target = Probe();
        string? block = BlockReason(target);

        // ---- text adjustments (need caret context -> UI Automation, best effort)
        if (block == null && (s.SmartPunctuation || s.AutoCapitalize))
        {
            var ctx = await TextContextReader.ReadAsync();
            if (s.AutoCapitalize)
                text = Capitalize(text, ctx?.Before);
            if (s.SmartPunctuation && ctx != null)
                text = SmartPunctuation.Adjusted(text, ctx.Value.Before, ctx.Value.After);
        }
        if (s.TrailingSpace && text.Length > 0 && !char.IsWhiteSpace(text[^1])) text += " ";

        if (block != null)
        {
            // never inject keystrokes into the wrong place: leave the text on the clipboard instead
            SetClipboard(text, false);
            App.Instance?.Notify("VoiceInk", Loc.F("Text copied to clipboard ({0}).", block));
            return;
        }

        await WaitForModifiersReleased();

        string method = s.Method == "auto" ? (cfg.PasteMethod == "typing" ? "typing" : "clipboard") : s.Method;
        if (method == "typing" && text.Length > s.MaxTypingChars) method = "clipboard";

        if (method == "typing")
        {
            if (!await TextPaster.TypeAsync(text, s.NewlineAsShiftEnter))
                App.Instance?.Notify("VoiceInk", Loc.T("Typing was blocked by the target window."));
        }
        else
        {
            bool terminal = s.CtrlShiftVInTerminals && IsTerminal(target, s);
            await PasteClipboardAsync(text, restore, terminal);
        }

        if (cfg.AutoSend != AutoSendKey.None)
        {
            await Task.Delay(Math.Max(50, s.AutoSendDelayMs));
            switch (cfg.AutoSend)
            {
                case AutoSendKey.Enter: TextPaster.Chord(TextPaster.VK_RETURN); break;
                case AutoSendKey.CtrlEnter: TextPaster.Chord(TextPaster.VK_RETURN, TextPaster.VK_CONTROL); break;
                case AutoSendKey.ShiftEnter: TextPaster.Chord(TextPaster.VK_RETURN, TextPaster.VK_SHIFT); break;
            }
        }
    }

    // ------------------------------------------------------------------ clipboard

    public static async Task PasteClipboardAsync(string text, bool restore, bool ctrlShift)
    {
        var s = PasteSettings.Current;
        DataObject? saved = restore ? Snapshot() : null;
        SetClipboard(text, s.ExcludeFromClipboardHistory);
        await Task.Delay(60);
        if (ctrlShift) TextPaster.CtrlShiftV(); else TextPaster.CtrlV();

        if (restore)
        {
            await Task.Delay(Math.Clamp(s.RestoreDelayMs, 100, 3000));
            try
            {
                // only restore if the user did not copy something else meanwhile
                if (Clipboard.ContainsText() && Clipboard.GetText() == text)
                {
                    if (saved != null && saved.GetFormats().Length > 0) Clipboard.SetDataObject(saved, true);
                    else Clipboard.Clear();
                }
            }
            catch { }
        }
    }

    static readonly string[] SaveFormats =
    {
        DataFormats.UnicodeText, DataFormats.Text, DataFormats.OemText, DataFormats.Html, DataFormats.Rtf, DataFormats.CommaSeparatedValue,
        DataFormats.FileDrop, DataFormats.Bitmap, "PNG", "FileName", "FileNameW",
    };

    static DataObject? Snapshot()
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var src = Clipboard.GetDataObject();
                var copy = new DataObject();
                if (src == null) return copy;
                foreach (var f in SaveFormats)
                {
                    try
                    {
                        if (!src.GetDataPresent(f, false)) continue;
                        var o = src.GetData(f, false);
                        if (o is MemoryStream ms) o = new MemoryStream(ms.ToArray());
                        if (o != null) copy.SetData(f, o);
                    }
                    catch { }
                }
                return copy;
            }
            catch { System.Threading.Thread.Sleep(30); }
        }
        return null;
    }

    static void SetClipboard(string text, bool excludeFromHistory)
    {
        for (int i = 0; i < 6; i++) // clipboard can be briefly locked by other apps
        {
            try
            {
                var d = new DataObject();
                d.SetText(text, TextDataFormat.UnicodeText);
                if (excludeFromHistory)
                {
                    d.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[] { 1, 0, 0, 0 }));
                    d.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[] { 0, 0, 0, 0 }));
                    d.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[] { 0, 0, 0, 0 }));
                }
                Clipboard.SetDataObject(d, true);
                return;
            }
            catch { System.Threading.Thread.Sleep(40); }
        }
        try { Clipboard.SetText(text); } catch { }
    }

    // ------------------------------------------------------------------ text helpers

    static string Capitalize(string text, string? before)
    {
        int i = 0;
        while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
        if (i >= text.Length || !char.IsLower(text[i])) return text;
        if (before != null && !SmartPunctuation.StartsSentence(before)) return text;
        return text[..i] + char.ToUpperInvariant(text[i]) + text[(i + 1)..];
    }

    // ------------------------------------------------------------------ focus safety

    static Target? Probe()
    {
        try
        {
            var h = GetForegroundWindow();
            if (h == IntPtr.Zero) return null;
            GetWindowThreadProcessId(h, out uint pid);
            var cls = new StringBuilder(128); GetClassName(h, cls, 128);
            string exe = ""; bool elevated = false;
            var ph = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if (ph != IntPtr.Zero)
            {
                try
                {
                    var sb = new StringBuilder(520); int n = sb.Capacity;
                    if (QueryFullProcessImageName(ph, 0, sb, ref n)) exe = Path.GetFileNameWithoutExtension(sb.ToString()).ToLowerInvariant();
                    if (OpenProcessToken(ph, 0x8, out var tok))
                    {
                        try { if (GetTokenInformation(tok, 20, out int el, 4, out _)) elevated = el != 0; }
                        finally { CloseHandle(tok); }
                    }
                }
                finally { CloseHandle(ph); }
            }
            return new Target(h, pid, exe, cls.ToString(), elevated);
        }
        catch { return null; }
    }

    static bool _selfElevated;
    static bool _selfChecked;
    static bool SelfElevated()
    {
        if (!_selfChecked)
        {
            _selfChecked = true;
            try { using var id = System.Security.Principal.WindowsIdentity.GetCurrent(); _selfElevated = new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); } catch { }
        }
        return _selfElevated;
    }

    static string? BlockReason(Target? t)
    {
        if (t == null) return Loc.T("no window has focus");
        if (t.ClassName is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return Loc.T("the desktop has focus");
        if (t.Elevated && !SelfElevated()) return Loc.T("the focused app runs as administrator");
        return null;
    }

    static bool IsTerminal(Target? t, PasteSettings s)
        => t != null && t.Exe.Length > 0 && s.TerminalApps.Exists(a => string.Equals(a, t.Exe, StringComparison.OrdinalIgnoreCase));

    /// <summary>Held Shift/Alt/Win (e.g. a push-to-talk combo) would turn Ctrl+V into something else.</summary>
    static async Task WaitForModifiersReleased()
    {
        int[] keys = { 0xA0, 0xA1, 0xA4, 0xA5, 0x5B, 0x5C };
        for (int i = 0; i < 25; i++)
        {
            bool any = false;
            foreach (var k in keys) if ((GetAsyncKeyState(k) & 0x8000) != 0) { any = true; break; }
            if (!any) return;
            await Task.Delay(30);
        }
    }
}
