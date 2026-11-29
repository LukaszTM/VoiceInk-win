using System;
using System.Collections.Generic;
using System.Globalization;

namespace VoiceScr.Windows.Core;

/// <summary>
/// UI localization. English source strings are the keys: <c>Loc.T("Save")</c> returns the Polish text when the UI language is Polish,
/// otherwise the key itself (so a missing translation just shows English).
/// Each file registers its own translations with a module initializer:
/// <code>[System.Runtime.CompilerServices.ModuleInitializer] internal static void Init() => Loc.Add(new() { ["Save"] = "Zapisz" });</code>
/// </summary>
public static class Loc
{
    static readonly Dictionary<string, string> Pl = new();
    static bool? _pl;

    /// <summary>True when the UI is Polish. UiLanguage: "auto" (follow Windows), "pl" or "en". Changing it needs a restart.</summary>
    public static bool IsPolish
    {
        get
        {
            if (_pl.HasValue) return _pl.Value;
            string pref = "auto";
            try { pref = AppSettings.Load().UiLanguage; } catch { }
            _pl = pref == "pl" || (pref != "en" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl");
            return _pl.Value;
        }
    }

    public static void Add(Dictionary<string, string> entries)
    {
        lock (Pl) foreach (var kv in entries) Pl[kv.Key] = kv.Value;
    }

    /// <summary>Translate a UI string.</summary>
    public static string T(string english)
    {
        if (!IsPolish || string.IsNullOrEmpty(english)) return english;
        lock (Pl) return Pl.TryGetValue(english, out var v) ? v : english;
    }

    /// <summary>Translate a format string, then string.Format it. Keep the same {0} placeholders in the Polish text.</summary>
    public static string F(string englishFormat, params object?[] args)
    {
        try { return string.Format(T(englishFormat), args); }
        catch (FormatException) { return string.Format(englishFormat, args); }
    }
}
