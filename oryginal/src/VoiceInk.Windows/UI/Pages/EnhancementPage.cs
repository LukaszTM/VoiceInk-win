using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

/// <summary>AI enhancement settings: provider/model/key, request options, context, prompts, filler words.</summary>
public class EnhancementPage : UserControl
{
    readonly AppSettings _s = App.Instance.Settings;
    readonly EnhancementConfig _c = EnhancementStore.Config;
    readonly StackPanel _root = new() { Margin = new Thickness(24) };

    // provider section
    ComboBox _providerBox = null!, _modelBox = null!, _templateBox = null!;
    PasswordBox _keyBox = null!;
    TextBox _urlBox = null!, _cliBox = null!, _cliTimeout = null!;
    TextBlock _status = null!;
    StackPanel _keyRow = null!, _urlRow = null!, _cliPanel = null!, _modelRow = null!;
    bool _loading;

    // prompts section
    WrapPanel _promptGrid = null!;
    TextBox _pTitle = null!, _pText = null!;
    CheckBox _pSys = null!;
    Button _pSave = null!, _pDelete = null!, _pDuplicate = null!;
    PromptEntry? _editing;
    bool _editingIsNew;
    WrapPanel _fillers = null!;

    public EnhancementPage()
    {
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _root };
        BuildGeneral();
        BuildProvider();
        BuildContext();
        BuildPrompts();
        BuildFillers();
        LoadProvider();
        RefreshPrompts();
        RefreshFillers();
    }

    // ---------- helpers ----------
    static TextBlock Heading(string t) => new() { Text = t, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 22, 0, 8) };
    static TextBlock Hint(string t) => new() { Text = t, Opacity = 0.65, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
    static StackPanel Row(string label, UIElement el, double labelWidth = 110)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
        p.Children.Add(new TextBlock { Text = label, Width = labelWidth, VerticalAlignment = VerticalAlignment.Center });
        p.Children.Add(el);
        return p;
    }
    static Button Btn(string text, RoutedEventHandler h) { var b = new Button { Content = text }; b.Click += h; return b; }
    void Save() { _s.Save(); EnhancementStore.Save(); }

    // ---------- general ----------
    void BuildGeneral()
    {
        _root.Children.Add(new TextBlock { Text = Loc.T("AI Enhancement"), FontSize = 22, FontWeight = FontWeights.Bold });
        _root.Children.Add(Hint(Loc.T("Clean up transcripts with an AI model of your choice. Your API keys are stored encrypted for this Windows user only.")));
        var en = new CheckBox { Content = Loc.T("Enable AI enhancement"), IsChecked = _s.EnhanceEnabled };
        en.Click += (_, _) => { _s.EnhanceEnabled = en.IsChecked == true; Save(); };
        _root.Children.Add(en);
    }

    // ---------- provider ----------
    void BuildProvider()
    {
        _root.Children.Add(Heading(Loc.T("Provider")));
        _providerBox = new ComboBox { Width = 280, ItemsSource = AiProviders.All, DisplayMemberPath = "Name" };
        _providerBox.SelectionChanged += (_, _) => { if (!_loading) OnProviderChanged(); };
        _root.Children.Add(Row(Loc.T("Provider"), _providerBox));

        _keyBox = new PasswordBox { Width = 280 };
        _keyBox.LostFocus += (_, _) => SaveProvider();
        _keyRow = Row(Loc.T("API key"), _keyBox);
        _root.Children.Add(_keyRow);

        _urlBox = new TextBox { Width = 280 };
        _urlBox.LostFocus += (_, _) => SaveProvider();
        _urlRow = Row(Loc.T("Base URL"), _urlBox);
        _root.Children.Add(_urlRow);

        _modelBox = new ComboBox { Width = 280, IsEditable = true };
        _modelBox.LostFocus += (_, _) => SaveProvider();
        _modelBox.SelectionChanged += (_, _) => { if (!_loading && _modelBox.SelectedItem is string) SaveProvider(); };
        _modelRow = Row(Loc.T("Model"), _modelBox);
        _modelRow.Children.Add(new Button { Content = Loc.T("Fetch models"), Margin = new Thickness(8, 0, 0, 0) });
        ((Button)_modelRow.Children[2]).Click += async (_, _) => await FetchModels();
        _root.Children.Add(_modelRow);

        // Local CLI
        _cliPanel = new StackPanel();
        _templateBox = new ComboBox { Width = 280, ItemsSource = LocalCliService.Templates.Select(t => t.Name).ToList() };
        _templateBox.SelectionChanged += (_, _) =>
        {
            if (_loading || _templateBox.SelectedIndex < 0) return;
            _cli().Template = LocalCliService.Templates[_templateBox.SelectedIndex].Name;
            _cliBox.Text = LocalCliService.Templates[_templateBox.SelectedIndex].Command;
            SaveProvider();
        };
        _cliPanel.Children.Add(Row(Loc.T("Template"), _templateBox));
        _cliBox = new TextBox { Width = 520, Height = 70, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _cliBox.LostFocus += (_, _) => SaveProvider();
        _cliPanel.Children.Add(Row(Loc.T("Command"), _cliBox));
        _cliTimeout = new TextBox { Width = 60 };
        _cliTimeout.LostFocus += (_, _) => SaveProvider();
        _cliPanel.Children.Add(Row(Loc.T("Timeout (s)"), _cliTimeout));
        _cliPanel.Children.Add(Hint(Loc.T("Runs in PowerShell. The prompt is sent on stdin, or use $VOICEINK_SYSTEM_PROMPT, $VOICEINK_USER_PROMPT and $VOICEINK_FULL_PROMPT in the command.")));
        _root.Children.Add(_cliPanel);

        // request options
        var to = new TextBox { Width = 60, Text = _c.TimeoutSeconds.ToString() };
        to.LostFocus += (_, _) => { if (int.TryParse(to.Text, out var v) && v > 0) { _c.TimeoutSeconds = v; Save(); } to.Text = _c.TimeoutSeconds.ToString(); };
        _root.Children.Add(Row(Loc.T("Timeout (s)"), to));
        var retry = new CheckBox { Content = Loc.T("Retry once on timeout"), IsChecked = _c.RetryOnTimeout };
        retry.Click += (_, _) => { _c.RetryOnTimeout = retry.IsChecked == true; Save(); };
        _root.Children.Add(retry);

        var test = Btn(Loc.T("Test connection"), async (_, _) => await TestConnection());
        test.Margin = new Thickness(0, 8, 8, 0);
        _status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        var tp = new StackPanel { Orientation = Orientation.Horizontal };
        tp.Children.Add(test); tp.Children.Add(_status);
        _root.Children.Add(tp);
    }

    LocalCliSettings _cli() => _c.LocalCli;
    AiProviderInfo Current => (AiProviderInfo)(_providerBox.SelectedItem ?? AiProviders.All[0]);

    void LoadProvider()
    {
        _loading = true;
        var info = AiProviders.Find(_c.SelectedProviderId) ?? AiProviders.All[0];
        _providerBox.SelectedItem = info;
        ShowProvider(info);
        _loading = false;
    }

    void ShowProvider(AiProviderInfo info)
    {
        var ps = _c.For(info.Id);
        bool cli = info.Kind == ProviderKind.LocalCli;
        _keyRow.Visibility = info.RequiresKey ? Visibility.Visible : Visibility.Collapsed;
        _urlRow.Visibility = info.EditableBaseUrl ? Visibility.Visible : Visibility.Collapsed;
        _modelRow.Visibility = cli ? Visibility.Collapsed : Visibility.Visible;
        _cliPanel.Visibility = cli ? Visibility.Visible : Visibility.Collapsed;
        _keyBox.Password = ps.ApiKey;
        _urlBox.Text = string.IsNullOrEmpty(ps.BaseUrl) ? info.DefaultBaseUrl : ps.BaseUrl;
        _modelBox.ItemsSource = EnhancementCatalog.ModelsFor(info.Id);
        _modelBox.Text = EnhancementCatalog.CurrentModel(info.Id);
        _cliBox.Text = _c.LocalCli.Command;
        _cliTimeout.Text = _c.LocalCli.TimeoutSeconds.ToString("0");
        _templateBox.SelectedItem = _c.LocalCli.Template;
        _status.Text = "";
    }

    void OnProviderChanged()
    {
        _c.SelectedProviderId = Current.Id;
        Save();
        _loading = true; ShowProvider(Current); _loading = false;
    }

    void SaveProvider()
    {
        if (_loading) return;
        var info = Current;
        var ps = _c.For(info.Id);
        if (info.Kind == ProviderKind.LocalCli)
        {
            _c.LocalCli.Command = _cliBox.Text.Trim();
            if (double.TryParse(_cliTimeout.Text, out var t) && t >= 5) _c.LocalCli.TimeoutSeconds = t;
        }
        else
        {
            if (info.RequiresKey) ps.ApiKey = _keyBox.Password.Trim();
            if (info.EditableBaseUrl)
            {
                var u = _urlBox.Text.Trim();
                ps.BaseUrl = u == info.DefaultBaseUrl ? "" : u;
            }
            var m = (_modelBox.Text ?? "").Trim();
            ps.Model = m;
            if (m.Length > 0 && !info.Models.Contains(m) && !ps.ExtraModels.Contains(m)) ps.ExtraModels.Add(m);
        }
        _c.SelectedProviderId = info.Id;
        Save();
    }

    async Task FetchModels()
    {
        SaveProvider();
        _status.Text = Loc.T("Fetching models...");
        try
        {
            var list = await AiClient.FetchModelsAsync(Current.Id);
            var ps = _c.For(Current.Id);
            ps.ExtraModels = list.Where(x => !Current.Models.Contains(x)).ToList();
            Save();
            var cur = _modelBox.Text;
            _modelBox.ItemsSource = EnhancementCatalog.ModelsFor(Current.Id);
            _modelBox.Text = string.IsNullOrWhiteSpace(cur) && list.Count > 0 ? list[0] : cur;
            SaveProvider();
            _status.Text = Loc.F("Found {0} models.", list.Count);
        }
        catch (Exception ex) { _status.Text = Loc.T("Could not fetch models: ") + EnhancementFailureFormatter.Description(ex); }
    }

    async Task TestConnection()
    {
        SaveProvider();
        _status.Text = Loc.T("Testing...");
        try
        {
            var r = await AiClient.TestAsync(Current.Id, _modelBox.Text.Trim());
            _status.Text = Loc.T("Connected. Reply: ") + (r.Length > 60 ? r[..60] + "..." : r);
        }
        catch (Exception ex) { _status.Text = Loc.T("Failed: ") + EnhancementFailureFormatter.Description(ex); }
    }

    // ---------- context ----------
    void BuildContext()
    {
        _root.Children.Add(Heading(Loc.T("Context sent to the AI")));
        _root.Children.Add(Hint(Loc.T("Extra information that helps the model fix names and understand references. Modes can override these.")));
        void Add(string text, bool val, Action<bool> set)
        {
            var cb = new CheckBox { Content = Loc.T(text), IsChecked = val };
            cb.Click += (_, _) => { set(cb.IsChecked == true); Save(); };
            _root.Children.Add(cb);
        }
        Add("Use selected text", _c.UseSelectedTextContext, v => _c.UseSelectedTextContext = v);
        Add("Use clipboard content", _c.UseClipboardContext, v => _c.UseClipboardContext = v);
        Add("Use text from the active window (screen context)", _c.UseScreenContext, v => _c.UseScreenContext = v);
    }

    // ---------- prompts ----------
    void BuildPrompts()
    {
        _root.Children.Add(Heading(Loc.T("Prompts")));
        _root.Children.Add(Hint(Loc.T("Click a prompt to make it the default. Built-in prompts are read-only; duplicate one to customize it.")));
        _promptGrid = new WrapPanel();
        _root.Children.Add(_promptGrid);
        var add = Btn(Loc.T("+ New prompt"), (_, _) => BeginEdit(new PromptEntry { Title = "", Text = "<TASK>\n\n</TASK>" }, true));
        add.Margin = new Thickness(0, 8, 8, 8);
        _root.Children.Add(add);

        _pTitle = new TextBox { Width = 360 };
        _pText = new TextBox { Width = 640, Height = 220, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas") };
        _pSys = new CheckBox { Content = Loc.T("Use system instructions (wrap with VoiceInk's transcript-cleaning rules)") };
        _pSave = Btn(Loc.T("Save"), (_, _) => SavePrompt());
        _pDelete = Btn(Loc.T("Delete"), (_, _) => DeletePrompt());
        _pDuplicate = Btn(Loc.T("Duplicate as custom"), (_, _) => { if (_editing != null) BeginEdit(new PromptEntry { Title = Prompts.DisplayTitle(_editing) + Loc.T(" (copy)"), Text = _editing.Text, UseSystemInstructions = _editing.UseSystemInstructions }, true); });
        var editor = new StackPanel { Name = "Editor", Visibility = Visibility.Collapsed, Tag = "editor" };
        editor.Children.Add(Row(Loc.T("Title"), _pTitle, 60));
        editor.Children.Add(_pText);
        editor.Children.Add(_pSys);
        var bp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        bp.Children.Add(_pSave); bp.Children.Add(_pDuplicate); bp.Children.Add(_pDelete);
        editor.Children.Add(bp);
        _editor = editor;
        _root.Children.Add(editor);
    }
    StackPanel _editor = null!;

    void RefreshPrompts()
    {
        _promptGrid.Children.Clear();
        foreach (var p in Prompts.All(_s))
        {
            var selected = p.Id == _s.ActivePromptId;
            var b = new Button
            {
                Content = Prompts.DisplayTitle(p), MinWidth = 90, Margin = new Thickness(0, 0, 8, 8),
                FontWeight = selected ? FontWeights.Bold : FontWeights.Normal,
                BorderBrush = selected ? SystemColors.HighlightBrush : SystemColors.ControlDarkBrush,
                BorderThickness = new Thickness(selected ? 2 : 1),
                ToolTip = Loc.T("Click: use as default. Double-click: view/edit."),
            };
            var pp = p;
            b.Click += (_, _) => { _s.ActivePromptId = pp.Id; Save(); RefreshPrompts(); };
            b.MouseDoubleClick += (_, _) => BeginEdit(pp, false);
            _promptGrid.Children.Add(b);
        }
    }

    void BeginEdit(PromptEntry p, bool isNew)
    {
        _editing = p; _editingIsNew = isNew;
        bool builtIn = !isNew && Prompts.IsBuiltIn(p.Id);
        _pTitle.Text = isNew ? p.Title : Prompts.DisplayTitle(p); _pText.Text = p.Text; _pSys.IsChecked = p.UseSystemInstructions;
        _pTitle.IsReadOnly = _pText.IsReadOnly = builtIn;
        _pSys.IsEnabled = _pSave.IsEnabled = !builtIn;
        _pDelete.IsEnabled = !builtIn && !isNew;
        _pDuplicate.Visibility = isNew ? Visibility.Collapsed : Visibility.Visible;
        _editor.Visibility = Visibility.Visible;
    }

    void SavePrompt()
    {
        if (_editing == null) return;
        var title = _pTitle.Text.Trim();
        if (title.Length == 0) { MessageBox.Show(Loc.T("Please enter a title.")); return; }
        if (_editingIsNew)
        {
            var np = new PromptEntry { Title = title, Text = _pText.Text, UseSystemInstructions = _pSys.IsChecked == true };
            _s.CustomPrompts.Add(np);
            _editing = np; _editingIsNew = false;
            _pDelete.IsEnabled = true; _pDuplicate.Visibility = Visibility.Visible;
        }
        else
        {
            var cp = _s.CustomPrompts.FirstOrDefault(x => x.Id == _editing.Id);
            if (cp == null) return;
            cp.Title = title; cp.Text = _pText.Text; cp.UseSystemInstructions = _pSys.IsChecked == true;
        }
        Save();
        RefreshPrompts();
    }

    void DeletePrompt()
    {
        if (_editing == null || _editingIsNew) return;
        if (_s.CustomPrompts.RemoveAll(x => x.Id == _editing.Id) > 0)
        {
            if (_s.ActivePromptId == _editing.Id) _s.ActivePromptId = Prompts.DefaultId;
            Save();
        }
        _editor.Visibility = Visibility.Collapsed; _editing = null;
        RefreshPrompts();
    }

    // ---------- filler words ----------
    void BuildFillers()
    {
        _root.Children.Add(Heading(Loc.T("Filler words")));
        _root.Children.Add(Hint(Loc.T("Words removed from the transcript when filler removal is on (e.g. \"um\", \"uh\").")));
        _fillers = new WrapPanel();
        _root.Children.Add(_fillers);
        var box = new TextBox { Width = 160, Margin = new Thickness(0, 6, 8, 0) };
        var add = Btn(Loc.T("Add"), (_, _) => { if (FillerWordManager.Add(box.Text)) box.Clear(); RefreshFillers(); });
        add.Margin = new Thickness(0, 6, 8, 0);
        box.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { if (FillerWordManager.Add(box.Text)) box.Clear(); RefreshFillers(); } };
        var reset = Btn(Loc.T("Reset to defaults"), (_, _) => { FillerWordManager.ResetToDefaults(); RefreshFillers(); });
        reset.Margin = new Thickness(0, 6, 0, 0);
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        p.Children.Add(box); p.Children.Add(add); p.Children.Add(reset);
        _root.Children.Add(p);
        _root.Children.Add(new Border { Height = 30 });
    }

    void RefreshFillers()
    {
        _fillers.Children.Clear();
        foreach (var w in FillerWordManager.Words.ToList())
        {
            var word = w;
            var chip = new Button { Content = word + "  ✕", Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(8, 2, 8, 2) };
            chip.Click += (_, _) => { FillerWordManager.RemoveWord(word); RefreshFillers(); };
            _fillers.Children.Add(chip);
        }
    }
}
