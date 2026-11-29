using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

/// <summary>Settings owned by the Data module (stored in data-settings.json).</summary>
public class DataSettings
{
    public string Theme { get; set; } = "system"; // system | light | dark
    public bool StartMinimized { get; set; }
    public bool OnboardingDone { get; set; }

    // Dictionary
    public bool PhoneticMatching { get; set; } = true;
    public bool ParagraphFormatting { get; set; }
    public bool AutoLearn { get; set; } = true;
    public List<string> FillerWords { get; set; } = new(FillerWordManager.DefaultFillerWords);
    public string VocabularySort { get; set; } = "wordAsc";
    public string ReplacementSort { get; set; } = "originalAsc";
    public bool MigratedLegacyDictionary { get; set; }

    // History / cleanup
    public bool SaveAudio { get; set; } = true;
    public int TranscriptRetentionDays { get; set; }   // 0 = keep forever
    public int AudioRetentionDays { get; set; }        // 0 = keep forever
    public int MaxHistoryEntries { get; set; } = 5000;

    // Audio import
    public bool ImportEnhance { get; set; }
    public bool ImportSaveHistory { get; set; } = true;

    static DataSettings? _current;
    [JsonIgnore] public static DataSettings Current => _current ??= JsonStore.Load<DataSettings>("data-settings");
    public static void Save() { if (_current != null) { try { JsonStore.Save("data-settings", _current); } catch (Exception ex) { DataLog.Write("DataSettings.Save: " + ex.Message); } } }
    public static void Reload() => _current = null;
}

/// <summary>Port of FillerWordManager defaults.</summary>
public static class FillerWordManager
{
    public static readonly string[] DefaultFillerWords =
        { "uh", "um", "uhm", "umm", "uhh", "uhhh", "hmm", "hm", "mmm", "mm", "mh", "ehh" };

    public static IReadOnlyList<string> Words => DataSettings.Current.FillerWords;

    public static bool Add(string word)
    {
        var n = (word ?? "").Trim().ToLowerInvariant();
        if (n.Length == 0) return false;
        var l = DataSettings.Current.FillerWords;
        if (l.Exists(w => w.Equals(n, StringComparison.OrdinalIgnoreCase))) return false;
        l.Add(n); DataSettings.Save(); return true;
    }

    public static void Remove(string word)
    {
        DataSettings.Current.FillerWords.RemoveAll(w => w.Equals(word, StringComparison.OrdinalIgnoreCase));
        DataSettings.Save();
    }

    public static void Reset() { DataSettings.Current.FillerWords = new(DefaultFillerWords); DataSettings.Save(); }
    public static void RemoveWord(string word) => Remove(word);
    public static void ResetToDefaults() => Reset();
}

public static class DataLog
{
    public static string Dir => Path.Combine(AppSettings.Dir, "logs");
    public static string FilePath => Path.Combine(Dir, "voicescr.log");
    static readonly object Gate = new();

    public static void Write(string msg)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Dir);
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > 2_000_000) File.Move(FilePath, FilePath + ".old", true);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}{Environment.NewLine}");
            }
        }
        catch { }
    }

    public static string ReadTail(int lines = 200)
    {
        try
        {
            if (!File.Exists(FilePath)) return "";
            var all = File.ReadAllLines(FilePath);
            return string.Join(Environment.NewLine, all.Length > lines ? all[^lines..] : all);
        }
        catch { return ""; }
    }
}

/// <summary>Launch-at-login via HKCU Run key.</summary>
public static class StartupService
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "VoiceScr";
    const string OldValueName = "VoiceInk";

    public static bool IsEnabled
    {
        get
        {
            try { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(ValueName) != null; }
            catch { return false; }
        }
    }

    /// <summary>Moves the autostart entry written under the app's previous name (VoiceInk) to the current one.</summary>
    public static void MigrateOldName()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (k?.GetValue(OldValueName) == null) return;
            k.DeleteValue(OldValueName, throwOnMissingValue: false);
            Set(true);
        }
        catch { }
    }

    public static void Set(bool enabled)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled)
            {
                var exe = Environment.ProcessPath ?? "";
                k.SetValue(ValueName, "\"" + exe + "\"");
            }
            else k.DeleteValue(ValueName, false);
        }
        catch (Exception ex) { DataLog.Write("StartupService: " + ex.Message); }
    }
}

/// <summary>Light/dark theme that follows Windows (or is forced). Overrides WPF system colors app-wide.</summary>
public static class ThemeService
{
    public static bool WindowsUsesDark()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    public static bool IsDark => DataSettings.Current.Theme switch
    {
        "dark" => true,
        "light" => false,
        _ => WindowsUsesDark(),
    };

    static readonly object[] Keys =
    {
        System.Windows.SystemColors.WindowBrushKey, System.Windows.SystemColors.ControlBrushKey,
        System.Windows.SystemColors.ControlLightBrushKey, System.Windows.SystemColors.WindowTextBrushKey,
        System.Windows.SystemColors.ControlTextBrushKey, System.Windows.SystemColors.GrayTextBrushKey,
        System.Windows.SystemColors.HighlightBrushKey, System.Windows.SystemColors.HighlightTextBrushKey,
        System.Windows.SystemColors.InactiveSelectionHighlightBrushKey,
    };

    public static void Apply()
    {
        var app = System.Windows.Application.Current;
        if (app == null) return;
        void Do()
        {
            bool dark = IsDark;
            app.ThemeMode = dark ? System.Windows.ThemeMode.Dark : System.Windows.ThemeMode.Light;
            var res = app.Resources;
            System.Windows.Media.SolidColorBrush B(string hex)
            {
                var b = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
                b.Freeze();
                return b;
            }
            if (dark)
            {
                res[System.Windows.SystemColors.WindowBrushKey] = B("#1E1E1E");
                res[System.Windows.SystemColors.ControlBrushKey] = B("#2B2B2B");
                res[System.Windows.SystemColors.ControlLightBrushKey] = B("#3A3A3A");
                res[System.Windows.SystemColors.WindowTextBrushKey] = B("#F0F0F0");
                res[System.Windows.SystemColors.ControlTextBrushKey] = B("#F0F0F0");
                res[System.Windows.SystemColors.GrayTextBrushKey] = B("#9A9A9A");
                res[System.Windows.SystemColors.HighlightBrushKey] = B("#3D6FB6");
                res[System.Windows.SystemColors.HighlightTextBrushKey] = B("#FFFFFF");
                res[System.Windows.SystemColors.InactiveSelectionHighlightBrushKey] = B("#3A4A62");
            }
            else foreach (var k in Keys) res.Remove(k);
            foreach (System.Windows.Window w in app.Windows) Style(w);
        }
        if (app.Dispatcher.CheckAccess()) Do(); else app.Dispatcher.BeginInvoke((Action)Do);
    }

    /// <summary>Make a window pick up the theme colors (call on any new window).</summary>
    public static void Style(System.Windows.Window w)
    {
        w.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, System.Windows.SystemColors.WindowBrushKey);
        w.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, System.Windows.SystemColors.WindowTextBrushKey);
    }
}
