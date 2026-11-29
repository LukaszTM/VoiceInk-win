using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

/// <summary>
/// Microphone recording: device selection with hot-plug fallback, gain/channel, optional warm stream + pre-roll buffer,
/// pause/mute of other audio, start/stop sounds and sleep prevention. Start/Stop must be called on the UI thread.
/// </summary>
public sealed class AudioService : IDisposable
{
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
    const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x1, ES_DISPLAY_REQUIRED = 0x2;

    readonly AudioRecorder _rec = new();
    readonly MediaController _media = new();
    readonly Dispatcher _ui;
    readonly object _lock = new();
    readonly List<float> _samples = new();
    readonly List<float> _ring = new();
    const int RingMax = 16000 * 2;

    bool _recording, _testing, _sleepHeld;
    long _lastLevelPost;
    string? _activeDeviceId;

    /// <summary>Live level 0..1 while recording (raised on the UI thread, ~30 Hz).</summary>
    public event Action<float>? Level;
    /// <summary>Live level while the settings page runs a microphone test.</summary>
    public event Action<float>? TestLevel;
    /// <summary>Raised on the UI thread when the device list changes (hot-plug) so UIs can refresh.</summary>
    public event Action? DevicesChanged;
    /// <summary>Human readable info/warnings (device fallback etc.).</summary>
    public event Action<string>? Notice;

    public bool IsRecording => _recording;
    public bool IsTesting => _testing;
    public string? ActiveDeviceName { get; private set; }

    public AudioService()
    {
        _ui = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        _rec.Chunk += OnChunk;
        _rec.Level += OnLevel;
        _rec.Stopped += ex => _ui.BeginInvoke(() => OnCaptureLost(ex));
        AudioDevices.DevicesChanged += () => _ui.BeginInvoke(OnDevicesChanged);
        AudioDevices.StartWatching();
        ApplySettings();
    }

    // ---------------------------------------------------------------- settings

    /// <summary>Re-applies gain/channel/warm-stream/device settings (call after the user changed them).</summary>
    public void ApplySettings()
    {
        var s = AudioSettings.Current;
        _rec.GainLinear = Math.Pow(10, s.InputGainDb / 20.0);
        _rec.Channel = s.Channel;
        if (_recording || _testing) { if (_rec.IsRunning) RestartCapture(false); return; }
        if (s.KeepMicWarm) { try { StartCapture(); } catch { } }
        else { _rec.Stop(); lock (_lock) _ring.Clear(); }
    }

    void StartCapture()
    {
        var s = AudioSettings.Current;
        var dev = AudioDevices.Resolve(s, out bool fellBack);
        if (dev == null) throw new InvalidOperationException(Loc.T("No microphone found."));
        if (_rec.IsRunning && _rec.DeviceId == dev.ID) { dev.Dispose(); return; }
        if (fellBack) Notice?.Invoke(Loc.F("Preferred microphone unavailable, using {0}", dev.FriendlyName));
        _rec.GainLinear = Math.Pow(10, s.InputGainDb / 20.0);
        _rec.Channel = s.Channel;
        string name = dev.FriendlyName;
        _rec.Start(dev); // recorder takes ownership of dev
        _activeDeviceId = _rec.DeviceId;
        ActiveDeviceName = name;
    }

    void RestartCapture(bool announce)
    {
        try
        {
            _rec.Stop();
            string? before = ActiveDeviceName;
            StartCapture();
            if (announce && before != ActiveDeviceName) Raise(Notice, Loc.F("Switched microphone to {0}", ActiveDeviceName));
        }
        catch (Exception ex)
        {
            Raise(Notice, Loc.T("Microphone unavailable: ") + ex.Message);
        }
    }

    static void Raise(Action<string>? a, string m) { try { a?.Invoke(m); } catch { } }

