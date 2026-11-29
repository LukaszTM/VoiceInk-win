using VoiceInk.Windows.Core;
using System;
using System.Collections.Generic;
using System.IO;
using NAudio.Wave;

namespace VoiceInk.Windows.Services;

/// <summary>Start/stop feedback sounds: synthesized built-ins or a user-provided audio file (wav/mp3/m4a/...).</summary>
public static class SoundManager
{
    public static readonly (string Id, string Name)[] BuiltIns =
    {
        ("rise", "Rise"), ("fall", "Fall"), ("pop", "Pop"), ("tick", "Tick"), ("chime", "Chime"), ("double", "Double beep"),
    };

    public static string SoundsDir => Path.Combine(Core.AppSettings.Dir, "Sounds");

    static readonly Dictionary<string, float[]> Cache = new();
    static readonly List<IDisposable> Live = new();
    const int Rate = 44100;

    public static void PlayStart() => Play(AudioSettings.Current.StartSound);
    public static void PlayStop() => Play(AudioSettings.Current.StopSound);

    /// <summary>Global on/off lives in AppSettings.SoundFeedback.</summary>
    static bool Enabled => App.Instance?.Settings.SoundFeedback != false;

    public static void PlayStartIfEnabled() { if (Enabled) PlayStart(); }
    public static void PlayStopIfEnabled() { if (Enabled) PlayStop(); }

    public static void Play(SoundChoice c)
    {
        if (c.Kind == "none") return;
        try
        {
            float vol = (float)Math.Pow(Math.Clamp(AudioSettings.Current.SoundVolume, 0, 100) / 100.0, 2);
            ISampleProvider src;
            IDisposable? reader = null;
            if (c.Kind == "custom" && File.Exists(c.Path))
            {
                var r = new AudioFileReader(c.Path) { Volume = vol };
                src = r; reader = r;
            }
            else
            {
                var data = Synth(c.Kind == "builtin" ? c.Name : "rise");
                src = new ArrayProvider(data, vol);
            }
            var wo = new WaveOutEvent();
            wo.Init(src);
            lock (Live) { Live.Add(wo); if (reader != null) Live.Add(reader); }
            wo.PlaybackStopped += (_, _) =>
            {
                lock (Live) { Live.Remove(wo); if (reader != null) Live.Remove(reader); }
                try { wo.Dispose(); reader?.Dispose(); } catch { }
            };
            wo.Play();
        }
        catch { }
    }

    /// <summary>Copies a user audio file into the app's Sounds folder and returns the new path (throws if unreadable).</summary>
    public static string Import(string path, string tag)
    {
        using (var test = new AudioFileReader(path))
            if (test.TotalTime > TimeSpan.FromSeconds(15)) throw new InvalidOperationException(Loc.T("Sound is longer than 15 seconds."));
        Directory.CreateDirectory(SoundsDir);
        var dest = Path.Combine(SoundsDir, tag + Path.GetExtension(path));
        File.Copy(path, dest, true);
        return dest;
    }

    // ---- synthesis -------------------------------------------------------------------------------
    static float[] Synth(string id)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(id, out var d)) return d;
            // (freq Hz, start ms, length ms, gain)
            (double f, int at, int len, double g)[] notes = id switch
            {
                "rise" => new[] { (659.25, 0, 110, 0.5), (880.0, 90, 160, 0.5) },
                "fall" => new[] { (880.0, 0, 110, 0.5), (587.33, 90, 170, 0.5) },
                "pop" => new[] { (420.0, 0, 70, 0.7), (840.0, 0, 50, 0.3) },
                "tick" => new[] { (1800.0, 0, 35, 0.6) },
                "chime" => new[] { (1046.5, 0, 350, 0.45), (1568.0, 0, 350, 0.25) },
                "double" => new[] { (784.0, 0, 70, 0.5), (784.0, 110, 70, 0.5) },
                _ => new[] { (660.0, 0, 120, 0.5) }
            };
            int total = 0;
            foreach (var n in notes) total = Math.Max(total, n.at + n.len);
            var buf = new float[(total + 40) * Rate / 1000];
            foreach (var n in notes)
            {
                int s0 = n.at * Rate / 1000, cnt = n.len * Rate / 1000;
                for (int i = 0; i < cnt && s0 + i < buf.Length; i++)
                {
                    double t = (double)i / Rate;
                    double env = Math.Min(1.0, i / (Rate * 0.004)) * Math.Exp(-5.0 * i / cnt);
                    buf[s0 + i] += (float)(Math.Sin(2 * Math.PI * n.f * t) * env * n.g);
                }
            }
            Cache[id] = buf;
            return buf;
        }
    }

    sealed class ArrayProvider : ISampleProvider
    {
        readonly float[] _d; readonly float _v; int _p;
        public ArrayProvider(float[] d, float v) { _d = d; _v = v; WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(Rate, 1); }
        public WaveFormat WaveFormat { get; }
        public int Read(Span<float> buffer)
        {
            int n = Math.Min(buffer.Length, _d.Length - _p);
            for (int i = 0; i < n; i++) buffer[i] = _d[_p + i] * _v;
            _p += n;
            return n;
        }
    }
}
