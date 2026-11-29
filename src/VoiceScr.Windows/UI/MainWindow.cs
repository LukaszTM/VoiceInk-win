using VoiceScr.Windows.Core;
using System;
using System.Windows;
using System.Windows.Controls;
using VoiceScr.Windows.UI.Pages;

namespace VoiceScr.Windows.UI;

/// <summary>Main app window: sidebar navigation + pages (each page is a UserControl with a parameterless ctor).</summary>
public sealed class MainWindow : Window
{
    static readonly (string Title, Func<UserControl> Create)[] Pages =
    {
        ("Dashboard", () => new DashboardPage()),
        ("Modes", () => new ModesPage()),
        ("Models", () => new ModelsPage()),
        ("Enhancement", () => new EnhancementPage()),
        ("Assistant", () => new AssistantPage()),
        ("Dictionary", () => new DictionaryPage()),
        ("History", () => new HistoryPage()),
        ("Transcribe audio", () => new AudioImportPage()),
        ("Shortcuts", () => new ShortcutsPage()),
        ("Audio & Sounds", () => new AudioPage()),
        ("Settings", () => new SettingsPage()),
    };

    readonly ListBox _nav = new() { BorderThickness = new Thickness(0), FontSize = 14, Width = 190 };
    readonly ContentControl _host = new();
    readonly UserControl?[] _cache = new UserControl?[Pages.Length];

    public MainWindow()
    {
        Title = "VoiceScr";
        Width = 1000; Height = 680; MinWidth = 760; MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        foreach (var p in Pages)
            _nav.Items.Add(new ListBoxItem { Content = Loc.T(p.Title), Padding = new Thickness(14, 8, 14, 8) });
        _nav.SelectionChanged += (_, _) => Show(_nav.SelectedIndex);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_host, 1);
        grid.Children.Add(_nav);
        grid.Children.Add(_host);
        Content = grid;
        _nav.SelectedIndex = 0;
    }

    void Show(int i)
    {
        if (i < 0) return;
        try { _host.Content = _cache[i] ??= Pages[i].Create(); }
        catch (Exception ex) { _host.Content = new TextBlock { Text = Loc.T("Failed to load page: ") + ex.Message, Margin = new Thickness(24), TextWrapping = TextWrapping.Wrap }; }
    }

    public void NavigateTo(string title)
    {
        for (int i = 0; i < Pages.Length; i++)
            if (Pages[i].Title == title) { _nav.SelectedIndex = i; return; }
    }
}
