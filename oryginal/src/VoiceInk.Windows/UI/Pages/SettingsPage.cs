using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

/// <summary>General settings, backup/restore, diagnostics and reset.</summary>
public class SettingsPage : UserControl
{
    public static readonly (string Code, string Name)[] Languages =
    {
        ("auto", "Auto-detect"), ("en", "English"), ("es", "Spanish"), ("fr", "French"), ("de", "German"), ("it", "Italian"),
        ("pt", "Portuguese"), ("nl", "Dutch"), ("pl", "Polish"), ("ru", "Russian"), ("uk", "Ukrainian"), ("tr", "Turkish"),
        ("ar", "Arabic"), ("hi", "Hindi"), ("ja", "Japanese"), ("ko", "Korean"), ("zh", "Chinese"), ("sv", "Swedish"),
        ("da", "Danish"), ("fi", "Finnish"), ("no", "Norwegian"), ("cs", "Czech"), ("el", "Greek"), ("he", "Hebrew"),
        ("id", "Indonesian"), ("vi", "Vietnamese"), ("th", "Thai"), ("ro", "Romanian"), ("hu", "Hungarian"),
    };

    readonly TextBlock _status = UiKit.Muted("");
    readonly TextBox _diag = new() { IsReadOnly = true, TextWrapping = TextWrapping.NoWrap, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 11, MinHeight = 200, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };

    public SettingsPage()
    {
        var s = App.Instance.Settings;
        var ds = DataSettings.Current;
        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 24), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
        root.Children.Add(UiKit.Title(Loc.T("Settings")));
        root.Children.Add(new TextBlock { Height = 10 });