    void OnDevicesChanged()
    {
        DevicesChanged?.Invoke();
        if (!_rec.IsRunning) return;
        // the preferred device may have appeared (priority) or the current one vanished / default changed
        using var want = AudioDevices.Resolve(AudioSettings.Current, out _);
        if (want != null && want.ID != _rec.DeviceId) RestartCapture(true);
    }

    void OnCaptureLost(Exception? ex)
    {
        if (!_recording && !_testing && !AudioSettings.Current.KeepMicWarm) return;
        RestartCapture(true);
    }

    // ---------------------------------------------------------------- recording

    public void Start(ResolvedConfig cfg)
    {
        if (_recording) return;
        var s = AudioSettings.Current;
        try
        {
            int preRoll = s.KeepMicWarm ? Math.Clamp(s.PreRollMs, 0, 2000) * 16 : 0;
            lock (_lock)
            {
                _samples.Clear();
                if (preRoll > 0 && _rec.IsRunning)
                {
                    int n = Math.Min(preRoll, _ring.Count);
                    _samples.AddRange(_ring.GetRange(_ring.Count - n, n));
                }
            }
            if (!_rec.IsRunning) StartCapture();
            _recording = true;
            _testing = false;

            if (s.PreventSleep) HoldAwake();
            SoundManager.PlayStartIfEnabled();
            _media.Begin(s);
        }
        catch
        {
            _recording = false;
            ReleaseAwake();
            if (!s.KeepMicWarm) _rec.Stop();
            throw;
        }
    }

    /// <summary>Copy of the last <paramref name="maxSamples"/> samples of the recording in progress (empty when not recording).</summary>
    public float[] Snapshot(int maxSamples)
    {
        if (!_recording) return Array.Empty<float>();
        lock (_lock)
        {
            int n = Math.Min(maxSamples, _samples.Count);
            return _samples.GetRange(_samples.Count - n, n).ToArray();
        }
    }

    /// <summary>Stops and returns 16 kHz mono float samples.</summary>
    public float[] Stop()
    {
        if (!_recording) return Array.Empty<float>();
        var s = AudioSettings.Current;
        _recording = false;
        float[] result;
        lock (_lock) { result = _samples.ToArray(); _samples.Clear(); }
        if (!s.KeepMicWarm && !_testing) _rec.Stop();
        ReleaseAwake();
        SoundManager.PlayStopIfEnabled();
        _media.End(s);
        return result;
    }

    // ---------------------------------------------------------------- mic test (settings page)

    public void StartTest()
    {
        if (_recording) return;
        _testing = true;
        try { StartCapture(); }
        catch { _testing = false; throw; }
    }

    public void StopTest()
    {
        if (!_testing) return;
        _testing = false;
        if (!_recording && !AudioSettings.Current.KeepMicWarm) _rec.Stop();
    }

    // ---------------------------------------------------------------- capture callbacks (background thread)

    void OnChunk(float[] c)
    {
        lock (_lock)
        {
            if (_recording) _samples.AddRange(c);
            if (AudioSettings.Current.KeepMicWarm)
            {
                _ring.AddRange(c);
                if (_ring.Count > RingMax) _ring.RemoveRange(0, _ring.Count - RingMax);
            }
        }
    }

    void OnLevel(float l)
    {
        bool rec = _recording, test = _testing;
        if (!rec && !test) return;
        long now = Stopwatch.GetTimestamp();
        if ((now - _lastLevelPost) * 1000 / Stopwatch.Frequency < 30) return;
        _lastLevelPost = now;
        _ui.BeginInvoke(() => { if (rec) Level?.Invoke(l); else TestLevel?.Invoke(l); });
    }

    // ---------------------------------------------------------------- sleep

    void HoldAwake()
    {
        if (_sleepHeld) return;
        SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED);
        _sleepHeld = true;
    }

    void ReleaseAwake()
    {
        if (!_sleepHeld) return;
        SetThreadExecutionState(ES_CONTINUOUS);
        _sleepHeld = false;
    }

    public void Dispose()
    {
        _recording = false; _testing = false;
        ReleaseAwake();
        _rec.Dispose();
    }
}
