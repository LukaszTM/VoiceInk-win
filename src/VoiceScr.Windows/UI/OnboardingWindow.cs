using VoiceScr.Windows.Core;
using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using NAudio.Wave;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI;

/// <summary>First-run guide: welcome, speech model download, microphone test, shortcut intro.</summary>
public sealed class OnboardingWindow : Window
{
    /// <summary>True until the user completes (or skips) the guide once.</summary>
    public static bool ShouldShow() => !DataSettings.Current.OnboardingDone;

    readonly ContentControl _host = new();
    readonly Button _back, _next;
    int _step;
    const int Steps = 5;

    // model step
    ListBox? _models; ProgressBar? _dlBar; TextBlock? _dlText; Button? _dlBtn; CancellationTokenSource? _dlCts;
    // mic step
    WaveInEvent? _mic; ProgressBar? _level; TextBlock? _micText; Button? _micBtn;

    public OnboardingWindow()
    {
        Title = Loc.T("Welcome to VoiceScr");
        Width = 560; Height = 460; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ThemeService.Style(this);

        _back = UiKit.Btn(Loc.T("Back"), () => Go(_step - 1));
        _next = UiKit.Btn(Loc.T("Next"), () => Go(_step + 1), true);
        var skip = UiKit.Btn(Loc.T("Skip"), Finish);
        var footer = new DockPanel { Margin = new Thickness(24, 8, 24, 16), LastChildFill = false };
        var left = new StackPanel { Orientation = Orientation.Horizontal }; left.Children.Add(skip);
        var right = new StackPanel { Orientation = Orientation.Horizontal }; right.Children.Add(_back); right.Children.Add(_next);
        DockPanel.SetDock(left, Dock.Left); DockPanel.SetDock(right, Dock.Right);
        footer.Children.Add(left); footer.Children.Add(right);

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(_host);
        Grid.SetRow(footer, 1); grid.Children.Add(footer);
        Content = grid;
        Closed += (_, _) => { StopMic(); _dlCts?.Cancel(); DataSettings.Current.OnboardingDone = true; DataSettings.Save(); };
        Go(0);
    }

    void Go(int step)
    {
        if (step >= Steps) { Finish(); return; }
        if (step < 0) return;
        StopMic();
        _step = step;
        _host.Content = step switch { 0 => Welcome(), 1 => ModelStep(), 2 => MicStep(), 3 => ShortcutStep(), _ => DoneStep() };
        _back.IsEnabled = step > 0;
        _next.Content = step == Steps - 1 ? Loc.T("Start using VoiceScr") : Loc.T("Next");
    }

    void Finish() { Close(); }

    StackPanel Page(string title, params UIElement[] children)
    {
        var p = new StackPanel { Margin = new Thickness(28, 24, 28, 0) };
        p.Children.Add(UiKit.Text(Loc.F("Step {0} of {1}", _step + 1, Steps), 11, muted: true));
        p.Children.Add(UiKit.Text(title, 24, FontWeights.SemiBold));
        p.Children.Add(new TextBlock { Height = 10 });
        foreach (var c in children) p.Children.Add(c);
        return p;
    }

    UIElement Welcome() => Page(Loc.T("Welcome to VoiceScr"),
        UiKit.Text(Loc.T("Dictate into any app. Hold a key, speak, release, and your words are typed for you. Everything is transcribed on this computer with an offline speech model.")),
        new TextBlock { Height = 10 },
        UiKit.Text(Loc.T("This short guide will help you download a speech model, check your microphone and learn the shortcut.")));

    // ------------------------------------------------------------------ model

