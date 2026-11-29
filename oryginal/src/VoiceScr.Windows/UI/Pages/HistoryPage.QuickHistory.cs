using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

/// <summary>
/// Quick history popup (port of QuickHistoryController): a small window listing the latest dictations;
/// click / Enter copies the item, Esc closes. Call <see cref="Toggle"/> from a shortcut.
/// </summary>
public sealed class QuickHistoryWindow : Window
{
    static QuickHistoryWindow? _instance;

    public static void Toggle()
    {
        if (_instance != null) { _instance.Close(); return; }
        _instance = new QuickHistoryWindow();
        _instance.Closed += (_, _) => _instance = null;
        _instance.Show();
        _instance.Activate();
    }

    readonly ListBox _list = new() { BorderThickness = new Thickness(0), Margin = new Thickness(0) };
    readonly TextBox _search = new() { Margin = new Thickness(8), Padding = new Thickness(4) };

    QuickHistoryWindow()
    {
        Title = Loc.T("Recent dictations");
        Width = 420; Height = 380;
        WindowStyle = WindowStyle.ToolWindow; Topmost = true; ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        var wa = SystemParameters.WorkArea;
        Left = wa.Right - Width - 16; Top = wa.Bottom - Height - 16;
        ThemeService.Style(this);

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(_search);
        Grid.SetRow(_list, 1); grid.Children.Add(_list);
        var hint = UiKit.Muted("Click or press Enter to copy  ·  Esc to close"); hint.Margin = new Thickness(8, 4, 8, 6);
        Grid.SetRow(hint, 2); grid.Children.Add(hint);
        Content = grid;

        _search.TextChanged += (_, _) => Fill();
        _list.MouseUp += (_, _) => CopySelected();
        _list.KeyDown += (_, e) => { if (e.Key == Key.Enter) CopySelected(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); else if (e.Key == Key.Down && _search.IsFocused && _list.Items.Count > 0) { _list.SelectedIndex = 0; (_list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus(); } };
        Deactivated += (_, _) => { if (IsVisible) Close(); };
        Fill();
        Loaded += (_, _) => _search.Focus();
    }

    void Fill()
    {
        var q = _search.Text.Trim();
        _list.Items.Clear();
        foreach (var e in App.Instance.History.Items.Where(x => q.Length == 0 || x.Text.Contains(q, StringComparison.CurrentCultureIgnoreCase)).Take(30))
        {
            var sp = new StackPanel { Margin = new Thickness(4, 3, 4, 3), Tag = e };
            var t = UiKit.Text(e.Preview); t.MaxHeight = 40; t.TextTrimming = TextTrimming.CharacterEllipsis;
            sp.Children.Add(t);
            sp.Children.Add(UiKit.Muted(e.TimeText));
            _list.Items.Add(new ListBoxItem { Content = sp });
        }
    }

    void CopySelected()
    {
        if ((_list.SelectedItem as ListBoxItem)?.Content is FrameworkElement { Tag: HistoryEntry e })
        {
            UiKit.Copy(e.Text);
            Close();
        }
    }
}
