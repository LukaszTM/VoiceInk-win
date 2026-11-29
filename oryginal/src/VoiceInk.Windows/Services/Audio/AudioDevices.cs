using System;
using System.Collections.Generic;
using System.Linq;
using NAudio.CoreAudioApi;

namespace VoiceInk.Windows.Services;

public sealed record AudioDeviceInfo(string Id, string Name, bool IsDefault);

/// <summary>Capture-device enumeration, selection policy (default / custom / priority list) and hot-plug notifications.</summary>
public static class AudioDevices
{
    static readonly MMDeviceEnumerator Enumerator = new();
    static System.Threading.Timer? _poll;
    static string _sig = "";

    /// <summary>Raised (on a worker thread) when devices are added/removed/changed or the default changes.</summary>
    public static event Action? DevicesChanged;

    /// <summary>Polls the capture-device list (cheap) and raises DevicesChanged on hot-plug / default change.</summary>
    public static void StartWatching()
    {
        if (_poll != null) return;
        _sig = Signature();
        _poll = new System.Threading.Timer(_ =>
        {
            var s = Signature();
            if (s == _sig) return;
            _sig = s;
            try { DevicesChanged?.Invoke(); } catch { }
        }, null, 1500, 1500);
    }

    static string Signature() => string.Join("|", ListCapture().Select(d => (d.IsDefault ? "*" : "") + d.Id));

    public static List<AudioDeviceInfo> ListCapture()
    {
        var list = new List<AudioDeviceInfo>();
        try
        {
            string? defId = null;
            try { using var d = Enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console); defId = d.ID; } catch { }
            foreach (var d in Enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            {
                using (d) list.Add(new AudioDeviceInfo(d.ID, d.FriendlyName, d.ID == defId));
            }
        }
        catch { }
        return list;
    }

    public static MMDevice? Default()
    {
        try { return Enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console); } catch { return null; }
    }

    public static MMDevice? ById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        try
        {
            var d = Enumerator.GetDevice(id);
            if (d.State == DeviceState.Active) return d;
            d.Dispose();
        }
        catch { }
        return null;
    }

    /// <summary>Applies the user policy. <paramref name="fellBack"/> is true when a preferred device was unavailable.</summary>
    public static MMDevice? Resolve(AudioSettings s, out bool fellBack)
    {
        fellBack = false;
        MMDevice? d = null;
        switch (s.DeviceMode)
        {
            case "custom":
                d = ById(s.DeviceId);
                if (d == null) fellBack = true;
                break;
            case "priority":
                foreach (var p in s.Priority)
                {
                    d = ById(p.Id);
                    if (d != null) break;
                }
                if (d == null) fellBack = s.Priority.Count > 0;
                break;
        }
        return d ?? Default();
    }
}
