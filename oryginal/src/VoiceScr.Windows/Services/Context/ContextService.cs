using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

/// <summary>Gathers selected text, clipboard text and on-screen text (OCR) for AI enhancement. Never throws.</summary>
public static class ContextService
{
    const int MaxChars = 6000;

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public KI ki; public long pad; }
    [StructLayout(LayoutKind.Sequential)] struct KI { public ushort vk; public ushort scan; public uint flags; public uint time; public IntPtr extra; }

    public static async Task<DictationContext> CaptureAsync(ResolvedConfig cfg, WindowInfo win)
    {
        var ctx = new DictationContext { Window = win };
        try
        {
            var hwnd = GetForegroundWindow();
            // 1. selected text first (the Ctrl+C fallback touches the clipboard)
            if (cfg.UseSelectedTextContext)
                ctx.SelectedText = await Guarded(() => Task.Run(() => GetSelectedText(win)), 1500);
            // 2. clipboard
            if (cfg.UseClipboardContext)
                ctx.ClipboardText = await Guarded(() => RunSta(GetClipboardText), 800);
            // 3. screen OCR
            if (cfg.UseScreenContext)
                ctx.ScreenText = await Guarded(() => Task.Run(() => OcrWindow(hwnd)), 4000);
        }
        catch { }
        return ctx;
    }

    static async Task<string?> Guarded(Func<Task<string?>> f, int ms)
    {
        try
        {
            var t = f();
            var done = await Task.WhenAny(t, Task.Delay(ms));
            if (done != t) return null;
            var s = await t;
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim();
            return s.Length > MaxChars ? s[..MaxChars] : s;
        }
        catch { return null; }
    }

    static Task<string?> RunSta(Func<string?> f)
    {
        var tcs = new TaskCompletionSource<string?>();
        var th = new Thread(() => { try { tcs.TrySetResult(f()); } catch { tcs.TrySetResult(null); } });
        th.SetApartmentState(ApartmentState.STA);
        th.IsBackground = true;
        th.Start();
        return tcs.Task;
    }

    // ------------------------------------------------------------ clipboard

    static string? GetClipboardText()
    {
        for (int i = 0; i < 5; i++)
        {
            try { return System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : null; }
            catch { Thread.Sleep(30); }
        }
        return null;
    }

    // ------------------------------------------------------------ selected text

    static string? GetSelectedText(WindowInfo win)
    {
        try
        {
            var fe = AutomationElement.FocusedElement;
            if (fe != null && fe.TryGetCurrentPattern(TextPattern.Pattern, out var po))
            {
                var sel = ((TextPattern)po).GetSelection();
                var sb = new StringBuilder();
                foreach (var r in sel) { sb.Append(r.GetText(MaxChars)); if (sb.Length >= MaxChars) break; }
                var t = sb.ToString();
                if (!string.IsNullOrWhiteSpace(t)) return t;
            }
        }
        catch { }
        return CopyFallback().GetAwaiter().GetResult();
    }

    /// <summary>Simulate Ctrl+C, read the clipboard and restore its previous content.</summary>
    static Task<string?> CopyFallback() => RunSta(() =>
    {
        Dictionary<string, object>? backup = null;
        try
        {
            backup = Backup();
            uint seq = GetClipboardSequenceNumber();
            SendCtrlC();
            for (int i = 0; i < 12 && GetClipboardSequenceNumber() == seq; i++) Thread.Sleep(25);
            if (GetClipboardSequenceNumber() == seq) return null; // nothing was selected
            return GetClipboardText();
        }
        catch { return null; }
        finally { Restore(backup); }
    });

    static Dictionary<string, object>? Backup()
    {
        try
        {
            var d = System.Windows.Clipboard.GetDataObject();
            if (d == null) return new();
            var map = new Dictionary<string, object>();
            foreach (var f in d.GetFormats(false))
            {
                try
                {
                    var o = d.GetData(f, false);
                    if (o is string or MemoryStream or string[])
                    {
                        if (o is MemoryStream ms) o = ms.ToArray();
                        map[f] = o;
                    }
                }
                catch { }
            }
            return map;
        }
        catch { return null; }
    }

    static void Restore(Dictionary<string, object>? backup)
    {
        if (backup == null) return;
        for (int i = 0; i < 5; i++)
        {
            try
            {
                if (backup.Count == 0) { System.Windows.Clipboard.Clear(); return; }
                var d = new System.Windows.DataObject();
                foreach (var kv in backup)
                    d.SetData(kv.Key, kv.Value is byte[] b ? new MemoryStream(b) : kv.Value);
                System.Windows.Clipboard.SetDataObject(d, true);
                return;
            }
            catch { Thread.Sleep(30); }
        }
    }

    static void SendCtrlC()
    {
        const uint KEYUP = 2;
        INPUT Key(ushort vk, uint fl) => new() { type = 1, ki = new KI { vk = vk, flags = fl } };
        var inputs = new[] { Key(0x11, 0), Key(0x43, 0), Key(0x43, KEYUP), Key(0x11, KEYUP) };
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    // ------------------------------------------------------------ screen OCR

    static string? OcrWindow(IntPtr hwnd)
    {
        try
        {
            if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var r)) return null;
            int w = r.R - r.L, h = r.B - r.T;
            if (w < 20 || h < 20 || w > 8000 || h > 8000) return null;
            using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.L, r.T, 0, 0, new Size(w, h));
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            return RecognizePng(ms.ToArray());
        }
        catch { return null; }
    }

#if WINDOWS10_0_19041_0_OR_GREATER
    static string? RecognizePng(byte[] png)
    {
        try
        {
            var engine = global::Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null) return null;
            using var ras = new MemoryStream(png).AsRandomAccessStream();
            var dec = global::Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(ras).AsTask().GetAwaiter().GetResult();
            using var sb = dec.GetSoftwareBitmapAsync().AsTask().GetAwaiter().GetResult();
            var res = engine.RecognizeAsync(sb).AsTask().GetAwaiter().GetResult();
            return res.Text;
        }
        catch { return null; }
    }
#else
    // Requires TargetFramework net9.0-windows10.0.19041.0 (WinRT Windows.Media.Ocr).
    static string? RecognizePng(byte[] png) => null;
#endif
}