    UIElement ModelStep()
    {
        _models = new ListBox { Height = 190 };
        foreach (var m in ModelManager.Models)
        {
            var tb = UiKit.Text($"{m.Display}  ({m.Size})  -  {m.Description}" + (ModelManager.IsDownloaded(m.Name) ? Loc.T("   [downloaded]") : ""), wrap: false);
            _models.Items.Add(new ListBoxItem { Content = tb, Tag = m.Name, Padding = new Thickness(6) });
        }
        var cur = App.Instance.Settings.ModelName;
        var idx = Array.FindIndex(ModelManager.Models, m => m.Name == cur);
        _models.SelectedIndex = idx >= 0 ? idx : Array.FindIndex(ModelManager.Models, m => m.Name == "ggml-base");
        _dlBar = new ProgressBar { Height = 8, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 8, 0, 4) };
        _dlText = UiKit.Muted(Loc.T("Base is a good start. You can download more models later."));
        _dlBtn = UiKit.Btn(Loc.T("Download and use"), () => _ = DownloadAsync(), true);
        _models.SelectionChanged += (_, _) => UpdateModelButton();
        UpdateModelButton();
        return Page(Loc.T("Choose a speech model"), _models, _dlBar, _dlText, UiKit.Row(_dlBtn));
    }

    string? SelectedModel => (_models?.SelectedItem as ListBoxItem)?.Tag as string;

    void UpdateModelButton()
    {
        var m = SelectedModel;
        if (m == null || _dlBtn == null) return;
        _dlBtn.Content = ModelManager.IsDownloaded(m) ? Loc.T("Use this model") : Loc.T("Download and use");
    }

    async System.Threading.Tasks.Task DownloadAsync()
    {
        var m = SelectedModel; if (m == null || _dlBtn == null || _dlBar == null || _dlText == null) return;
        try
        {
            if (!ModelManager.IsDownloaded(m))
            {
                _dlBtn.IsEnabled = false; _next.IsEnabled = false; _back.IsEnabled = false;
                _dlCts = new CancellationTokenSource();
                _dlText.Text = Loc.T("Downloading...");
                await ModelManager.DownloadAsync(m, new Progress<double>(p => { _dlBar.Value = p; _dlText.Text = Loc.F("Downloading... {0}%", (p * 100).ToString("0")); }), _dlCts.Token);
            }
            App.Instance.Settings.ModelName = m; App.Instance.Settings.Save();
            _dlText.Text = Loc.T("Ready. This model is now selected.");
            _dlBar.Value = 1;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _dlText.Text = Loc.T("Download failed: ") + ex.Message; DataLog.Write("Onboarding download: " + ex.Message); }
        finally { _dlBtn.IsEnabled = true; _next.IsEnabled = true; _back.IsEnabled = _step > 0; UpdateModelButton(); }
    }

    // ------------------------------------------------------------------ microphone

    UIElement MicStep()
    {
        int n = 0; try { n = WaveInEvent.DeviceCount; } catch { }
        _level = new ProgressBar { Height = 14, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 10, 0, 6) };
        _micText = UiKit.Muted(n == 0 ? Loc.T("No microphone was found. Connect one and try again.") : Loc.T("Default microphone: ") + WaveInEvent.GetCapabilities(0).ProductName);
        _micBtn = UiKit.Btn(Loc.T("Start test"), ToggleMic, true); _micBtn.IsEnabled = n > 0;
        return Page(Loc.T("Test your microphone"), UiKit.Text(Loc.T("Press Start test and say a few words. The bar should move when you speak.")), _level, _micText, UiKit.Row(_micBtn));
    }

    void ToggleMic()
    {
        if (_mic != null) { StopMic(); return; }
        try
        {
            _mic = new WaveInEvent { WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 60 };
            _mic.DataAvailable += (_, e) =>
            {
                double sum = 0; int n = e.BytesRecorded / 2;
                for (int i = 0; i < n; i++) { short v = BitConverter.ToInt16(e.Buffer, i * 2); sum += v * (double)v; }
                var rms = n > 0 ? Math.Sqrt(sum / n) / 32768.0 : 0;
                Dispatcher.BeginInvoke((Action)(() => { if (_level != null) _level.Value = Math.Min(1, rms * 8); }));
            };
            _mic.StartRecording();
            _micBtn!.Content = Loc.T("Stop test"); _micText!.Text = Loc.T("Listening...");
        }
        catch (Exception ex) { _micText!.Text = Loc.T("Cannot open the microphone: ") + ex.Message; StopMic(); }
    }

    void StopMic()
    {
        try { _mic?.StopRecording(); _mic?.Dispose(); } catch { }
        _mic = null;
        if (_micBtn != null) _micBtn.Content = Loc.T("Start test");
        if (_level != null) _level.Value = 0;
    }

    // ------------------------------------------------------------------ shortcut

    UIElement ShortcutStep()
    {
        var s = App.Instance.Settings;
        string key;
        try { key = ((System.Windows.Forms.Keys)s.HotkeyVk).ToString(); } catch { key = Loc.T("the shortcut key"); }
        var how = s.HotkeyHold ? Loc.F("Hold {0}, speak, then release. For longer texts tap {0} once, speak freely, and tap it again to finish.", key) : Loc.F("Press {0} to start, speak, then press it again to stop.", key);
        return Page(Loc.T("Your shortcut"), UiKit.Text(how, 16, FontWeights.SemiBold),
            new TextBlock { Height = 10 },
            UiKit.Text(Loc.T("VoiceScr pastes the text where your cursor is. You can change the shortcut, add modes and turn on AI enhancement from the Shortcuts, Modes and Enhancement pages.")));
    }

    UIElement DoneStep() => Page(Loc.T("You are all set"),
        UiKit.Text(Loc.T("VoiceScr lives in the system tray. Open it any time from the tray icon. Statistics, history and your dictionary are available in the main window.")));
}
