using System.Windows;
using System.Windows.Controls;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

/// <summary>Quick add popup (port of DictionaryQuickAddPanel). Call <see cref="Open"/> from a shortcut, optionally with the selected text.</summary>
public sealed class DictionaryQuickAddWindow : Window
{
    static DictionaryQuickAddWindow? _instance;

    public static void Open(string? prefill = null)
    {
        if (_instance != null) { _instance.Activate(); return; }
        _instance = new DictionaryQuickAddWindow(prefill);
        _instance.Closed += (_, _) => _instance = null;
        _instance.Show();
        _instance.Activate();
    }

    DictionaryQuickAddWindow(string? prefill)
    {
        Title = Loc.T("Add to dictionary");
        Width = 380; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Topmost = true;
        ThemeService.Style(this);
        var word = new TextBox { Text = prefill?.Trim() ?? "", Padding = new Thickness(4), Margin = new Thickness(0, 2, 0, 8) };
        var repl = new TextBox { Padding = new Thickness(4), Margin = new Thickness(0, 2, 0, 8) };
        var msg = UiKit.Muted("");
        void Save()
        {
            if (string.IsNullOrWhiteSpace(word.Text)) return;
            if (string.IsNullOrWhiteSpace(repl.Text)) { if (DictionaryService.AddWords(word.Text) == 0) { msg.Text = Loc.T("Already in the dictionary."); return; } }
            else { var err = DictionaryService.AddRule(word.Text, repl.Text); if (err != null) { msg.Text = Loc.T(err); return; } }
            Close();
        }
        word.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Save(); };
        repl.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Save(); };
        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                UiKit.Text("Word or phrase"), word,
                UiKit.Text("Replace with (optional; leave empty to add as vocabulary)"), repl,
                msg, UiKit.Row(UiKit.Btn("Add", Save, true), UiKit.Btn("Cancel", Close)),
            }
        };
        Loaded += (_, _) => { word.Focus(); word.SelectAll(); };
    }
}
