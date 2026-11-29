using System;
using System.Collections.Generic;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public sealed class AudioDevicePref
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class SoundChoice
{
    /// <summary>none | builtin | custom</summary>
    public string Kind { get; set; } = "builtin";
    public string Name { get; set; } = "rise";   // built-in id
    public string Path { get; set; } = "";       // custom file
}

/// <summary>Persisted to %APPDATA%\VoiceInk\audio.json.</summary>
public sealed class AudioSettings
{
    // input
    /// <summary>default | custom | priority</summary>
    public string DeviceMode { get; set; } = "default";
    public string DeviceId { get; set; } = "";
    public string DeviceName { get; set; } = "";
    public List<AudioDevicePref> Priority { get; set; } = new();
    public double InputGainDb { get; set; } = 0;
    /// <summary>mix | left | right</summary>
    public string Channel { get; set; } = "mix";
    /// <summary>Keep the microphone stream open while idle so recording starts instantly and the pre-roll buffer works.</summary>
    public bool KeepMicWarm { get; set; } = false;
    public int PreRollMs { get; set; } = 300;

    // while recording
    public bool PauseMedia { get; set; } = false;
    /// <summary>none | mute | lower</summary>
    public string SystemAudio { get; set; } = "none";
    public int LowerToPercent { get; set; } = 20;
    public int ResumeDelayMs { get; set; } = 300;
    public bool PreventSleep { get; set; } = true;

    // sounds (global on/off lives in AppSettings.SoundFeedback)
    public SoundChoice StartSound { get; set; } = new() { Kind = "builtin", Name = "rise" };
    public SoundChoice StopSound { get; set; } = new() { Kind = "builtin", Name = "fall" };
    public int SoundVolume { get; set; } = 60;

    // ---- singleton
    static AudioSettings? _cur;
    public static AudioSettings Current => _cur ??= JsonStore.Load<AudioSettings>("audio");
    public static void Reload() => _cur = null;
    public void Save() { try { JsonStore.Save("audio", this); } catch { } }
}
