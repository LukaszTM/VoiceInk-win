using VoiceScr.Windows.Core;
using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace VoiceScr.Windows.Services;

public enum ShortcutKind { Key = 0, ModifierOnly = 1, Mouse = 2 }

[Flags]
public enum ShortcutMods { None = 0, Ctrl = 1, Alt = 2, Shift = 4, Win = 8 }

/// <summary>Hybrid is shown to the user as "Tap or hold".</summary>
public enum RecordingMode { Toggle = 0, PushToTalk = 1, Hybrid = 2 }

/// <summary>A user-configurable trigger: key combo, modifier-only key(s) or mouse button (+ modifiers).</summary>
public sealed class Shortcut : IEquatable<Shortcut>
{
    public ShortcutKind Kind { get; set; }
    /// <summary>Key: main virtual key. ModifierOnly: the specific modifier key (e.g. Right Ctrl 0xA3). Mouse: 4=middle, 5=X1, 6=X2.</summary>
    public int Vk { get; set; }
    /// <summary>Key/Mouse: required (generic) modifiers. ModifierOnly: the additional modifiers besides <see cref="Vk"/>.</summary>
    public int Modifiers { get; set; }

    [JsonIgnore] public ShortcutMods Mods => (ShortcutMods)Modifiers;

    public Shortcut() { }
    public Shortcut(ShortcutKind kind, int vk, ShortcutMods mods = ShortcutMods.None) { Kind = kind; Vk = vk; Modifiers = (int)mods; }

    public static bool IsModifierVk(int vk) => vk is >= 0xA0 and <= 0xA5 or 0x5B or 0x5C or 0x10 or 0x11 or 0x12;

    public static int NormalizeModifierVk(int vk) => vk switch { 0x10 => 0xA0, 0x11 => 0xA2, 0x12 => 0xA4, _ => vk };

    public static ShortcutMods GenericOf(int vk) => vk switch
    {
        0xA0 or 0xA1 or 0x10 => ShortcutMods.Shift,
        0xA2 or 0xA3 or 0x11 => ShortcutMods.Ctrl,
        0xA4 or 0xA5 or 0x12 => ShortcutMods.Alt,
        0x5B or 0x5C => ShortcutMods.Win,
        _ => ShortcutMods.None
    };

    public static bool IsFunctionKey(int vk) => vk is >= 0x70 and <= 0x87;

    /// <summary>All generic modifiers this shortcut involves (for overlap detection).</summary>
    [JsonIgnore]
    public ShortcutMods AllMods => Kind == ShortcutKind.ModifierOnly ? Mods | GenericOf(Vk) : Mods;

    [JsonIgnore]
    public string DisplayString
    {
        get
        {
            var parts = new List<string>();
            if (Kind == ShortcutKind.ModifierOnly)
            {
                if (Mods.HasFlag(ShortcutMods.Ctrl) && GenericOf(Vk) != ShortcutMods.Ctrl) parts.Add("Ctrl");
                if (Mods.HasFlag(ShortcutMods.Alt) && GenericOf(Vk) != ShortcutMods.Alt) parts.Add("Alt");
                if (Mods.HasFlag(ShortcutMods.Shift) && GenericOf(Vk) != ShortcutMods.Shift) parts.Add("Shift");
                if (Mods.HasFlag(ShortcutMods.Win) && GenericOf(Vk) != ShortcutMods.Win) parts.Add("Win");
                parts.Add(HotkeyService.KeyName(Vk));
                return string.Join(" + ", parts);
            }
            if (Mods.HasFlag(ShortcutMods.Ctrl)) parts.Add("Ctrl");
            if (Mods.HasFlag(ShortcutMods.Alt)) parts.Add("Alt");
            if (Mods.HasFlag(ShortcutMods.Shift)) parts.Add("Shift");
            if (Mods.HasFlag(ShortcutMods.Win)) parts.Add("Win");
            parts.Add(Kind == ShortcutKind.Mouse ? MouseName(Vk) : KeyDisplay(Vk));
            return string.Join(" + ", parts);
        }
    }

