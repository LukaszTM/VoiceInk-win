using VoiceInk.Windows.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

/// <summary>Input device, gain, media handling, sounds, sleep prevention and recorder overlay appearance.</summary>
public class AudioPage : UserControl
{
    readonly AudioService _audio = App.Instance.Audio;
    readonly AudioSettings _s = AudioSettings.Current;
    List<AudioDeviceInfo> _devices = new();
    readonly StackPanel _deviceHost = new();
    readonly ProgressBar _meter = new() { Minimum = 0, Maximum = 1, Height = 10, Width = 240, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _active = new() { Foreground = Brushes.Gray, FontSize = 12, Margin = new Thickness(0, 4, 0, 0) };
    Button? _testBtn;
    readonly Action<float> _lvl;
    readonly Action _devChanged;
    readonly Action<string> _notice;

    public AudioPage()
    {
        _lvl = l => _meter.Value = l;
        _devChanged = () => RebuildDevices();
        _notice = m => Dispatcher.BeginInvoke(() => _active.Text = m);

        Content = SaUi.Page(out var root);
        root.Children.Add(SaUi.Title("Audio & Sounds"));

        // ---- input
        var inp = SaUi.Section(root, "Input device", "Choose the microphone. Devices that are unplugged fall back automatically and are picked up again when reconnected.");
        string[] modes = { "default", "custom", "priority" };
        inp.Children.Add(SaUi.Row("Selection", SaUi.Combo(new[] { "System default", "Specific device", "Priority list" }, Math.Max(0, Array.IndexOf(modes, _s.DeviceMode)),
            i => { _s.DeviceMode = modes[i]; Commit(); RebuildDevices(); }, 180), SaUi.Btn("Refresh", RebuildDevices)));
        inp.Children.Add(_deviceHost);
        inp.Children.Add(_active);
        _testBtn = SaUi.Btn("Test microphone", ToggleTest, 130);
        inp.Children.Add(SaUi.Row("Level", _meter, _testBtn));
        inp.Children.Add(SaUi.SliderRow("Input gain", -12, 18, _s.InputGainDb, v => (v >= 0 ? "+" : "") + (int)v + " dB", v => { _s.InputGainDb = v; Commit(); }));
        string[] chans = { "mix", "left", "right" };
        inp.Children.Add(SaUi.Row("Channel", SaUi.Combo(new[] { "Mix all channels", "Left only", "Right only" }, Math.Max(0, Array.IndexOf(chans, _s.Channel)), i => { _s.Channel = chans[i]; Commit(); }, 180)));
        inp.Children.Add(SaUi.Check("Keep the microphone open for instant start (pre-roll buffer)", _s.KeepMicWarm, v => { _s.KeepMicWarm = v; Commit(); }));
        inp.Children.Add(SaUi.SliderRow("Pre-roll", 0, 1000, _s.PreRollMs, v => (int)v + " ms", v => { _s.PreRollMs = (int)v; Commit(); }, 50));
        inp.Children.Add(SaUi.Note("While the microphone is kept open Windows shows the microphone-in-use indicator permanently. Pre-roll prepends the last moments before you pressed the shortcut."));

        // ---- media
        var med = SaUi.Section(root, "While recording", "Reduce interference from music and videos.");
        med.Children.Add(SaUi.Check("Pause playing media (resumed afterwards)", _s.PauseMedia, v => { _s.PauseMedia = v; Commit(); }));
        string[] sys = { "none", "mute", "lower" };
        med.Children.Add(SaUi.Row("System volume", SaUi.Combo(new[] { "Leave unchanged", "Mute", "Lower volume" }, Math.Max(0, Array.IndexOf(sys, _s.SystemAudio)), i => { _s.SystemAudio = sys[i]; Commit(); }, 160)));
        med.Children.Add(SaUi.SliderRow("Lower to", 0, 80, _s.LowerToPercent, v => (int)v + " %", v => { _s.LowerToPercent = (int)v; Commit(); }, 5));
        med.Children.Add(SaUi.SliderRow("Resume delay", 0, 2000, _s.ResumeDelayMs, v => (int)v + " ms", v => { _s.ResumeDelayMs = (int)v; Commit(); }, 50));
        med.Children.Add(SaUi.Check("Prevent the PC from sleeping while recording", _s.PreventSleep, v => { _s.PreventSleep = v; Commit(); }));

        // ---- sounds
        var snd = SaUi.Section(root, "Sounds");
        snd.Children.Add(SaUi.Check("Play start / stop sounds", App.Instance.Settings.SoundFeedback, v => { App.Instance.Settings.SoundFeedback = v; App.Instance.Settings.Save(); }));
        AddSoundRow(snd, "Start sound", _s.StartSound, "start");
        AddSoundRow(snd, "Stop sound", _s.StopSound, "stop");
        snd.Children.Add(SaUi.SliderRow("Volume", 0, 100, _s.SoundVolume, v => (int)v + " %", v => { _s.SoundVolume = (int)v; Commit(); }, 5));

        BuildOverlaySection(root);

        RebuildDevices();
        Loaded += (_, _) =>
        {
            _audio.TestLevel -= _lvl; _audio.DevicesChanged -= _devChanged; _audio.Notice -= _notice;
            _audio.TestLevel += _lvl; _audio.DevicesChanged += _devChanged; _audio.Notice += _notice;
            RebuildDevices();
        };
        Unloaded += (_, _) =>
        {
            _audio.StopTest();
            _testBtn!.Content = Loc.T("Test microphone"); _meter.Value = 0;
            _audio.TestLevel -= _lvl; _audio.DevicesChanged -= _devChanged; _audio.Notice -= _notice;
        };
    }

    void Commit() { _s.Save(); _audio.ApplySettings(); }

    void ToggleTest()
    {
        if (_audio.IsTesting) { _audio.StopTest(); _testBtn!.Content = Loc.T("Test microphone"); _meter.Value = 0; return; }
        try { _audio.StartTest(); _testBtn!.Content = Loc.T("Stop test"); }
        catch (Exception ex) { _active.Text = Loc.T("Cannot open microphone: ") + ex.Message; }
    }

    // ------------------------------------------------------------------ devices

    void RebuildDevices()
    {
        _devices = AudioDevices.ListCapture();
        _deviceHost.Children.Clear();
        if (_s.DeviceMode == "custom")
        {
            var names = _devices.Select(d => d.Name + (d.IsDefault ? Loc.T(" (default)") : "")).ToList();
            int idx = _devices.FindIndex(d => d.Id == _s.DeviceId);
            if (idx < 0 && _s.DeviceId != "") { names.Add((_s.DeviceName == "" ? Loc.T("Saved device") : _s.DeviceName) + Loc.T(" (unavailable)")); idx = names.Count - 1; }
            _deviceHost.Children.Add(SaUi.Row("Device", SaUi.Combo(names, idx, i =>
            {
                if (i >= _devices.Count) return;
                _s.DeviceId = _devices[i].Id; _s.DeviceName = _devices[i].Name; Commit();
            }, 340)));
        }
        else if (_s.DeviceMode == "priority")
        {
            _deviceHost.Children.Add(SaUi.Note("The first connected device in this list is used; otherwise the system default."));
            for (int i = 0; i < _s.Priority.Count; i++)
            {
                int k = i;
                var p = _s.Priority[i];
                bool avail = _devices.Any(d => d.Id == p.Id);
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
                row.Children.Add(new TextBlock { Text = $"{i + 1}.", Width = 24, VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(new TextBlock { Text = p.Name + (avail ? "" : Loc.T("  (not connected)")), Width = 320, VerticalAlignment = VerticalAlignment.Center, Foreground = avail ? SystemColors.ControlTextBrush : Brushes.Gray, TextTrimming = TextTrimming.CharacterEllipsis });
                row.Children.Add(SaUi.Btn("▲", () => Move(k, -1), 30));
                row.Children.Add(SaUi.Btn("▼", () => Move(k, 1), 30));
                row.Children.Add(SaUi.Btn("Remove", () => { _s.Priority.RemoveAt(k); Commit(); RebuildDevices(); }));
                _deviceHost.Children.Add(row);
            }
            var addable = _devices.Where(d => _s.Priority.All(p => p.Id != d.Id)).ToList();
            if (addable.Count > 0)
            {
                var combo = SaUi.Combo(addable.Select(d => d.Name).ToList(), 0, _ => { }, 320);
                _deviceHost.Children.Add(SaUi.Row("Add device", combo, SaUi.Btn("Add", () =>
                {
                    if (combo.SelectedIndex < 0) return;
                    var d = addable[combo.SelectedIndex];
                    _s.Priority.Add(new AudioDevicePref { Id = d.Id, Name = d.Name });
                    Commit(); RebuildDevices();
                })));
            }
        }
        var def = _devices.FirstOrDefault(d => d.IsDefault);
        _active.Text = _audio.ActiveDeviceName != null ? Loc.F("Active: {0}", _audio.ActiveDeviceName) : def != null ? Loc.F("System default: {0}", def.Name) : Loc.T("No microphone detected");
    }

    void Move(int i, int d)
    {
        int j = i + d;
        if (j < 0 || j >= _s.Priority.Count) return;
        (_s.Priority[i], _s.Priority[j]) = (_s.Priority[j], _s.Priority[i]);
        Commit(); RebuildDevices();
    }

    // ------------------------------------------------------------------ sounds

    void AddSoundRow(Panel parent, string label, SoundChoice c, string tag)
    {
        var names = new List<string> { Loc.T("None") };
        names.AddRange(SoundManager.BuiltIns.Select(b => Loc.T(b.Name)));
        names.Add(Loc.T("Custom file..."));
        int Index() => c.Kind == "none" ? 0 : c.Kind == "custom" ? names.Count - 1 : 1 + Math.Max(0, Array.FindIndex(SoundManager.BuiltIns, b => b.Id == c.Name));
        var fileLbl = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.Gray, MaxWidth = 200, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 8, 0) };
        void ShowFile() => fileLbl.Text = c.Kind == "custom" ? System.IO.Path.GetFileName(c.Path) : "";
        ComboBox? combo = null;
        combo = SaUi.Combo(names, Index(), i =>
        {
            if (i == 0) c.Kind = "none";
            else if (i == names.Count - 1)
            {
                var dlg = new OpenFileDialog { Filter = Loc.T("Audio files") + "|*.wav;*.mp3;*.m4a;*.aac;*.wma;*.aiff;*.flac|" + Loc.T("All files") + "|*.*" };
                if (dlg.ShowDialog() == true)
                {
                    try { c.Path = SoundManager.Import(dlg.FileName, tag + "-sound"); c.Kind = "custom"; }
                    catch (Exception ex) { MessageBox.Show(Loc.T("Cannot use this file: ") + ex.Message, "VoiceInk"); }
                }
                combo!.SelectedIndex = Index();
            }
            else { c.Kind = "builtin"; c.Name = SoundManager.BuiltIns[i - 1].Id; }
            ShowFile(); Commit();
        }, 150);
        ShowFile();
        parent.Children.Add(SaUi.Row(label, combo, SaUi.Btn("Preview", () => SoundManager.Play(c)), fileLbl));
    }

    // ------------------------------------------------------------------ overlay

    void BuildOverlaySection(Panel root)
    {
        var r = RecorderSettings.Current;
        var sec = SaUi.Section(root, "Recorder overlay", "The small pill shown while recording and processing. It never takes keyboard focus.");
        string[] pos = { "bottom", "top", "cursor" };
        sec.Children.Add(SaUi.Row("Position", SaUi.Combo(new[] { "Bottom of screen", "Top of screen", "Near mouse cursor" }, Math.Max(0, Array.IndexOf(pos, r.Position)), i => { r.Position = pos[i]; r.Save(); }, 180)));

        var screens = new List<string> { Loc.T("Screen of the active window"), Loc.T("Screen with the mouse cursor"), Loc.T("Primary screen") };
        var all = System.Windows.Forms.Screen.AllScreens;
        for (int i = 0; i < all.Length; i++) screens.Add(Loc.F("Display {0}", i + 1) + (all[i].Primary ? Loc.T(" (primary)") : "") + $" - {all[i].Bounds.Width}x{all[i].Bounds.Height}");
        int sel = r.Screen switch { "cursor" => 1, "primary" => 2, "index" => 3 + Math.Clamp(r.ScreenIndex, 0, all.Length - 1), _ => 0 };
        sec.Children.Add(SaUi.Row("Screen", SaUi.Combo(screens, sel, i =>
        {
            if (i == 0) r.Screen = "active"; else if (i == 1) r.Screen = "cursor"; else if (i == 2) r.Screen = "primary";
            else { r.Screen = "index"; r.ScreenIndex = i - 3; }
            r.Save();
        }, 300)));
        sec.Children.Add(SaUi.SliderRow("Distance from edge", 0, 200, r.OffsetPx, v => (int)v + " px", v => { r.OffsetPx = (int)v; r.Save(); }, 4));
        sec.Children.Add(SaUi.SliderRow("Opacity", 40, 100, r.OpacityPercent, v => (int)v + " %", v => { r.OpacityPercent = (int)v; r.Save(); }, 2));
        sec.Children.Add(SaUi.Check("Show audio visualizer", r.ShowVisualizer, v => { r.ShowVisualizer = v; r.Save(); }));
        sec.Children.Add(SaUi.Check("Show timer", r.ShowTimer, v => { r.ShowTimer = v; r.Save(); }));
        sec.Children.Add(SaUi.Check("Show mode name", r.ShowModeName, v => { r.ShowModeName = v; r.Save(); }));
        sec.Children.Add(SaUi.Check("Show cancel button", r.ShowCancelButton, v => { r.ShowCancelButton = v; r.Save(); }));
        sec.Children.Add(SaUi.Check("Show live text preview while recording (local models; uses more CPU)", r.LivePreview, v => { r.LivePreview = v; r.Save(); }));
        sec.Children.Add(SaUi.Row("", SaUi.Btn("Preview overlay", () => OverlayWindow.Instance?.Preview(), 130)));
    }
}
