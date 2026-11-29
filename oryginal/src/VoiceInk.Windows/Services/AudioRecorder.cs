using System;
using System.Collections.Generic;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace VoiceInk.Windows.Services;

/// <summary>
/// WASAPI microphone capture engine. Converts whatever the device delivers (float/PCM, any channels, any rate)
/// to 16 kHz mono float32 (the format Whisper expects) after channel selection and input gain.
/// Raises <see cref="Chunk"/> on a background thread.
/// </summary>
public sealed class AudioRecorder : IDisposable
{
    WasapiCapture? _cap;
    MMDevice? _dev;
    readonly object _lock = new();

    // conversion state
    int _srcRate, _channels, _bits;
    bool _float;
    double _ratio, _pos, _cellEnd, _acc;
    readonly List<float> _out = new(4096);

    public event Action<float[]>? Chunk;              // 16 kHz mono, gain applied
    public event Action<float>? Level;                // 0..1 (dB-scaled)
    public event Action<Exception?>? Stopped;         // device lost / stopped unexpectedly (null exception = clean)

    public double GainLinear { get; set; } = 1.0;
    /// <summary>mix | left | right</summary>
    public string Channel { get; set; } = "mix";
    public bool IsRunning => _cap != null;
    public string? DeviceId { get; private set; }

    /// <summary>Takes ownership of <paramref name="device"/>.</summary>
    public void Start(MMDevice device)
    {
        Stop();
        var cap = new WasapiCapture(device, false, 50);
        var f = cap.WaveFormat;
        _srcRate = f.SampleRate; _channels = Math.Max(1, f.Channels); _bits = f.BitsPerSample;
        _float = f.Encoding == WaveFormatEncoding.IeeeFloat
                 || (f is WaveFormatExtensible ext && ext.SubFormat == AudioMediaSubtypes.MEDIASUBTYPE_IEEE_FLOAT);
        _ratio = _srcRate / 16000.0; _pos = 0; _cellEnd = _ratio; _acc = 0;
        DeviceId = device.ID;
        _dev = device; // owned: disposed in Stop()
        cap.DataAvailable += OnData;
        cap.RecordingStopped += (s, e) =>
        {
            if (!ReferenceEquals(s, _cap)) return; // we stopped it ourselves
            _cap = null;
            try { _dev?.Dispose(); } catch { }
            _dev = null;
            Stopped?.Invoke(e.Exception ?? new InvalidOperationException("Audio device stopped"));
        };
        _cap = cap;
        try { cap.StartRecording(); }
        catch { _cap = null; try { cap.Dispose(); } catch { } try { _dev?.Dispose(); } catch { } _dev = null; throw; }
    }

    public void Stop()
    {
        var c = _cap;
        _cap = null;
        if (c == null) return;
        try { c.DataAvailable -= OnData; c.StopRecording(); } catch { }
        try { c.Dispose(); } catch { }
        try { _dev?.Dispose(); } catch { }
        _dev = null;
    }

    float ReadSample(byte[] b, int offset)
    {
        if (_float) return BitConverter.ToSingle(b, offset);
        return _bits switch
        {
            16 => BitConverter.ToInt16(b, offset) / 32768f,
            24 => ((b[offset] << 8 | b[offset + 1] << 16 | b[offset + 2] << 24) >> 8) / 8388608f,
            32 => BitConverter.ToInt32(b, offset) / 2147483648f,
            8 => (b[offset] - 128) / 128f,
            _ => 0f
        };
    }

    void OnData(object? sender, WaveInEventArgs e)
    {
        try
        {
            int bytes = Math.Max(1, _bits / 8);
            int frameSize = bytes * _channels;
            int frames = e.BytesRecorded / frameSize;
            if (frames <= 0) return;
            double gain = GainLinear;
            string ch = Channel;
            double sumSq = 0;
            _out.Clear();
            for (int i = 0; i < frames; i++)
            {
                int o = i * frameSize;
                float x;
                if (_channels == 1) x = ReadSample(e.Buffer, o);
                else if (ch == "left") x = ReadSample(e.Buffer, o);
                else if (ch == "right") x = ReadSample(e.Buffer, o + bytes);
                else
                {
                    float sum = 0;
                    for (int c = 0; c < _channels; c++) sum += ReadSample(e.Buffer, o + c * bytes);
                    x = sum / _channels;
                }
                x = (float)Math.Clamp(x * gain, -1.0, 1.0);
                // area-averaging resample to 16 kHz
                double start = _pos, end1 = _pos + 1;
                while (start < end1 - 1e-12)
                {
                    double end = Math.Min(end1, _cellEnd);
                    _acc += x * (end - start);
                    start = end;
                    if (end >= _cellEnd - 1e-12)
                    {
                        float y = (float)(_acc / _ratio);
                        _out.Add(y); sumSq += y * y;
                        _acc = 0; _cellEnd += _ratio;
                    }
                }
                _pos = end1;
            }
            if (_pos > 1e9) { _cellEnd -= _pos; _pos = 0; }
            if (_out.Count == 0) return;
            var arr = _out.ToArray();
            double rms = Math.Sqrt(sumSq / arr.Length);
            double db = rms > 1e-6 ? 20 * Math.Log10(rms) : -90;
            Level?.Invoke((float)Math.Clamp((db + 48) / 48, 0, 1));
            Chunk?.Invoke(arr);
        }
        catch { }
    }

    public void Dispose() => Stop();
}
