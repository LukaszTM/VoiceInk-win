using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace VoiceScr.Windows.Services;

/// <summary>
/// Port of VoiceInk's MediaController: while recording, optionally pauses media playback and mutes / lowers the
/// system output volume, and restores exactly what it changed afterwards.
/// </summary>
public sealed class MediaController
{
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    const byte VK_MEDIA_PLAY_PAUSE = 0xB3;
    const uint KEYEVENTF_EXTENDEDKEY = 1, KEYEVENTF_KEYUP = 2;

    int _session;
    bool _pausedByUs;
    string? _volDeviceId;
    bool _mutedByUs;
    float? _prevVolume; float _setVolume;

    /// <summary>Call right after recording started (the original waits ~220 ms so the start sound is audible).</summary>
    public void Begin(AudioSettings s)
    {
        int session = ++_session;
        if (!s.PauseMedia && s.SystemAudio == "none") return;
        _ = Task.Run(async () =>
        {
            await Task.Delay(220);
            if (session != _session) return;
            try
            {
                if (s.PauseMedia && IsOtherAudioPlaying())
                {
                    SendPlayPause();
                    _pausedByUs = true;
                }
                if (s.SystemAudio != "none") ApplyVolume(s);
            }
            catch { }
        });
    }

    /// <summary>Restores state after the (optional) resume delay. Safe to call when nothing was changed.</summary>
    public void End(AudioSettings s)
    {
        int session = ++_session;
        if (!_pausedByUs && !_mutedByUs && _prevVolume == null) return;
        _ = Task.Run(async () =>
        {
            if (s.ResumeDelayMs > 0) await Task.Delay(s.ResumeDelayMs);
            if (session != _session) return; // a new recording started: it owns/keeps the state
            try
            {
                RestoreVolume();
                if (_pausedByUs)
                {
                    _pausedByUs = false;
                    // only resume if nothing else started playing in the meantime
                    if (!IsOtherAudioPlaying()) SendPlayPause();
                }
            }
            catch { }
        });
    }

    static void SendPlayPause()
    {
        keybd_event(VK_MEDIA_PLAY_PAUSE, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);
        keybd_event(VK_MEDIA_PLAY_PAUSE, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero);
    }

    /// <summary>True if a session of another process on the default output device is active and audible.</summary>
    static bool IsOtherAudioPlaying()
    {
        try
        {
            using var en = new MMDeviceEnumerator();
            using var dev = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            var mgr = dev.AudioSessionManager;
            mgr.RefreshSessions();
            int me = Environment.ProcessId;
            var sessions = mgr.Sessions;
            for (int i = 0; i < sessions.Count; i++)
            {
                var ses = sessions[i];
                if (ses.State != AudioSessionState.AudioSessionStateActive) continue;
                if (ses.IsSystemSoundsSession) continue;
                if (ses.GetProcessID == me) continue;
                if (ses.AudioMeterInformation.MasterPeakValue > 0.002f) return true;
            }
        }
        catch { }
        return false;
    }

    void ApplyVolume(AudioSettings s)
    {
        using var en = new MMDeviceEnumerator();
        using var dev = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        var v = dev.AudioEndpointVolume;
        _volDeviceId = dev.ID;
        if (s.SystemAudio == "mute")
        {
            if (v.Mute) return; // already muted by the user: not ours to restore
            v.Mute = true;
            _mutedByUs = true;
        }
        else if (s.SystemAudio == "lower")
        {
            float cur = v.MasterVolumeLevelScalar;
            float target = Math.Clamp(s.LowerToPercent / 100f, 0f, 1f);
            if (cur <= target) return;
            _prevVolume = cur;
            _setVolume = target;
            v.MasterVolumeLevelScalar = target;
        }
    }

    void RestoreVolume()
    {
        if (!_mutedByUs && _prevVolume == null) return;
        using var en = new MMDeviceEnumerator();
        using var dev = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        if (dev.ID == _volDeviceId)
        {
            var v = dev.AudioEndpointVolume;
            if (_mutedByUs) v.Mute = false;
            // only restore the level if the user did not change it meanwhile
            if (_prevVolume != null && Math.Abs(v.MasterVolumeLevelScalar - _setVolume) < 0.02f)
                v.MasterVolumeLevelScalar = _prevVolume.Value;
        }
        _mutedByUs = false; _prevVolume = null;
    }
}
