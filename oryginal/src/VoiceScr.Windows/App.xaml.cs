using System;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using SystemIcons = System.Drawing.SystemIcons;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;
using VoiceScr.Windows.UI;

namespace VoiceScr.Windows;

public partial class App : System.Windows.Application
{
    public static App Instance => (App)Current;

    public AppSettings Settings { get; private set; } = new();
    public HistoryStore History { get; private set; } = null!;
    public ShortcutService Shortcuts { get; private set; } = null!;
    public AudioService Audio { get; private set; } = null!;
    public DictationPipeline Pipeline { get; private set; } = null!;

    /// <summary>Kept for the legacy settings window (single-key capture).</summary>
    public HotkeyService Hotkey => Shortcuts.LegacyHook;

    Mutex? _single;
    System.Windows.Forms.NotifyIcon? _tray;
    OverlayWindow _overlay = null!;
    MainWindow? _main;
    SettingsWindow? _legacySettings;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _single = new Mutex(true, "VoiceScr.Windows.SingleInstance", out bool first);
        if (!first && Array.IndexOf(Environment.GetCommandLineArgs(), "--multi") < 0) { Shutdown(); return; }

        Settings = AppSettings.Load();
        Acceleration.Init();
        StartupService.MigrateOldName();
        History = new HistoryStore();
        Audio = new AudioService();
        Pipeline = new DictationPipeline(Audio);
        _ = TranscriptionService.PrewarmAsync(Settings.ModelName, Settings.Language);
        _overlay = new OverlayWindow();

        Pipeline.Level += l => _overlay.SetLevel(l);
        Pipeline.PreviewText += t => _overlay.Dispatcher.BeginInvoke(() => _overlay.SetPreview(t));
        Pipeline.Error += msg => Notify("VoiceScr", msg);
        Pipeline.StateChanged += (s, msg) =>
        {
            switch (s)
            {
                case PipelineState.Recording: _overlay.ShowState(string.IsNullOrEmpty(msg) || msg == "Default" ? Loc.T("Listening...") : msg, Brushes.Tomato, true); break;
                case PipelineState.Transcribing: _overlay.ShowState(Loc.T("Transcribing..."), Brushes.Orange, false); break;
                case PipelineState.Enhancing: _overlay.ShowState(Loc.T("Enhancing..."), Brushes.MediumPurple, false); break;
                case PipelineState.Idle: _overlay.HideOverlay(); break;
            }
        };

        Shortcuts = new ShortcutService(Settings);
        Shortcuts.ToggleRecord += () => { if (Pipeline.IsRecording) _ = Pipeline.StopAsync(); else Pipeline.Start(); };
        Shortcuts.PushToTalkDown += Pipeline.Start;
        Shortcuts.PushToTalkUp += () => _ = Pipeline.StopAsync();
        Shortcuts.Cancel += Pipeline.Cancel;
        Shortcuts.PasteLast += () => _ = Pipeline.PasteLastAsync();
        Shortcuts.RetryLast += () => _ = Pipeline.RetryAsync();

        BuildTray();
        var args = Environment.GetCommandLineArgs();
        int st = Array.IndexOf(args, "--selftest");
        if (st >= 0 && st + 1 < args.Length) { _ = SelfTestAsync(args[st + 1]); return; }
        bool onboarding = OnboardingWindow.ShouldShow();
        if (onboarding) new OnboardingWindow().Show();
        if (!DataSettings.Current.StartMinimized || onboarding) OpenMain();
    }

    static System.Drawing.Icon AppIcon()
    {
        try { return System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application; }
        catch { return SystemIcons.Application; }
    }

    void BuildTray()
    {
        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add(Loc.T("Open VoiceScr"), null, (_, _) => Dispatcher.Invoke(OpenMain));
        menu.Items.Add(Loc.T("Quick settings"), null, (_, _) => Dispatcher.Invoke(OpenLegacySettings));
        menu.Items.Add(Loc.T("Quit VoiceScr"), null, (_, _) => Dispatcher.Invoke(Quit));
        _tray = new System.Windows.Forms.NotifyIcon
        {
            Icon = AppIcon(), Text = "VoiceScr", Visible = true, ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(OpenMain);
    }

    public void Notify(string title, string text) => _tray?.ShowBalloonTip(3000, title, text, System.Windows.Forms.ToolTipIcon.Info);

    public void OpenMain()
    {
        if (_main == null)
        {
            _main = new MainWindow();
            try
            {
                var ic = AppIcon();
                _main.Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ic.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            }
            catch { }
            _main.Closed += (_, _) => _main = null;
        }
        _main.Show();
        _main.Activate();
    }

    public void OpenSettings() => OpenMain();

    void OpenLegacySettings()
    {
        if (_legacySettings == null)
        {
            _legacySettings = new SettingsWindow();
            _legacySettings.Closed += (_, _) => _legacySettings = null;
        }
        _legacySettings.Show();
        _legacySettings.Activate();
    }

    public void ApplyHotkeySettings()
    {
        Hotkey.Vk = Settings.HotkeyVk;
        Hotkey.Hold = Settings.HotkeyHold;
    }

    /// <summary>Hidden diagnostics: feed a 16 kHz mono 16-bit WAV through the real pipeline after a delay.</summary>
    async System.Threading.Tasks.Task SelfTestAsync(string wavPath)
    {
        try
        {
            await System.Threading.Tasks.Task.Delay(4000); // time to focus the target window
            var b = System.IO.File.ReadAllBytes(wavPath);
            var f = new float[(b.Length - 44) / 2];
            for (int i = 0; i < f.Length; i++) f[i] = BitConverter.ToInt16(b, 44 + i * 2) / 32768f;
            await Pipeline.RunSamplesAsync(f);
            await System.Threading.Tasks.Task.Delay(1500);
        }
        catch (Exception ex) { System.IO.File.WriteAllText(System.IO.Path.Combine(AppSettings.Dir, "selftest-error.txt"), ex.ToString()); }
        Quit();
    }

    void Quit()
    {
        _tray!.Visible = false;
        _tray.Dispose();
        Shortcuts.Dispose();
        Audio.Dispose();
        Shutdown();
    }
}
