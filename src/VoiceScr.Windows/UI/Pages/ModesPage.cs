using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

/// <summary>Modes management page: list/add/edit/delete/reorder/duplicate modes and their triggers.</summary>
public class ModesPage : UserControl
{
    static readonly string[] Emojis =
    {
        "\U0001F3A4", "✨", "✉️", "\U0001F4DD", "\U0001F916", "\U0001F4AC", "\U0001F4BB", "\U0001F4DA",
        "\U0001F4BC", "\U0001F4C5", "\U0001F4A1", "\U0001F680", "\U0001F527", "\U0001F3AF", "\U0001F4F1", "\U0001F30D",
        "\U0001F3B5", "\U0001F3A8", "\U0001F9E0", "⚡", "\U0001F525", "⭐", "❤️", "\U0001F4CB",
        "\U0001F4DE", "\U0001F6D2", "\U0001F3E0", "\U0001F393", "\U0001F9EA", "\U0001F4B0", "\U0001F5C2️", "✅",
    };

    static readonly Dictionary<string, string> Languages = new()
    {
        [""] = "(Global setting)", ["auto"] = "Auto-detect", ["en"] = "English", ["pl"] = "Polski", ["de"] = "Deutsch",
        ["es"] = "Espanol", ["fr"] = "Francais", ["it"] = "Italiano", ["pt"] = "Portugues", ["nl"] = "Nederlands",
        ["uk"] = "Ukrainian", ["ru"] = "Russian", ["cs"] = "Cestina", ["sv"] = "Svenska", ["tr"] = "Turkce",
        ["ja"] = "Japanese", ["zh"] = "Chinese", ["ko"] = "Korean",
    };

    readonly ListBox _list = new() { MinWidth = 220, MaxWidth = 280 };
    readonly Grid _editor = new();
    readonly TextBlock _empty = new() { Text = Loc.T("Select or add a mode."), Margin = new Thickness(24), Foreground = Brushes.Gray };
    readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    readonly TextBox _name = new(), _provider = new(), _aiModel = new(), _words = new();
    readonly TextBox _urlInput = new();
    readonly Button _iconBtn = new() { Width = 48, Height = 36, FontSize = 20 };
    readonly CheckBox _enabled = new() { Content = Loc.T("Enabled") }, _default = new() { Content = Loc.T("Default mode (used when no trigger matches)") };
    readonly CheckBox _enh = new() { Content = Loc.T("AI enhancement (indeterminate = follow global setting)"), IsThreeState = true };
    readonly CheckBox _clip = new() { Content = Loc.T("Use clipboard text as context") };
    readonly CheckBox _sel = new() { Content = Loc.T("Use selected text as context") };
    readonly CheckBox _scr = new() { Content = Loc.T("Use on-screen text as context (OCR of the active window)") };
    readonly CheckBox _assistant = new() { Content = Loc.T("Assistant mode (answer instead of rewriting)") };
    readonly ComboBox _model = new(), _lang = new(), _prompt = new(), _autoSend = new(), _paste = new();
    readonly ListBox _apps = new() { MinHeight = 60, MaxHeight = 140 };
    readonly ListBox _urls = new() { MinHeight = 48, MaxHeight = 120 };
    readonly StackPanel _warnings = new();

    Mode? _cur;
    bool _loading;

    public ModesPage()
    {
        var root = new Grid { Margin = new Thickness(12) };
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // left: list + toolbar
        var left = new DockPanel { Margin = new Thickness(0, 0, 12, 0) };
        var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(bar, Dock.Top);
        var add = Btn(Loc.T("+ Add"), AddClick);
        bar.Children.Add(add);
        bar.Children.Add(Btn(Loc.T("Duplicate"), (_, _) => { if (_cur != null) { var c = ModeService.Duplicate(_cur); Refresh(c); } }));
        bar.Children.Add(Btn(Loc.T("Delete"), DeleteClick));
        bar.Children.Add(Btn("▲", (_, _) => Move(-1)));
        bar.Children.Add(Btn("▼", (_, _) => Move(1)));
        left.Children.Add(bar);
        _list.SelectionChanged += (_, _) => { if (_list.SelectedItem is ListBoxItem it && it.Tag is Mode m) Load(m); };
        left.Children.Add(_list);
        Grid.SetColumn(left, 0);
        root.Children.Add(left);

        BuildEditor();
        _scroll.Content = _editor;
        var right = new Grid();
        right.Children.Add(_scroll);
        right.Children.Add(_empty);
        Grid.SetColumn(right, 1);
        root.Children.Add(right);
        Content = root;

        Refresh(ModeService.Active ?? ModeService.Modes.FirstOrDefault());
    }

