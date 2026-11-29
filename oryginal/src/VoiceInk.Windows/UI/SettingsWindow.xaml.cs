using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI;

public partial class SettingsWindow : Window
{
    static readonly Dictionary<string, string> Languages = new()
    {
        ["auto"] = "Auto-detect", ["en"] = "English", ["pl"] = "Polski", ["de"] = "Deutsch", ["es"] = "Espanol",
        ["fr"] = "Francais", ["it"] = "Italiano", ["pt"] = "Portugues", ["nl"] = "Nederlands", ["uk"] = "Ukrainian",
        ["ru"] = "Russian", ["cs"] = "Cestina", ["sv"] = "Svenska", ["tr"] = "Turkce", ["ja"] = "Japanese",
        ["zh"] = "Chinese", ["ko"] = "Korean",
    };

    static readonly (string Name, string Url, string Model)[] Presets =
    {
        ("OpenAI", "https://api.openai.com/v1", "gpt-4o-mini"),
        ("Groq", "https://api.groq.com/openai/v1", "llama-3.3-70b-versatile"),
        ("OpenRouter", "https://openrouter.ai/api/v1", "openai/gpt-4o-mini"),
        ("Ollama (local)", "http://localhost:11434/v1", "llama3.2"),
        ("LM Studio (local)", "http://localhost:1234/v1", "local-model"),
        ("Custom", "", ""),
    };

    readonly AppSettings _s = App.Instance.Settings;
    bool _loading = true;
    readonly Dictionary<string, (Button Btn, ProgressBar Bar)> _rows = new();

    public SettingsWindow()
    {
        InitializeComponent();
        TranslateTree(this);
        if (HistoryList.View is GridView gv) foreach (var col in gv.Columns) if (col.Header is string h) col.Header = Loc.T(h);
        LanguageBox.ItemsSource = Languages.ToDictionary(k => k.Key, v => Loc.T(v.Value));
        PresetBox.ItemsSource = Presets.Select(p => p.Name).ToList();
        Load();
        BuildModelRows();
        HistoryList.ItemsSource = App.Instance.History.Items;
        Closing += (_, _) => { Collect(); };
        _loading = false;
    }

    /// <summary>Translates the static XAML texts (headers, labels, buttons) with Loc.T.</summary>
    static void TranslateTree(DependencyObject o)
    {
        switch (o)
        {
            case TabItem ti when ti.Header is string h: ti.Header = Loc.T(h); break;
            case TextBlock tb when !string.IsNullOrEmpty(tb.Text): tb.Text = Loc.T(tb.Text); break;
            case ContentControl cc when cc.Content is string c: cc.Content = Loc.T(c); break;
        }
        foreach (var child in LogicalTreeHelper.GetChildren(o))
            if (child is DependencyObject d) TranslateTree(d);
    }

    void Load()
    {
        UpdateHotkeyText();
        ModeBox.SelectedIndex = _s.HotkeyHold ? 0 : 1;
        LanguageBox.SelectedValue = _s.Language;
        FillersCheck.IsChecked = _s.RemoveFillers;
        RestoreClipCheck.IsChecked = _s.RestoreClipboard;
        SoundCheck.IsChecked = _s.SoundFeedback;
        StatsText.Text = Loc.F("Dictated so far: {0} words in {1} recordings.", App.Instance.History.TotalWords, App.Instance.History.Items.Count);

        VocabBox.Text = string.Join("\r\n", _s.Vocabulary);
        ReplaceBox.Text = string.Join("\r\n", _s.Replacements.Select(r => $"{r.Original} => {r.Replacement_}"));

        EnhanceCheck.IsChecked = _s.EnhanceEnabled;
        UrlBox.Text = _s.ApiBaseUrl;
        ApiModelBox.Text = _s.ApiModel;
        KeyBox.Password = _s.ApiKey;
        var idx = Array.FindIndex(Presets, p => p.Url == _s.ApiBaseUrl);
        PresetBox.SelectedIndex = idx >= 0 ? idx : Presets.Length - 1;
        RefreshPrompts(_s.ActivePromptId);
    }

    void Collect()
    {
        _s.HotkeyHold = ModeBox.SelectedIndex == 0;
        _s.Language = LanguageBox.SelectedValue as string ?? "auto";
        _s.RemoveFillers = FillersCheck.IsChecked == true;
        _s.RestoreClipboard = RestoreClipCheck.IsChecked == true;
        _s.SoundFeedback = SoundCheck.IsChecked == true;

        _s.Vocabulary = VocabBox.Text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        _s.Replacements = ReplaceBox.Text.Split('\n').Select(l => l.Trim())
            .Select(l => l.Split("=>", 2)).Where(p => p.Length == 2 && p[0].Trim().Length > 0)
            .Select(p => new Replacement { Original = p[0].Trim(), Replacement_ = p[1].Trim() }).ToList();

        _s.EnhanceEnabled = EnhanceCheck.IsChecked == true;
        _s.ApiBaseUrl = UrlBox.Text.Trim();
        _s.ApiModel = ApiModelBox.Text.Trim();
        _s.ApiKey = KeyBox.Password;
        if (PromptBox.SelectedItem is PromptEntry p)
        {
            _s.ActivePromptId = p.Id;
            // edits to custom prompts are saved in place; built-in ones are read-only
            var custom = _s.CustomPrompts.FirstOrDefault(c => c.Id == p.Id);
            if (custom != null) { custom.Title = PromptTitleBox.Text.Trim(); custom.Text = PromptTextBox.Text; }
        }
        App.Instance.ApplyHotkeySettings();
        _s.Save();
    }