        // ---- General
        var login = new CheckBox { Content = Loc.T("Launch VoiceInk when I sign in to Windows"), IsChecked = StartupService.IsEnabled };
        login.Click += (_, _) => StartupService.Set(login.IsChecked == true);
        var minimized = new CheckBox { Content = Loc.T("Start minimized to the tray"), IsChecked = ds.StartMinimized };
        minimized.Click += (_, _) => { ds.StartMinimized = minimized.IsChecked == true; DataSettings.Save(); };
        var lang = new ComboBox { Width = 220, DisplayMemberPath = "Name", SelectedValuePath = "Code", ItemsSource = Languages.Select(l => new { l.Code, Name = Loc.T(l.Name) }).ToList(), SelectedValue = s.Language };
        if (lang.SelectedIndex < 0) lang.SelectedIndex = 0;
        lang.SelectionChanged += (_, _) => { if (lang.SelectedValue is string c) { s.Language = c; s.Save(); } };
        var theme = new ComboBox { Width = 220 };
        theme.Items.Add(Loc.T("Follow Windows")); theme.Items.Add(Loc.T("Light")); theme.Items.Add(Loc.T("Dark"));
        theme.SelectedIndex = ds.Theme switch { "light" => 1, "dark" => 2, _ => 0 };
        theme.SelectionChanged += (_, _) =>
        {
            ds.Theme = theme.SelectedIndex switch { 1 => "light", 2 => "dark", _ => "system" };
            DataSettings.Save(); ThemeService.Apply();
        };
        // interface language (applied after a restart)
        var ui = new ComboBox { Width = 220 };
        ui.Items.Add(Loc.T("Auto (follow Windows)")); ui.Items.Add("Polski"); ui.Items.Add("English");
        ui.SelectedIndex = s.UiLanguage switch { "pl" => 1, "en" => 2, _ => 0 };
        var restartNote = UiKit.Muted(Loc.T("Restart required"));
        restartNote.Visibility = Visibility.Collapsed;
        var restartBtn = UiKit.Btn(Loc.T("Restart now"), RestartApp);
        restartBtn.Visibility = Visibility.Collapsed;
        ui.SelectionChanged += (_, _) =>
        {
            s.UiLanguage = ui.SelectedIndex switch { 1 => "pl", 2 => "en", _ => "auto" };
            s.Save();
            restartNote.Visibility = restartBtn.Visibility = Visibility.Visible;
        };
        root.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading(Loc.T("General")), login, minimized,
            UiKit.Row(UiKit.Text(Loc.T("Language") + "  ", wrap: false), lang), UiKit.Row(UiKit.Text(Loc.T("Appearance") + "  ", wrap: false), theme),
            UiKit.Row(UiKit.Text(Loc.T("Interface language") + "  ", wrap: false), ui, restartNote, restartBtn))));

        // ---- Backup
        var includeAudio = new CheckBox { Content = Loc.T("Include saved recordings (can be large)"), IsChecked = false };
        root.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading(Loc.T("Backup and restore")),
            UiKit.Muted(Loc.T("Exports settings, modes, prompts, dictionary, history and other app data into a single zip. API keys are never exported.")),
            includeAudio,
            UiKit.Row(UiKit.Btn(Loc.T("Back up..."), () => Backup(includeAudio.IsChecked == true), true), UiKit.Btn(Loc.T("Restore..."), Restore)))));

        // ---- Diagnostics
        root.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading(Loc.T("Diagnostics")),
            UiKit.Muted(Loc.T("System information and recent log lines to help troubleshoot problems.")),
            UiKit.Row(UiKit.Btn(Loc.T("Show"), ShowDiag), UiKit.Btn(Loc.T("Copy diagnostics"), () => { UiKit.Copy(DiagnosticsService.Collect()); _status.Text = Loc.T("Diagnostics copied to the clipboard."); }),
                UiKit.Btn(Loc.T("Open logs folder"), () => OpenFolder(DataLog.Dir)), UiKit.Btn(Loc.T("Open data folder"), () => OpenFolder(AppSettings.Dir))),
            _diag)));

        // ---- Reset
        root.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading(Loc.T("Reset")),
            UiKit.Muted(Loc.T("Deletes all settings, dictionary, history and recordings. Downloaded models are kept.")),
            UiKit.Row(UiKit.Btn(Loc.T("Reset VoiceInk..."), Reset), UiKit.Btn(Loc.T("Show welcome guide"), () => new OnboardingWindow().Show())))));

        root.Children.Add(_status);
        Content = UiKit.Scroll(root);
    }

    static void RestartApp()
    {
        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
        {
            try { Process.Start(new ProcessStartInfo(exe, "--multi") { UseShellExecute = false }); }
            catch { return; }
        }
        Application.Current.Shutdown();
    }

    void ShowDiag()
    {
        _diag.Text = DiagnosticsService.Collect();
        _diag.Visibility = Visibility.Visible;
    }

    static void OpenFolder(string dir)
    {
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
    }

    void Backup(bool audio)
    {
        var d = new SaveFileDialog { Filter = Loc.T("VoiceInk backup") + " (*.zip)|*.zip", FileName = $"VoiceInk-backup-{DateTime.Now:yyyyMMdd}.zip" };
        if (d.ShowDialog() != true) return;
        _status.Text = BackupService.Export(d.FileName, audio);
    }

    void Restore()
    {
        var d = new OpenFileDialog { Filter = Loc.T("VoiceInk backup") + " (*.zip)|*.zip" };
        if (d.ShowDialog() != true) return;
        if (!UiKit.Confirm(Loc.T("Restoring replaces your current settings, dictionary and history with the backup. Continue?"))) return;
        try
        {
            _status.Text = BackupService.Import(d.FileName);
            if (UiKit.Confirm(Loc.T("Backup restored. Restart VoiceInk now to apply it?"))) BackupService.Restart();
        }
        catch (Exception ex) { UiKit.Error(Loc.T("Restore failed: ") + ex.Message); }
    }

    void Reset()
    {
        if (!UiKit.Confirm(Loc.T("This permanently deletes all your VoiceInk data (settings, dictionary, history, recordings). Continue?"))) return;
        if (!UiKit.Confirm(Loc.T("Are you sure? This cannot be undone."))) return;
        BackupService.ResetAll();
        UiKit.Info(Loc.T("VoiceInk was reset and will restart."));
        BackupService.Restart();
    }
}