    static Button Btn(string text, RoutedEventHandler h)
    {
        var b = new Button { Content = text, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(8, 3, 8, 3) };
        b.Click += h;
        return b;
    }

    static TextBlock Label(string t) => new() { Text = t, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) };
    static TextBlock Hint(string t) => new() { Text = t, Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) };

    // ---------------------------------------------------------------- editor

    void BuildEditor()
    {
        var sp = new StackPanel { Margin = new Thickness(4, 0, 12, 24), MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };

        sp.Children.Add(_warnings);

        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        _iconBtn.Click += IconClick;
        DockPanel.SetDock(_iconBtn, Dock.Left);
        _iconBtn.Margin = new Thickness(0, 0, 8, 0);
        head.Children.Add(_iconBtn);
        _name.FontSize = 15; _name.VerticalContentAlignment = VerticalAlignment.Center;
        _name.TextChanged += (_, _) => Commit();
        head.Children.Add(_name);
        sp.Children.Add(head);

        foreach (var c in new[] { _enabled, _default }) { c.Margin = new Thickness(0, 4, 0, 0); c.Click += (_, _) => Commit(); sp.Children.Add(c); }

        sp.Children.Add(Label(Loc.T("Transcription")));
        _model.Items.Add(new ComboBoxItem { Content = Loc.T("(Global setting)"), Tag = "" });
        foreach (var m in ModelManager.Models) _model.Items.Add(new ComboBoxItem { Content = $"{m.Display} ({m.Size})", Tag = m.Name });
        _model.SelectionChanged += (_, _) => Commit();
        sp.Children.Add(_model);
        sp.Children.Add(Label(Loc.T("Language")));
        foreach (var kv in Languages) _lang.Items.Add(new ComboBoxItem { Content = Loc.T(kv.Value), Tag = kv.Key });
        _lang.SelectionChanged += (_, _) => Commit();
        sp.Children.Add(_lang);

        sp.Children.Add(Label(Loc.T("AI enhancement")));
        _enh.Click += (_, _) => Commit();
        sp.Children.Add(_enh);
        sp.Children.Add(Label(Loc.T("Prompt")));
        _prompt.SelectionChanged += (_, _) => Commit();
        sp.Children.Add(_prompt);
        sp.Children.Add(Label(Loc.T("AI provider id / model (optional overrides)")));
        var ai = new Grid();
        ai.ColumnDefinitions.Add(new ColumnDefinition()); ai.ColumnDefinitions.Add(new ColumnDefinition());
        _provider.ToolTip = Loc.T("Provider id (leave empty for the global provider)");
        _aiModel.ToolTip = Loc.T("Model id (leave empty for the global model)");
        _provider.Margin = new Thickness(0, 0, 4, 0); _aiModel.Margin = new Thickness(4, 0, 0, 0);
        Grid.SetColumn(_aiModel, 1);
        _provider.TextChanged += (_, _) => Commit(); _aiModel.TextChanged += (_, _) => Commit();
        ai.Children.Add(_provider); ai.Children.Add(_aiModel);
        sp.Children.Add(ai);

        sp.Children.Add(Label(Loc.T("Context sent to the AI")));
        foreach (var c in new[] { _clip, _sel, _scr, _assistant }) { c.Margin = new Thickness(0, 2, 0, 0); c.Click += (_, _) => Commit(); sp.Children.Add(c); }

        sp.Children.Add(Label(Loc.T("Output")));
        foreach (var (t, v) in new[] { (Loc.T("No auto-send"), AutoSendKey.None), (Loc.T("Press Enter after pasting"), AutoSendKey.Enter), (Loc.T("Press Ctrl+Enter after pasting"), AutoSendKey.CtrlEnter), (Loc.T("Press Shift+Enter after pasting"), AutoSendKey.ShiftEnter) })
            _autoSend.Items.Add(new ComboBoxItem { Content = t, Tag = v });
        _autoSend.SelectionChanged += (_, _) => Commit();
        sp.Children.Add(_autoSend);
        _paste.Items.Add(new ComboBoxItem { Content = Loc.T("Paste via clipboard"), Tag = "clipboard" });
        _paste.Items.Add(new ComboBoxItem { Content = Loc.T("Type text directly"), Tag = "typing" });
        _paste.Margin = new Thickness(0, 6, 0, 0);
        _paste.SelectionChanged += (_, _) => Commit();
        sp.Children.Add(_paste);

        // triggers
        sp.Children.Add(new Separator { Margin = new Thickness(0, 16, 0, 0) });
        sp.Children.Add(Label(Loc.T("Triggers")));
        sp.Children.Add(Hint(Loc.T("When one of these matches the active window, this mode is used automatically. Websites are read from Chrome, Edge, Firefox, Brave and others.")));

        sp.Children.Add(new TextBlock { Text = Loc.T("Applications"), Margin = new Thickness(0, 6, 0, 4) });
        sp.Children.Add(_apps);
        var appBar = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        appBar.Children.Add(Btn(Loc.T("Add installed app..."), (_, _) => PickApps(false)));
        appBar.Children.Add(Btn(Loc.T("Add running app..."), (_, _) => PickApps(true)));
        appBar.Children.Add(Btn(Loc.T("Remove selected"), (_, _) =>
        {
            if (_cur == null || _apps.SelectedIndex < 0) return;
            _cur.Apps.RemoveAt(_apps.SelectedIndex); Commit(); LoadTriggers();
        }));
        sp.Children.Add(appBar);

        sp.Children.Add(new TextBlock { Text = Loc.T("Websites"), Margin = new Thickness(0, 8, 0, 4) });
        sp.Children.Add(_urls);
        var urlBar = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        var addUrl = Btn(Loc.T("Add"), (_, _) => AddUrl());
        DockPanel.SetDock(addUrl, Dock.Right);
        var rmUrl = Btn(Loc.T("Remove selected"), (_, _) =>
        {
            if (_cur == null || _urls.SelectedIndex < 0) return;
            _cur.Urls.RemoveAt(_urls.SelectedIndex); Commit(); LoadTriggers();
        });
        DockPanel.SetDock(rmUrl, Dock.Right);
        urlBar.Children.Add(rmUrl); urlBar.Children.Add(addUrl);
        _urlInput.ToolTip = Loc.T("e.g. github.com or docs.google.com/document");
        _urlInput.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) AddUrl(); };
        _urlInput.Margin = new Thickness(0, 0, 4, 4);
        urlBar.Children.Add(_urlInput);
        sp.Children.Add(urlBar);

        var tplBtn = Btn(Loc.T("Add from template..."), (s, _) =>
        {
            var cm = new ContextMenu();
            foreach (var t in TriggerTemplates.All)
            {
                var tt = t;
                var mi = new MenuItem { Header = Loc.F("{0}  {1}  ({2} apps, {3} sites)", t.Icon, Loc.T(t.Name), t.Apps.Length, t.Websites.Length) };
                mi.Click += (_, _) => { if (_cur == null) return; TriggerTemplates.Apply(_cur, tt); Commit(); LoadTriggers(); };
                cm.Items.Add(mi);
            }
            cm.PlacementTarget = (UIElement)s; cm.IsOpen = true;
        });
        sp.Children.Add(tplBtn);

        sp.Children.Add(new TextBlock { Text = Loc.T("Spoken trigger words (one per line)"), Margin = new Thickness(0, 10, 0, 4) });
        sp.Children.Add(Hint(Loc.T("Say the phrase at the start or end of your dictation to switch to this mode, e.g. \"email, ...\". The phrase is removed from the text.")));
        _words.AcceptsReturn = true; _words.MinHeight = 56; _words.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        _words.TextChanged += (_, _) => Commit();
        sp.Children.Add(_words);

        _editor.Children.Add(sp);
    }

    // ---------------------------------------------------------------- list handling

    void Refresh(Mode? select)
    {
        _list.Items.Clear();
        ListBoxItem? sel = null;
        foreach (var m in ModeService.Modes)
        {
            var it = new ListBoxItem { Tag = m, Content = ItemContent(m), Opacity = m.Enabled ? 1 : 0.5 };
            _list.Items.Add(it);
            if (select != null && m.Id == select.Id) sel = it;
        }
        if (sel != null) _list.SelectedItem = sel;
        else if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        else Load(null);
    }

    static UIElement ItemContent(Mode m)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new TextBlock { Text = m.Icon, FontSize = 18, Width = 30, VerticalAlignment = VerticalAlignment.Center });
        var tx = new StackPanel();
        tx.Children.Add(new TextBlock { Text = m.Name + (m.IsDefault ? "  " + Loc.T("(default)") : ""), FontWeight = FontWeights.SemiBold });
        var info = new List<string>();
        if (ModeService.Active?.Id == m.Id) info.Add(Loc.T("active"));
        if (m.Apps.Count > 0) info.Add(Loc.F("{0} apps", m.Apps.Count));
        if (m.Urls.Count > 0) info.Add(Loc.F("{0} sites", m.Urls.Count));
        if (m.TriggerWords.Count > 0) info.Add(Loc.F("{0} words", m.TriggerWords.Count));
        if (info.Count > 0) tx.Children.Add(new TextBlock { Text = string.Join(" - ", info), FontSize = 11, Foreground = Brushes.Gray });
        sp.Children.Add(tx);
        return sp;
    }

    void AddClick(object s, RoutedEventArgs e)
    {
        var cm = new ContextMenu();
        var blank = new MenuItem { Header = Loc.T("Blank mode") };
        blank.Click += (_, _) =>
        {
            var m = new Mode { Name = ModeService.UniqueName("New Mode") };
            ModeService.Add(m); Refresh(m);
        };
        cm.Items.Add(blank);
        cm.Items.Add(new Separator());
        foreach (var k in StarterModes.Kinds)
        {
            var kind = k;
            var mi = new MenuItem { Header = $"{Loc.T(k.Kind)} - {Loc.T(k.Description)}" };
            mi.Click += (_, _) =>
            {
                var m = StarterModes.Create(kind.Kind);
                m.Id = Guid.NewGuid(); m.IsDefault = false; m.Name = ModeService.UniqueName(m.Name);
                ModeService.Add(m); Refresh(m);
            };
            cm.Items.Add(mi);
        }
        cm.PlacementTarget = (UIElement)s; cm.IsOpen = true;
    }

    void DeleteClick(object s, RoutedEventArgs e)
    {
        if (_cur == null) return;
        if (MessageBox.Show(Loc.F("Delete mode '{0}'?", _cur.Name), Loc.T("Delete mode"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        bool wasDefault = _cur.IsDefault;
        ModeService.Remove(_cur);
        if (wasDefault && ModeService.Modes.Count > 0) ModeService.SetDefault(ModeService.Modes[0]);
        Refresh(null);
    }

    void Move(int d) { if (_cur == null) return; ModeService.Move(_cur, d); Refresh(_cur); }

    // ---------------------------------------------------------------- load / commit

    static void Select(ComboBox c, object? tag)
    {
        foreach (ComboBoxItem it in c.Items)
            if (Equals(it.Tag, tag)) { c.SelectedItem = it; return; }
        c.SelectedIndex = c.Items.Count > 0 ? 0 : -1;
    }

    void Load(Mode? m)
    {
        _loading = true;
        try
        {
            _cur = m;
            _empty.Visibility = m == null ? Visibility.Visible : Visibility.Collapsed;
            _editor.Visibility = m == null ? Visibility.Collapsed : Visibility.Visible;
            if (m == null) return;
            _name.Text = m.Name; _iconBtn.Content = m.Icon;
            _enabled.IsChecked = m.Enabled; _default.IsChecked = m.IsDefault;
            Select(_model, m.ModelId ?? ""); Select(_lang, m.Language ?? "");
            _enh.IsChecked = m.EnhanceEnabled;
            _prompt.Items.Clear();
            _prompt.Items.Add(new ComboBoxItem { Content = Loc.T("(Global active prompt)"), Tag = null });
            foreach (var p in Prompts.All(App.Instance.Settings)) _prompt.Items.Add(new ComboBoxItem { Content = p.Title, Tag = p.Id });
            Select(_prompt, m.PromptId);
            _provider.Text = m.AiProviderId ?? ""; _aiModel.Text = m.AiModel ?? "";
            _clip.IsChecked = m.UseClipboardContext; _sel.IsChecked = m.UseSelectedTextContext; _scr.IsChecked = m.UseScreenContext;
            _assistant.IsChecked = m.IsAssistant;
            Select(_autoSend, m.AutoSend); Select(_paste, m.PasteMethod);
            _words.Text = string.Join(Environment.NewLine, m.TriggerWords);
            LoadTriggers();
            ShowWarnings();
        }
        finally { _loading = false; }
    }

    void LoadTriggers()
    {
        if (_cur == null) return;
        bool old = _loading; _loading = true;
        _apps.Items.Clear();
        foreach (var a in _cur.Apps) _apps.Items.Add(string.IsNullOrEmpty(a.Name) || a.Name == a.Process ? a.Process : $"{a.Name}  ({a.Process})");
        _urls.Items.Clear();
        foreach (var u in _cur.Urls) _urls.Items.Add(u);
        _loading = old;
        ShowWarnings();
        RefreshItemOnly();
    }

    void Commit()
    {
        if (_loading || _cur == null) return;
        var m = _cur;
        m.Name = _name.Text;
        m.Enabled = _enabled.IsChecked == true;
        bool wantDefault = _default.IsChecked == true;
        m.ModelId = (_model.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
        m.Language = (_lang.SelectedItem as ComboBoxItem)?.Tag as string ?? "";
        m.EnhanceEnabled = _enh.IsChecked;
        m.PromptId = (_prompt.SelectedItem as ComboBoxItem)?.Tag as Guid?;
        m.AiProviderId = _provider.Text.Trim(); m.AiModel = _aiModel.Text.Trim();
        m.UseClipboardContext = _clip.IsChecked == true; m.UseSelectedTextContext = _sel.IsChecked == true;
        m.UseScreenContext = _scr.IsChecked == true; m.IsAssistant = _assistant.IsChecked == true;
        if ((_autoSend.SelectedItem as ComboBoxItem)?.Tag is AutoSendKey k) m.AutoSend = k;
        m.PasteMethod = (_paste.SelectedItem as ComboBoxItem)?.Tag as string ?? "clipboard";
        m.TriggerWords = _words.Text.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        if (wantDefault && !m.IsDefault) ModeService.SetDefault(m);
        else if (!wantDefault && m.IsDefault) { _loading = true; _default.IsChecked = true; _loading = false; } // exactly one default
        else ModeService.Save();
        ShowWarnings();
        RefreshItemOnly();
    }

    void RefreshItemOnly()
    {
        if (_cur == null) return;
        foreach (ListBoxItem it in _list.Items)
            if (it.Tag == _cur) { it.Content = ItemContent(_cur); it.Opacity = _cur.Enabled ? 1 : 0.5; }
    }

    void ShowWarnings()
    {
        _warnings.Children.Clear();
        if (_cur == null) return;
        foreach (var i in ModeValidator.Validate(_cur, ModeService.Modes))
        {
            var err = i.Level == ModeIssueLevel.Error;
            _warnings.Children.Add(new Border
            {
                Background = new SolidColorBrush(err ? Color.FromRgb(0xFD, 0xE7, 0xE9) : Color.FromRgb(0xFF, 0xF4, 0xCE)),
                Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 0, 4), CornerRadius = new CornerRadius(4),
                Child = new TextBlock { Text = (err ? Loc.T("Error: ") : Loc.T("Warning: ")) + i.Message, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Black },
            });
        }
    }

    // ---------------------------------------------------------------- pickers

    void AddUrl()
    {
        if (_cur == null) return;
        var u = ModeService.CleanUrl(_urlInput.Text);
        if (u.Length == 0) return;
        if (!_cur.Urls.Any(x => ModeService.CleanUrl(x) == u)) _cur.Urls.Add(u);
        _urlInput.Clear();
        Commit(); LoadTriggers();
    }

    void IconClick(object s, RoutedEventArgs e)
    {
        if (_cur == null) return;
        var wrap = new WrapPanel { Width = 300 };
        var pop = new Popup { PlacementTarget = _iconBtn, StaysOpen = false, AllowsTransparency = true };
        void Set(string v)
        {
            if (_cur == null || string.IsNullOrWhiteSpace(v)) return;
            _cur.Icon = v.Trim(); _iconBtn.Content = _cur.Icon; pop.IsOpen = false; Commit();
        }
        foreach (var em in Emojis)
        {
            var b = new Button { Content = em, FontSize = 20, Width = 36, Height = 36, Margin = new Thickness(1) };
            var v = em; b.Click += (_, _) => Set(v);
            wrap.Children.Add(b);
        }
        var custom = new TextBox { Width = 200, Margin = new Thickness(2, 6, 4, 2), ToolTip = Loc.T("Type or paste any emoji (Win + . opens the emoji panel)") };
        var ok = new Button { Content = Loc.T("Use"), Margin = new Thickness(0, 6, 0, 2), Padding = new Thickness(8, 2, 8, 2) };
        ok.Click += (_, _) => Set(custom.Text);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(custom); row.Children.Add(ok);
        var host = new StackPanel();
        host.Children.Add(wrap); host.Children.Add(row);
        pop.Child = new Border
        {
            Child = host, Padding = new Thickness(8), BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray,
            Background = SystemColors.WindowBrush, CornerRadius = new CornerRadius(6),
        };
        pop.IsOpen = true;
    }

    void PickApps(bool running)
    {
        if (_cur == null) return;
        var win = new Window
        {
            Title = running ? Loc.T("Add running application") : Loc.T("Add installed application"), Width = 420, Height = 520,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Window.GetWindow(this),
        };
        var dock = new DockPanel { Margin = new Thickness(12) };
        var search = new TextBox { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(search, Dock.Top);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        var status = new TextBlock { Text = Loc.T("Loading..."), Foreground = Brushes.Gray };
        DockPanel.SetDock(status, Dock.Top);
        var list = new ListBox { SelectionMode = SelectionMode.Extended, DisplayMemberPath = "Name" };
        var ok = new Button { Content = Loc.T("Add"), Width = 80, Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new Button { Content = Loc.T("Cancel"), Width = 80, IsCancel = true };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        dock.Children.Add(search); dock.Children.Add(status); dock.Children.Add(buttons); dock.Children.Add(list);
        win.Content = dock;

        List<InstalledApp> all = new();
        void Filter()
        {
            var q = search.Text.Trim();
            list.ItemsSource = all.Where(a => q.Length == 0 || a.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) || a.Process.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        search.TextChanged += (_, _) => Filter();
        void Accept()
        {
            if (_cur == null) return;
            foreach (InstalledApp a in list.SelectedItems)
                if (!_cur.Apps.Any(x => x.Key == AppTrigger.NormProc(a.Process)))
                    _cur.Apps.Add(new AppTrigger { Name = a.Name, Process = a.Process, ExePath = a.ExePath });
            win.DialogResult = true;
        }
        ok.Click += (_, _) => Accept();
        list.MouseDoubleClick += (_, _) => { if (list.SelectedItem != null) Accept(); };
        win.Loaded += async (_, _) =>
        {
            all = await System.Threading.Tasks.Task.Run(() => running ? InstalledApps.Running() : InstalledApps.Load());
            status.Text = Loc.F("{0} applications", all.Count);
            Filter();
        };
        if (win.ShowDialog() == true) { Commit(); LoadTriggers(); }
    }
}
