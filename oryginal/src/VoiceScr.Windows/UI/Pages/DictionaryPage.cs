using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

/// <summary>Dictionary: vocabulary, replacement rules, filler words, auto-learn suggestions, import/export.</summary>
public class DictionaryPage : UserControl
{
    readonly TabControl _tabs = new(); // used only as an item holder (not placed in the visual tree)
    readonly WrapPanel _wordsPanel = new();
    readonly StackPanel _rulesPanel = new();
    readonly WrapPanel _fillerPanel = new();
    readonly StackPanel _suggestPanel = new();
    readonly TabItem _suggestTab = new();
    readonly TextBox _wordBox = new() { Width = 260, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(4) };
    readonly TextBox _origBox = new() { Width = 220, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(4), ToolTip = Loc.T("Words to replace; separate variants with commas") };
    readonly TextBox _replBox = new() { Width = 220, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(4) };
    readonly TextBox _fillerBox = new() { Width = 200, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(4) };
    readonly ComboBox _wordSort = new() { Width = 150, Margin = new Thickness(0, 0, 8, 0) };
    readonly ComboBox _ruleSort = new() { Width = 170, Margin = new Thickness(0, 0, 8, 0) };
    readonly TextBlock _status = UiKit.Muted("");

    public DictionaryPage()
    {
        var root = new Grid { Margin = new Thickness(24, 20, 24, 12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = UiKit.Stack(UiKit.Title("Dictionary"),
            UiKit.Muted("Teach VoiceScr your words. Vocabulary improves recognition; replacements rewrite what is heard; suggestions come from corrections you make after pasting."),
            UiKit.Row(UiKit.Btn("Import...", Import), UiKit.Btn("Export...", Export)));
        root.Children.Add(header);

        _tabs.Items.Add(new TabItem { Header = Loc.T("Vocabulary"), Content = BuildVocabulary() });
        _tabs.Items.Add(new TabItem { Header = Loc.T("Replacements"), Content = BuildRules() });
        _tabs.Items.Add(new TabItem { Header = Loc.T("Filler words"), Content = BuildFillers() });
        _suggestTab.Content = BuildSuggestions();
        _tabs.Items.Add(_suggestTab);
        _tabs.Items.Add(new TabItem { Header = Loc.T("Options"), Content = BuildOptions() });
        // Simple tab bar (the Fluent TabControl header strip wraps/stretches badly): toggle buttons + content host.
        var tabBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 8) };
        var tabHost = new ContentControl();
        var toggles = new System.Collections.Generic.List<System.Windows.Controls.Primitives.ToggleButton>();
        foreach (TabItem ti in _tabs.Items)
        {
            var tb = new System.Windows.Controls.Primitives.ToggleButton { Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 6, 0) };
            tb.SetBinding(ContentControl.ContentProperty, new System.Windows.Data.Binding("Header") { Source = ti });
            var item = ti;
            tb.Click += (_, _) =>
            {
                foreach (var o in toggles) o.IsChecked = o == tb;
                tabHost.Content = item.Content;
            };
            toggles.Add(tb); tabBar.Children.Add(tb);
        }
        toggles[0].IsChecked = true;
        tabHost.Content = ((TabItem)_tabs.Items[0]).Content;
        var tabArea = new DockPanel();
        DockPanel.SetDock(tabBar, Dock.Top);
        tabArea.Children.Add(tabBar);
        tabArea.Children.Add(tabHost);
        Grid.SetRow(tabArea, 1);
        root.Children.Add(tabArea);
        Grid.SetRow(_status, 2);
        root.Children.Add(_status);
        Content = root;

