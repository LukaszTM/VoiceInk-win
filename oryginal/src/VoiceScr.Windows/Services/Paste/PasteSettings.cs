using System.Collections.Generic;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

/// <summary>Persisted to %APPDATA%\VoiceScr\paste.json. (Restore-clipboard stays in AppSettings.RestoreClipboard.)</summary>
public sealed class PasteSettings
{
    /// <summary>auto (use the mode's setting) | clipboard | typing</summary>
    public string Method { get; set; } = "auto";
    public bool CtrlShiftVInTerminals { get; set; } = true;
    public List<string> TerminalApps { get; set; } = new()
    {
        "windowsterminal", "wt", "cmd", "conhost", "openconsole", "powershell", "pwsh", "wezterm-gui", "alacritty",
        "mintty", "putty", "kitty", "tabby", "hyper", "termius", "ubuntu", "wsl", "wslhost",
    };
    public int RestoreDelayMs { get; set; } = 400;
    public bool SmartPunctuation { get; set; } = false;
    public bool AutoCapitalize { get; set; } = false;
    public bool TrailingSpace { get; set; } = false;
    /// <summary>When typing: send newlines as Shift+Enter (avoids sending chat messages mid-text).</summary>
    public bool NewlineAsShiftEnter { get; set; } = true;
    public int AutoSendDelayMs { get; set; } = 150;
    public bool ExcludeFromClipboardHistory { get; set; } = true;
    /// <summary>Above this length typing falls back to clipboard paste (typing long text is slow).</summary>
    public int MaxTypingChars { get; set; } = 4000;

    static PasteSettings? _cur;
    public static PasteSettings Current => _cur ??= JsonStore.Load<PasteSettings>("paste");
    public void Save() { try { JsonStore.Save("paste", this); } catch { } }
}