    public static string MouseName(int b) => b switch { 4 => Loc.T("Middle Mouse"), 5 => Loc.T("Mouse Back (X1)"), 6 => Loc.T("Mouse Forward (X2)"), _ => Loc.T("Mouse ") + b };

    static string KeyDisplay(int vk) => vk switch
    {
        0x1B => "Esc", 0x20 => Loc.T("Space"), 0x0D => "Enter", 0x09 => "Tab", 0x08 => "Backspace", 0x2E => "Delete",
        0x2D => "Insert", 0x24 => "Home", 0x23 => "End", 0x21 => "Page Up", 0x22 => "Page Down",
        0x25 => Loc.T("Left"), 0x26 => Loc.T("Up"), 0x27 => Loc.T("Right"), 0x28 => Loc.T("Down"),
        0xBA => ";", 0xBB => "=", 0xBC => ",", 0xBD => "-", 0xBE => ".", 0xBF => "/", 0xC0 => "`",
        0xDB => "[", 0xDC => "\\", 0xDD => "]", 0xDE => "'",
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x60 and <= 0x69 => Loc.T("Num ") + (vk - 0x60),
        _ => HotkeyService.KeyName(vk)
    };

    public bool Equals(Shortcut? o) => o != null && o.Kind == Kind && o.Vk == Vk && o.Modifiers == Modifiers;
    public override bool Equals(object? obj) => Equals(obj as Shortcut);
    public override int GetHashCode() => HashCode.Combine(Kind, Vk, Modifiers);
    public override string ToString() => DisplayString;
}

public enum ShortcutAction
{
    Primary, Secondary, Cancel, PasteLast, RetryLast,
    Mode1, Mode2, Mode3, Mode4, Mode5, Mode6, Mode7, Mode8, Mode9, Mode10
}

public static class ShortcutActions
{
    public static string DisplayName(ShortcutAction a) => a switch
    {
        ShortcutAction.Primary => Loc.T("Primary recording shortcut"),
        ShortcutAction.Secondary => Loc.T("Secondary recording shortcut"),
        ShortcutAction.Cancel => Loc.T("Cancel recording"),
        ShortcutAction.PasteLast => Loc.T("Paste last transcription"),
        ShortcutAction.RetryLast => Loc.T("Retry last transcription"),
        _ => Loc.F("Switch to mode {0}", (int)a - (int)ShortcutAction.Mode1 + 1)
    };

    public static bool IsRecording(ShortcutAction a) => a is ShortcutAction.Primary or ShortcutAction.Secondary;
    public static bool IsMode(ShortcutAction a) => a >= ShortcutAction.Mode1;
    public static int ModeIndex(ShortcutAction a) => (int)a - (int)ShortcutAction.Mode1;
}

public sealed class ShortcutBinding
{
    public ShortcutAction Action { get; set; }
    public Shortcut? Shortcut { get; set; }
    public RecordingMode Mode { get; set; } = RecordingMode.PushToTalk;
}

/// <summary>Persisted to %APPDATA%\VoiceScr\shortcuts.json.</summary>
public sealed class ShortcutSettings
{
    public List<ShortcutBinding> Bindings { get; set; } = new();
    /// <summary>Tap-or-hold mode: a press shorter than this is a tap (toggle), longer is push-to-talk.</summary>
    public int HybridThresholdMs { get; set; } = 350;
    public bool Migrated { get; set; }
    /// <summary>Set once the main shortcut has been switched to tap-or-hold (see ShortcutService.EnsureDefaults).</summary>
    public bool TapOrHoldApplied { get; set; }
}

public enum ShortcutError { None, PlainKeyNeedsModifier, ShiftNeedsMoreModifiers, ReservedBySystem, AlreadyUsed, UnsupportedMouse }