        foreach (var n in new[] { "A to Z", "Z to A", "Newest", "Oldest" }) _wordSort.Items.Add(Loc.T(n));
        foreach (var n in new[] { "Original A-Z", "Original Z-A", "Replacement A-Z", "Replacement Z-A", "Newest", "Oldest" }) _ruleSort.Items.Add(Loc.T(n));
        _wordSort.SelectedIndex = Enum.TryParse<VocabularySortMode>(DataSettings.Current.VocabularySort, true, out var vm) ? (int)vm : 0;
        _ruleSort.SelectedIndex = Enum.TryParse<ReplacementSortMode>(DataSettings.Current.ReplacementSort, true, out var rm) ? (int)rm : 0;
        _wordSort.SelectionChanged += (_, _) => { DataSettings.Current.VocabularySort = ((VocabularySortMode)Math.Max(0, _wordSort.SelectedIndex)).ToString(); DataSettings.Save(); RefreshWords(); };
        _ruleSort.SelectionChanged += (_, _) => { DataSettings.Current.ReplacementSort = ((ReplacementSortMode)Math.Max(0, _ruleSort.SelectedIndex)).ToString(); DataSettings.Save(); RefreshRules(); };

        Action refresh = () => Dispatcher.Invoke(RefreshAll);
        DictionaryService.Changed += refresh;
        AutoLearnService.ProposalsChanged += refresh;
        Unloaded += (_, _) => { DictionaryService.Changed -= refresh; AutoLearnService.ProposalsChanged -= refresh; };
        RefreshAll();
    }

    // ------------------------------------------------------------------ tabs

    UIElement BuildVocabulary()
    {
        _wordBox.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) AddWord(); };
        var add = UiKit.Row(_wordBox, UiKit.Btn("Add word", AddWord, true), _wordSort);
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.Children.Add(UiKit.Stack(add, UiKit.Muted("Names, brands and jargon. Separate several words with commas. Add the exact spelling you want.")));
        var sv = UiKit.Scroll(_wordsPanel);
        Grid.SetRow(sv, 1);
        grid.Children.Add(sv);
        grid.Margin = new Thickness(0, 12, 0, 0);
        return grid;
    }

    UIElement BuildRules()
    {
        _replBox.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) AddRule(); };
        var add = UiKit.Row(_origBox, UiKit.Text("→", 16), new FrameworkElement { Width = 8 }, _replBox, UiKit.Btn("Add rule", AddRule, true), _ruleSort);
        var grid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.Children.Add(UiKit.Stack(add, UiKit.Muted("Matching ignores case and only replaces whole words. Use commas to give several spoken variants one replacement.")));
        var sv = UiKit.Scroll(_rulesPanel);
        Grid.SetRow(sv, 1);
        grid.Children.Add(sv);
        return grid;
    }

    UIElement BuildFillers()
    {
        _fillerBox.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) AddFiller(); };
        var removeCheck = new CheckBox { Content = Loc.T("Remove filler words from transcripts"), IsChecked = App.Instance.Settings.RemoveFillers };
        removeCheck.Click += (_, _) => { App.Instance.Settings.RemoveFillers = removeCheck.IsChecked == true; App.Instance.Settings.Save(); };
        var grid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.Children.Add(UiKit.Stack(removeCheck, UiKit.Row(_fillerBox, UiKit.Btn("Add filler", AddFiller, true), UiKit.Btn("Reset to defaults", () => { FillerWordManager.Reset(); RefreshFillers(); }))));
        var sv = UiKit.Scroll(_fillerPanel);
        Grid.SetRow(sv, 1);
        grid.Children.Add(sv);
        return grid;
    }

    UIElement BuildSuggestions()
    {
        var grid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.Children.Add(UiKit.Stack(
            UiKit.Muted("After VoiceScr pastes text, it watches (briefly) for edits you make in the same field. Corrections you make appear here for review. Everything is analysed on this device."),
            UiKit.Row(UiKit.Btn("Clear all", () => AutoLearnService.Clear()))));
        var sv = UiKit.Scroll(_suggestPanel);
        Grid.SetRow(sv, 1);
        grid.Children.Add(sv);
        return grid;
    }

    UIElement BuildOptions()
    {
        var ds = DataSettings.Current;
        CheckBox Check(string text, bool value, Action<bool> set, string? tip = null)
        {
            var c = new CheckBox { Content = Loc.T(text), IsChecked = value, Margin = new Thickness(0, 6, 0, 0), ToolTip = tip == null ? null : Loc.T(tip) };
            c.Click += (_, _) => { set(c.IsChecked == true); DataSettings.Save(); };
            return c;
        }
        return UiKit.Stack(
            Check("Phonetic vocabulary matching", ds.PhoneticMatching, v => { ds.PhoneticMatching = v; }, "Fix words that sound like (and are spelled close to) your vocabulary words."),
            Check("Format long text into paragraphs", ds.ParagraphFormatting, v => ds.ParagraphFormatting = v),
            Check("Learn from my corrections (Auto Learn)", ds.AutoLearn, v => ds.AutoLearn = v),
            new FrameworkElement { Height = 6 }).Also(p => p.Margin = new Thickness(0, 12, 0, 0));
    }

    // ------------------------------------------------------------------ actions

    void AddWord()
    {
        int n = DictionaryService.AddWords(_wordBox.Text);
        _status.Text = n > 0 ? Loc.F("Added words: {0}.", n) : Loc.T("Nothing added (empty or already in the dictionary).");
        if (n > 0) _wordBox.Clear();
    }

    void AddRule()
    {
        var err = DictionaryService.AddRule(_origBox.Text, _replBox.Text);
        if (err != null) { _status.Text = Loc.T(err); return; }
        _origBox.Clear(); _replBox.Clear(); _status.Text = Loc.T("Rule added.");
    }

    void AddFiller()
    {
        _status.Text = FillerWordManager.Add(_fillerBox.Text) ? Loc.T("Filler word added.") : Loc.T("Empty or already present.");
        _fillerBox.Clear(); RefreshFillers();
    }

    void Export()
    {
        var d = new SaveFileDialog { Filter = Loc.T("VoiceScr dictionary") + " (*.json)|*.json", FileName = "VoiceScr-dictionary.json" };
        if (d.ShowDialog() != true) return;
        DictionaryService.Export(d.FileName);
        _status.Text = Loc.F("Exported to {0}", d.FileName);
    }

    void Import()
    {
        var d = new OpenFileDialog { Filter = Loc.T("Dictionary files") + " (*.json;*.csv;*.txt)|*.json;*.csv;*.txt|" + Loc.T("All files") + "|*.*" };
        if (d.ShowDialog() != true) return;
        var p = DictionaryService.ParseImport(d.FileName);
        var msg = Loc.F("Import {0} new word(s) and {1} new replacement rule(s)?\n\nSkipped: {2} duplicate word(s), {3} duplicate rule(s), {4} invalid rule(s).", p.Words.Count, p.Rules.Count, p.DuplicateWords, p.DuplicateRules, p.InvalidRules);
        if (p.Words.Count + p.Rules.Count == 0) { UiKit.Info(msg, "Import dictionary"); return; }
        if (!UiKit.Confirm(msg)) return;
        var (w, r) = DictionaryService.ApplyImport(p);
        _status.Text = Loc.F("Imported {0} word(s) and {1} rule(s).", w, r);
    }

    // ------------------------------------------------------------------ rendering

    void RefreshAll() { RefreshWords(); RefreshRules(); RefreshFillers(); RefreshSuggestions(); }

    Border Pill(string text, Action remove, Action? edit = null)
    {
        var tb = UiKit.Text(text, 13, wrap: false);
        var x = new Button { Content = "✕", Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(6, 0, 0, 0), BorderThickness = new Thickness(0), Background = Brushes.Transparent, ToolTip = Loc.T("Remove") };
        x.Click += (_, _) => remove();
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(tb); sp.Children.Add(x);
        var b = new Border { Child = sp, BorderBrush = UiKit.Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 3, 4, 3), Margin = new Thickness(0, 0, 6, 6) };
        if (edit != null) { b.MouseLeftButtonUp += (_, _) => edit(); b.Cursor = System.Windows.Input.Cursors.Hand; }
        return b;
    }

    void RefreshWords()
    {
        _wordsPanel.Children.Clear();
        var mode = (VocabularySortMode)Math.Max(0, _wordSort.SelectedIndex);
        foreach (var w in DictionaryService.SortWords(DictionaryService.Words, mode).ToList())
        {
            var id = w.Id;
            _wordsPanel.Children.Add(Pill(w.Word, () => DictionaryService.RemoveWord(id)));
        }
        if (_wordsPanel.Children.Count == 0) _wordsPanel.Children.Add(UiKit.Muted("No vocabulary yet."));
    }

    void RefreshRules()
    {
        _rulesPanel.Children.Clear();
        var mode = (ReplacementSortMode)Math.Max(0, _ruleSort.SelectedIndex);
        foreach (var r in DictionaryService.SortRules(DictionaryService.Rules, mode).ToList())
        {
            var id = r.Id; var rule = r;
            var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var a = UiKit.Text(r.Original); var arrow = UiKit.Text("  →  ", 14, muted: true); var b = UiKit.Text(r.Replacement, weight: FontWeights.SemiBold);
            Grid.SetColumn(arrow, 1); Grid.SetColumn(b, 2);
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            btns.Children.Add(UiKit.Btn("Edit", () => EditRule(rule)));
            btns.Children.Add(UiKit.Btn("Delete", () => DictionaryService.RemoveRule(id)));
            Grid.SetColumn(btns, 3);
            row.Children.Add(a); row.Children.Add(arrow); row.Children.Add(b); row.Children.Add(btns);
            _rulesPanel.Children.Add(row);
        }
        if (_rulesPanel.Children.Count == 0) _rulesPanel.Children.Add(UiKit.Muted("No replacement rules yet."));
    }

    void EditRule(ReplacementRule r)
    {
        var w = new Window { Title = Loc.T("Edit replacement"), Width = 420, Height = 210, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Window.GetWindow(this), ResizeMode = ResizeMode.NoResize };
        ThemeService.Style(w);
        var o = new TextBox { Text = r.Original, Margin = new Thickness(0, 2, 0, 8), Padding = new Thickness(4) };
        var n = new TextBox { Text = r.Replacement, Margin = new Thickness(0, 2, 0, 8), Padding = new Thickness(4) };
        var err = UiKit.Text("", muted: true);
        var save = UiKit.Btn("Save", () =>
        {
            var e = DictionaryService.UpdateRule(r.Id, o.Text, n.Text);
            if (e != null) err.Text = Loc.T(e); else w.Close();
        }, true);
        w.Content = new StackPanel { Margin = new Thickness(16), Children = { UiKit.Text("Original (variants separated by commas)"), o, UiKit.Text("Replacement"), n, err, UiKit.Row(save, UiKit.Btn("Cancel", w.Close)) } };
        w.ShowDialog();
    }

    void RefreshFillers()
    {
        _fillerPanel.Children.Clear();
        foreach (var f in FillerWordManager.Words.ToList())
        {
            var word = f;
            _fillerPanel.Children.Add(Pill(f, () => { FillerWordManager.Remove(word); RefreshFillers(); }));
        }
    }

    void RefreshSuggestions()
    {
        _suggestPanel.Children.Clear();
        var list = AutoLearnService.Proposals;
        _suggestTab.Header = list.Count > 0 ? Loc.F("Suggestions ({0})", list.Count) : Loc.T("Suggestions");
        foreach (var p in list.OrderByDescending(x => x.Date))
        {
            var id = p.Id;
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            line.Children.Add(UiKit.Text("\"" + p.Source + "\"", 14, wrap: false));
            line.Children.Add(UiKit.Text("  →  ", 14, muted: true, wrap: false));
            line.Children.Add(UiKit.Text("\"" + p.Destination + "\"", 14, FontWeights.SemiBold, wrap: false));
            var btns = UiKit.Row(UiKit.Btn("Accept", () => { var e = AutoLearnService.Accept(id); if (e != null) _status.Text = Loc.T(e); }, true),
                UiKit.Btn("Dismiss", () => AutoLearnService.Dismiss(id)));
            var info = UiKit.Muted(p.Date.ToString("g") + (p.App != null ? "  ·  " + p.App : ""));
            _suggestPanel.Children.Add(UiKit.Card(UiKit.Stack(line, info, btns)));
        }
        if (list.Count == 0) _suggestPanel.Children.Add(UiKit.Muted("No suggestions yet. Correct a pasted word in an app and it may show up here."));
    }
}

static class DictionaryPageExt
{
    public static T Also<T>(this T x, Action<T> a) { a(x); return x; }
}
