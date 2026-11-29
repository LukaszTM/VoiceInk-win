using System;
using System.IO;
using NAudio.Wave;

namespace VoiceInk.Windows.Services;

/// <summary>WAV encoding and energy-based silence trimming ("VAD-lite").</summary>
public static class AudioUtil
{
    public const int SampleRate = 16000;

    /// <summary>Encode 16 kHz mono float samples as 16-bit PCM WAV.</summary>
    public static byte[] ToWav(float[] samples)
    {
        using var ms = new MemoryStream();
        using (var w = new WaveFileWriter(ms, new WaveFormat(SampleRate, 16, 1)))
        {
            var buf = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                var s = (short)Math.Clamp(samples[i] * 32767f, -32768f, 32767f);
                buf[2 * i] = (byte)(s & 0xFF);
                buf[2 * i + 1] = (byte)((s >> 8) & 0xFF);
            }
            w.Write(buf, 0, buf.Length);
        }
        return ms.ToArray();
    }

    /// <summary>Raw little-endian 16-bit PCM (for streaming sockets).</summary>
    public static byte[] ToPcm16(float[] samples)
    {
        var buf = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            var s = (short)Math.Clamp(samples[i] * 32767f, -32768f, 32767f);
            buf[2 * i] = (byte)(s & 0xFF);
            buf[2 * i + 1] = (byte)((s >> 8) & 0xFF);
        }
        return buf;
    }

    /// <summary>
    /// Trims leading/trailing silence by frame RMS energy against an adaptive threshold.
    /// Returns the input unchanged when no speech-like energy is found or nothing would be saved.
    /// </summary>
    public static float[] TrimSilence(float[] x, int padLeadMs = 250, int padTailMs = 350)
    {
        const int frameMs = 20;
        int frame = SampleRate * frameMs / 1000;
        int n = x.Length / frame;
        if (n < 10) return x;

        var rms = new float[n];
        for (int f = 0; f < n; f++)
        {
            double sum = 0;
            int o = f * frame;
            for (int i = 0; i < frame; i++) sum += x[o + i] * x[o + i];
            rms[f] = (float)Math.Sqrt(sum / frame);
        }
        var sorted = (float[])rms.Clone();
        Array.Sort(sorted);
        float floor = sorted[n / 10];
        float peak = sorted[(int)(n * 0.95)];
        float thr = Math.Max(0.006f, Math.Max(floor * 3f, peak * 0.06f));

        int first = -1, last = -1;
        for (int f = 0; f < n; f++)
            if (rms[f] > thr) { if (first < 0) first = f; last = f; }
        if (first < 0) return x;

        int start = Math.Max(0, first * frame - SampleRate * padLeadMs / 1000);
        int end = Math.Min(x.Length, (last + 1) * frame + SampleRate * padTailMs / 1000);
        if (end - start >= x.Length - SampleRate / 5) return x;   // not worth it
        var r = new float[end - start];
        Array.Copy(x, start, r, 0, r.Length);
        return r;
    }
}