public static class ShortcutValidator
{
    static readonly (ShortcutMods m, int vk)[] Reserved =
    {
        (ShortcutMods.Alt, 0x73), (ShortcutMods.Alt, 0x09), (ShortcutMods.Alt, 0x1B),           // Alt+F4, Alt+Tab, Alt+Esc
        (ShortcutMods.Ctrl | ShortcutMods.Alt, 0x2E), (ShortcutMods.Ctrl | ShortcutMods.Shift, 0x1B), // Ctrl+Alt+Del, Ctrl+Shift+Esc
        (ShortcutMods.Win, 0x4C), (ShortcutMods.Win, 0x44), (ShortcutMods.Win, 0x52), (ShortcutMods.Win, 0x45), // Win+L/D/R/E
        (ShortcutMods.Win, 0x09), (ShortcutMods.Ctrl, 0x1B),
    };

    public static ShortcutError Validate(Shortcut s, ShortcutAction action, IEnumerable<ShortcutBinding> others, out string? conflictWith)
    {
        conflictWith = null;
        var e = InputShape(s, action);
        if (e != ShortcutError.None) return e;
        if (s.Kind == ShortcutKind.Key)
            foreach (var (m, vk) in Reserved) if (s.Vk == vk && s.Mods == m) return ShortcutError.ReservedBySystem;
        foreach (var b in others)
        {
            if (b.Action == action || b.Shortcut == null) continue;
            if (Conflicts(s, b.Shortcut)) { conflictWith = ShortcutActions.DisplayName(b.Action); return ShortcutError.AlreadyUsed; }
        }
        return ShortcutError.None;
    }

    static ShortcutError InputShape(Shortcut s, ShortcutAction action)
    {
        switch (s.Kind)
        {
            case ShortcutKind.ModifierOnly:
                return Shortcut.IsModifierVk(s.Vk) ? ShortcutError.None : ShortcutError.PlainKeyNeedsModifier;
            case ShortcutKind.Mouse:
                return s.Vk is 4 or 5 or 6 ? ShortcutError.None : ShortcutError.UnsupportedMouse;
            default:
                if (action == ShortcutAction.Cancel && s.Vk == 0x1B && s.Mods == ShortcutMods.None) return ShortcutError.None;
                if (Shortcut.IsFunctionKey(s.Vk)) return ShortcutError.None;
                if (s.Mods == ShortcutMods.None) return ShortcutError.PlainKeyNeedsModifier;
                if (s.Mods == ShortcutMods.Shift && (s.Vk is >= 0x30 and <= 0x5A or >= 0xBA and <= 0xDF or 0x20))
                    return ShortcutError.ShiftNeedsMoreModifiers;
                return ShortcutError.None;
        }
    }

    public static bool Conflicts(Shortcut a, Shortcut b)
    {
        if (a.Equals(b)) return true;
        // modifier-only vs. key combos: modifier-only fires while its modifiers are held, which every combo containing them does
        if (a.Kind == ShortcutKind.ModifierOnly && b.Kind != ShortcutKind.ModifierOnly) return Overlaps(a, b);
        if (b.Kind == ShortcutKind.ModifierOnly && a.Kind != ShortcutKind.ModifierOnly) return Overlaps(b, a);
        return false;
    }

    static bool Overlaps(Shortcut modOnly, Shortcut other)
        => other.Kind != ShortcutKind.ModifierOnly && (other.Mods & modOnly.AllMods) == modOnly.AllMods;

    public static string Describe(ShortcutError e, string? with) => e switch
    {
        ShortcutError.PlainKeyNeedsModifier => Loc.T("Add a modifier (Ctrl, Alt, Shift, Win) or use a function key."),
        ShortcutError.ShiftNeedsMoreModifiers => Loc.T("Shift + a typing key is used for typing. Add Ctrl, Alt or Win."),
        ShortcutError.ReservedBySystem => Loc.T("That combination is reserved by Windows."),
        ShortcutError.AlreadyUsed => Loc.F("Already used by: {0}", with),
        ShortcutError.UnsupportedMouse => Loc.T("Only the middle button and side buttons (X1/X2) can be used."),
        _ => ""
    };
}