    // ---------- hotkey ----------
    void UpdateHotkeyText() => HotkeyText.Text = HotkeyService.KeyName(_s.HotkeyVk);

    void ChangeHotkey_Click(object sender, RoutedEventArgs e)
    {
        ChangeHotkeyBtn.IsEnabled = false;
        HotkeyText.Text = Loc.T("Press a key...");
        App.Instance.Hotkey.CaptureNextKey(vk =>
        {
            Dispatcher.Invoke(() =>
            {
                _s.HotkeyVk = vk;
                UpdateHotkeyText();
                ChangeHotkeyBtn.IsEnabled = true;
                Collect();
            });
        });
    }

    // ---------- models ----------
    void BuildModelRows()
    {
        ModelsList.Items.Clear();
        _rows.Clear();
        foreach (var m in ModelManager.Models)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = $"{m.Display}  ({m.Size})", FontWeight = m.Name == _s.ModelName ? FontWeights.Bold : FontWeights.SemiBold });
            info.Children.Add(new TextBlock { Text = m.Description, Foreground = System.Windows.Media.Brushes.Gray });
            var bar = new ProgressBar { Height = 4, Maximum = 1, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) };
            info.Children.Add(bar);
            grid.Children.Add(info);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var model = m;
            if (ModelManager.IsDownloaded(m.Name))
            {
                var use = new Button { Content = m.Name == _s.ModelName ? Loc.T("In use") : Loc.T("Use"), IsEnabled = m.Name != _s.ModelName };
                use.Click += (_, _) => { _s.ModelName = model.Name; _s.Save(); BuildModelRows(); };
                var del = new Button { Content = Loc.T("Delete") };
                del.Click += (_, _) => { ModelManager.Delete(model.Name); BuildModelRows(); };
                buttons.Children.Add(use);
                buttons.Children.Add(del);
            }
            else
            {
                var dl = new Button { Content = Loc.T("Download") };
                dl.Click += async (_, _) => await DownloadAsync(model.Name, dl, bar);
                buttons.Children.Add(dl);
            }
            Grid.SetColumn(buttons, 1);
            grid.Children.Add(buttons);
            ModelsList.Items.Add(new Border { BorderBrush = System.Windows.Media.Brushes.LightGray, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 0, 0, 6), Child = grid });
        }
    }

    async System.Threading.Tasks.Task DownloadAsync(string name, Button btn, ProgressBar bar)
    {
        btn.IsEnabled = false;
        bar.Visibility = Visibility.Visible;
        try
        {
            await ModelManager.DownloadAsync(name, new Progress<double>(p => bar.Value = p));
            if (!ModelManager.IsDownloaded(_s.ModelName)) _s.ModelName = name;
            _s.Save();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Loc.T("Download failed"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        BuildModelRows();
    }

    // ---------- enhancement ----------
    void RefreshPrompts(Guid select)
    {
        var all = Prompts.All(_s).ToList();
        PromptBox.ItemsSource = all;
        PromptBox.SelectedItem = all.FirstOrDefault(p => p.Id == select) ?? all[0];
    }

    void Preset_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || PresetBox.SelectedIndex < 0) return;
        var p = Presets[PresetBox.SelectedIndex];
        if (p.Name == "Custom") return;
        UrlBox.Text = p.Url;
        ApiModelBox.Text = p.Model;
    }

    void Prompt_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (PromptBox.SelectedItem is not PromptEntry p) return;
        bool builtIn = Prompts.BuiltIn.Any(b => b.Id == p.Id);
        PromptTitleBox.Text = p.Title;
        PromptTextBox.Text = p.Text;
        PromptTitleBox.IsReadOnly = PromptTextBox.IsReadOnly = builtIn;
        DeletePromptBtn.IsEnabled = !builtIn;
    }

    void NewPrompt_Click(object sender, RoutedEventArgs e)
    {
        var title = PromptTitleBox.Text.Trim();
        if (title.Length == 0 || Prompts.BuiltIn.Any(b => b.Title == title)) title = Loc.T("Custom prompt ") + (_s.CustomPrompts.Count + 1);
        var p = new PromptEntry { Title = title, Text = PromptTextBox.Text };
        _s.CustomPrompts.Add(p);
        RefreshPrompts(p.Id);
    }

    void DeletePrompt_Click(object sender, RoutedEventArgs e)
    {
        if (PromptBox.SelectedItem is PromptEntry p && _s.CustomPrompts.Remove(p))
            RefreshPrompts(Prompts.DefaultId);
    }

    async void Test_Click(object sender, RoutedEventArgs e)
    {
        Collect();
        TestResult.Text = Loc.T("Testing...");
        try
        {
            var r = await Enhancer.EnhanceAsync("hello world this is a test of voice ink um enhancement", _s);
            TestResult.Text = Loc.T("OK: ") + r;
        }
        catch (Exception ex) { TestResult.Text = ex.Message; }
    }

    // ---------- history ----------
    void CopyHistory_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is HistoryEntry h) Clipboard.SetText(h.Text);
    }

    void ClearHistory_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, Loc.T("Delete all history?"), "VoiceInk", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            App.Instance.History.Clear();
    }
}
