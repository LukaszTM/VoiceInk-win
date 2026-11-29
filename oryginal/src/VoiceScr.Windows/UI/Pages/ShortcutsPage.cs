using VoiceScr.Windows.Core;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

/// <summary>Small helpers shared by the Shortcuts and Audio pages.</summary>
internal static class SaUi
{
    public static TextBlock Title(string t) => new() { Text = Loc.T(t), FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) };

    public static StackPanel Section(Panel root, string title, string? desc = null)
    {
        var box = new StackPanel { Margin = new Thickness(0, 0, 0, 22) };
        box.Children.Add(new TextBlock { Text = Loc.T(title), FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        if (desc != null) box.Children.Add(Note(desc));
        var sep = new Border { Height = 1, Background = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)), Margin = new Thickness(0, 4, 0, 8) };
        box.Children.Add(sep);
        root.Children.Add(box);
        return box;
    }

    public static TextBlock Note(string t) => new() { Text = Loc.T(t), Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6), FontSize = 12 };

    public static StackPanel Row(string label, params UIElement[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
        p.Children.Add(new TextBlock { Text = Loc.T(label), Width = 230, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        foreach (var i in items) p.Children.Add(i);
        return p;
    }

    public static CheckBox Check(string text, bool value, Action<bool> set)
    {
        var c = new CheckBox { Content = Loc.T(text), IsChecked = value };
        c.Click += (_, _) => set(c.IsChecked == true);
        return c;
    }

    public static ComboBox Combo(IList<string> names, int selected, Action<int> onChange, double width = 200)
    {
        var c = new ComboBox { Width = width, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        foreach (var n in names) c.Items.Add(Loc.T(n));
        c.SelectedIndex = selected;
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) onChange(c.SelectedIndex); };
        return c;
    }

    public static StackPanel SliderRow(string label, double min, double max, double value, Func<double, string> fmt, Action<double> set, double step = 1)
    {
        var tb = new TextBlock { Width = 80, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), Text = fmt(value) };
        var s = new Slider { Minimum = min, Maximum = max, Value = value, Width = 240, TickFrequency = step, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        s.ValueChanged += (_, e) => { tb.Text = fmt(e.NewValue); set(e.NewValue); };
        return Row(label, s, tb);
    }

    public static Button Btn(string text, Action click, double minWidth = 0)
    {
        var b = new Button { Content = Loc.T(text), MinWidth = minWidth };
        b.Click += (_, _) => click();
        return b;
    }

    public static ScrollViewer Page(out StackPanel root)
    {
        root = new StackPanel { Margin = new Thickness(24, 20, 24, 24), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
        return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = root };
    }
}

/// <summary>Shortcut configuration (recording modes, cancel/paste/retry, per-mode switching) plus paste behaviour.</summary>
public class ShortcutsPage : UserControl
{
    readonly ShortcutService _svc = App.Instance.Shortcuts;
    readonly TextBlock _status = new() { Foreground = Brushes.OrangeRed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
    readonly TextBlock _last = new() { Foreground = Brushes.Gray, FontSize = 12, Margin = new Thickness(0, 4, 0, 0), Text = Loc.T("Last trigger: -") };
    Action<ShortcutAction, bool>? _trig;

    public ShortcutsPage()
    {
        Content = SaUi.Page(out var root);
        Build(root);
        _trig = (a, d) => Dispatcher.BeginInvoke(() => _last.Text = Loc.F("Last trigger: {0} ({1})", ShortcutActions.DisplayName(a), d ? Loc.T("pressed") : Loc.T("released")));
        _svc.Triggered += _trig;
        Unloaded += (_, _) => { if (_trig != null) _svc.Triggered -= _trig; _trig = null; };
        Loaded += (_, _) => { if (_trig == null) { _trig = (a, d) => Dispatcher.BeginInvoke(() => _last.Text = Loc.F("Last trigger: {0} ({1})", ShortcutActions.DisplayName(a), d ? Loc.T("pressed") : Loc.T("released"))); _svc.Triggered += _trig; } };
    }

    void Build(StackPanel root)
    {
        root.Children.Clear();
        root.Children.Add(SaUi.Title("Shortcuts"));
        root.Children.Add(_status);

        var rec = SaUi.Section(root, "Recording",
            "Keys, key combinations, modifier-only keys (e.g. Right Ctrl) and mouse buttons (middle / side buttons) all work. Click a field, then press the shortcut.");
        AddRecordingRow(rec, ShortcutAction.Primary);
        AddRecordingRow(rec, ShortcutAction.Secondary);
        rec.Children.Add(SaUi.Note("Toggle: press to start, press again to stop.  Push to talk: records while held.  Tap or hold: hold for a short phrase, or tap to dictate hands-free and tap again to finish (for longer texts)."));
        rec.Children.Add(SaUi.SliderRow("Tap or hold: hold threshold", 150, 1000, _svc.Settings.HybridThresholdMs, v => (int)v + " ms", v => _svc.SetHybridThreshold((int)v), 25));

        var act = SaUi.Section(root, "Actions");
        foreach (var a in new[] { ShortcutAction.Cancel, ShortcutAction.PasteLast, ShortcutAction.RetryLast })
            AddSimpleRow(act, a);
        act.Children.Add(SaUi.Note("Cancel only reacts while a recording or transcription is in progress, so Esc keeps working normally otherwise."));

        var modes = SaUi.Section(root, "Mode shortcuts", "Switch the active mode instantly. Numbers follow the order of the Modes page.");
        var exp = new Expander { Header = Loc.T("Show mode shortcuts (1 - 10)") };
        var inner = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        exp.Content = inner;
        for (int i = 0; i < 10; i++) AddSimpleRow(inner, ShortcutAction.Mode1 + i);
        modes.Children.Add(exp);

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        bar.Children.Add(SaUi.Btn("Reset to defaults", () => { _svc.ResetToDefaults(); _status.Text = ""; Build(root); }, 130));
        root.Children.Add(bar);
        root.Children.Add(_last);
        root.Children.Add(new Border { Height = 22 });

        BuildPasteSection(root);
    }

    void AddRecordingRow(Panel parent, ShortcutAction a)
    {
        var r = new ShortcutRecorderControl(_svc, a);
        r.Message += m => _status.Text = m;
        var b = _svc.Get(a);
        var mode = SaUi.Combo(new[] { "Toggle", "Push to talk", "Tap or hold" }, (int)b.Mode, i => _svc.SetRecordingMode(a, (RecordingMode)i), 190);
        parent.Children.Add(SaUi.Row(ShortcutActions.DisplayName(a), r, SaUi.Btn("Clear", r.Clear), mode));
    }

    void AddSimpleRow(Panel parent, ShortcutAction a)
    {
        var r = new ShortcutRecorderControl(_svc, a);
        r.Message += m => _status.Text = m;
        parent.Children.Add(SaUi.Row(ShortcutActions.DisplayName(a), r, SaUi.Btn("Clear", r.Clear)));
    }

    void BuildPasteSection(Panel root)
    {
        var s = PasteSettings.Current;
        var app = App.Instance.Settings;
        var sec = SaUi.Section(root, "Pasting", "How the transcription is delivered to the focused app.");
        var methods = new[] { "auto", "clipboard", "typing" };
        sec.Children.Add(SaUi.Row("Method",
            SaUi.Combo(new[] { "Use the mode's setting", "Clipboard (Ctrl+V)", "Direct typing" }, Math.Max(0, Array.IndexOf(methods, s.Method)), i => { s.Method = methods[i]; s.Save(); }, 220)));
        sec.Children.Add(SaUi.Check("Restore previous clipboard after pasting", app.RestoreClipboard, v => { app.RestoreClipboard = v; app.Save(); }));
        sec.Children.Add(SaUi.Check("Keep dictated text out of Windows clipboard history", s.ExcludeFromClipboardHistory, v => { s.ExcludeFromClipboardHistory = v; s.Save(); }));
        sec.Children.Add(SaUi.Check("Use Ctrl+Shift+V in terminals (Windows Terminal, cmd, PowerShell, ...)", s.CtrlShiftVInTerminals, v => { s.CtrlShiftVInTerminals = v; s.Save(); }));
        sec.Children.Add(SaUi.Check("Smart punctuation (fix spacing / doubled periods / casing around the caret)", s.SmartPunctuation, v => { s.SmartPunctuation = v; s.Save(); }));
        sec.Children.Add(SaUi.Check("Capitalize the first letter at the start of a sentence", s.AutoCapitalize, v => { s.AutoCapitalize = v; s.Save(); }));
        sec.Children.Add(SaUi.Check("Add a trailing space", s.TrailingSpace, v => { s.TrailingSpace = v; s.Save(); }));
        sec.Children.Add(SaUi.Check("When typing, send line breaks as Shift+Enter", s.NewlineAsShiftEnter, v => { s.NewlineAsShiftEnter = v; s.Save(); }));
        sec.Children.Add(SaUi.Note("Smart punctuation and capitalization read the text around the caret through Windows UI Automation; apps that do not expose it (most browsers) are left unchanged. " +
            "If the focused window is elevated or the desktop, the text is copied to the clipboard instead of being typed. Auto-send (Enter / Ctrl+Enter / Shift+Enter) is configured per mode."));
    }
}
