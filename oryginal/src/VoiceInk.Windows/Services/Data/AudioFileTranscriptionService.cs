using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public record TranscriptSegment(double Start, double End, string Text);

public class AudioTranscriptionOptions
{
    public string? ModelId { get; set; }
    public string? Language { get; set; }
    public bool Enhance { get; set; }
    public bool SaveToHistory { get; set; } = true;
}

public class AudioTranscriptionResult
{
    public string Path { get; set; } = "";
    public double DurationSeconds { get; set; }
    public string Raw { get; set; } = "";
    public string Text { get; set; } = "";
    public bool Enhanced { get; set; }
    public List<TranscriptSegment> Segments { get; } = new();
    public double TranscriptionSeconds { get; set; }

    public string ToSrt()
    {
        var sb = new StringBuilder();
        int n = 1;
        foreach (var s in Segments.Where(s => s.Text.Trim().Length > 0))
        {
            sb.Append(n++).Append('\n').Append(Ts(s.Start)).Append(" --> ").Append(Ts(s.End)).Append('\n').Append(s.Text.Trim()).Append("\n\n");
        }
        return sb.ToString();
    }

    static string Ts(double t)
    {
        var ts = TimeSpan.FromSeconds(Math.Max(0, t));
        return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00},{3:000}", (int)ts.TotalHours, ts.Minutes, ts.Seconds, ts.Milliseconds);
    }
}

/// <summary>Decodes audio/video files (mp3, m4a, wav, flac, mp4, ...) with Media Foundation and transcribes them in chunks.</summary>
public static class AudioFileTranscriptionService
{
    public static readonly string[] SupportedExtensions = { ".mp3", ".m4a", ".wav", ".flac", ".mp4", ".aac", ".wma", ".ogg", ".mov", ".mkv", ".webm", ".aiff" };
    public static string FileFilter => Loc.T("Audio / video") + "|" + string.Join(";", SupportedExtensions.Select(e => "*" + e)) + "|" + Loc.T("All files") + "|*.*";

    const int Rate = 16000;
    const double ChunkSeconds = 28;

    /// <summary>Decodes any supported file to 16 kHz mono float samples.</summary>
    public static float[] DecodeTo16kMono(string path)
    {
        using var reader = new MediaFoundationReader(path);
        ISampleProvider sp = reader.ToSampleProvider();
        int channels = sp.WaveFormat.Channels;
        if (sp.WaveFormat.SampleRate != Rate) sp = new WdlResamplingSampleProvider(sp, Rate);
        var all = new List<float>(Rate * 60);
        var buf = new float[Rate * channels];
        int n;
        while ((n = sp.Read(buf.AsSpan())) > 0)
        {
            if (channels == 1) { for (int i = 0; i < n; i++) all.Add(buf[i]); }
            else
            {
                for (int i = 0; i + channels <= n; i += channels)
                {
                    float sum = 0;
                    for (int c = 0; c < channels; c++) sum += buf[i + c];
                    all.Add(sum / channels);
                }
            }
        }
        return all.ToArray();
    }

    /// <summary>Splits samples into ~28 s chunks, cutting at the quietest point near each boundary.</summary>
    static List<(int start, int end)> Chunk(float[] s)
    {
        var res = new List<(int, int)>();
        int pos = 0, size = (int)(ChunkSeconds * Rate), win = Rate / 20;
        while (pos < s.Length)
        {
            int end = Math.Min(s.Length, pos + size);
            if (end < s.Length)
            {
                int from = Math.Max(pos + size / 2, end - Rate * 5), best = end; double bestE = double.MaxValue;
                for (int i = from; i + win < end; i += win / 2)
                {
                    double e = 0; for (int k = 0; k < win; k++) e += s[i + k] * s[i + k];
                    if (e < bestE) { bestE = e; best = i + win / 2; }
                }
                end = best;
            }
            res.Add((pos, end));
            pos = end;
        }
        return res;
    }

    public static async Task<AudioTranscriptionResult> TranscribeFileAsync(string path, AudioTranscriptionOptions? options = null,
        IProgress<double>? progress = null, CancellationToken ct = default)
    {
        options ??= new AudioTranscriptionOptions();
        var s = App.Instance.Settings;
        var cfg = new ResolvedConfig
        {
            ModelId = options.ModelId ?? s.ModelName,
            Language = options.Language ?? s.Language,
            EnhanceEnabled = options.Enhance,
            PromptId = s.ActivePromptId,
            AiModel = s.ApiModel,
            ModeName = "Audio import",
        };
        progress?.Report(0.02);
        var samples = await Task.Run(() => DecodeTo16kMono(path), ct);
        var result = new AudioTranscriptionResult { Path = path, DurationSeconds = samples.Length / (double)Rate };
        if (samples.Length < Rate / 4) throw new InvalidOperationException(Loc.T("The file contains no audio."));
        progress?.Report(0.08);

        var chunks = Chunk(samples);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var raw = new StringBuilder(); var fin = new StringBuilder();
        for (int i = 0; i < chunks.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var (a, b) = chunks[i];
            if (b - a < Rate / 5) continue;
            var piece = new float[b - a];
            Array.Copy(samples, a, piece, 0, piece.Length);
            var txt = await TranscriptionService.TranscribeAsync(piece, cfg, DictionaryService.Vocabulary, ct);
            var cleaned = DictionaryService.Apply(txt ?? "");
            if (!string.IsNullOrWhiteSpace(cleaned))
            {
                result.Segments.Add(new TranscriptSegment(a / (double)Rate, b / (double)Rate, cleaned));
                if (raw.Length > 0) raw.Append(' ');
                raw.Append((txt ?? "").Trim());
                if (fin.Length > 0) fin.Append(' ');
                fin.Append(cleaned.Trim());
            }
            progress?.Report(0.08 + 0.87 * (i + 1) / chunks.Count);
        }
        sw.Stop();
        result.TranscriptionSeconds = sw.Elapsed.TotalSeconds;
        result.Raw = raw.ToString();
        result.Text = fin.ToString();
        if (string.IsNullOrWhiteSpace(result.Text)) throw new InvalidOperationException(Loc.T("No speech was detected."));

        double enhanceSecs = 0;
        if (options.Enhance)
        {
            try
            {
                var t0 = DateTime.Now;
                var enhanced = await EnhancementService.EnhanceAsync(result.Text, cfg, new DictationContext(), ct);
                if (!string.IsNullOrWhiteSpace(enhanced)) { result.Text = enhanced.Trim(); result.Enhanced = true; }
                enhanceSecs = (DateTime.Now - t0).TotalSeconds;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { DataLog.Write("Import enhancement failed: " + ex.Message); }
        }

        if (options.SaveToHistory)
        {
            var entry = new HistoryEntry
            {
                Raw = result.Raw, Text = result.Text, Enhanced = result.Enhanced, Seconds = result.DurationSeconds,
                ModelId = cfg.ModelId, ModeName = "Audio import", Language = cfg.Language,
                TranscriptionSeconds = result.TranscriptionSeconds, EnhancementSeconds = enhanceSecs,
                Source = "import:" + System.IO.Path.GetFileName(path),
            };
            if (result.Enhanced) { entry.EnhancementModel = cfg.AiModel; }
            App.Instance.History.Add(entry, result.DurationSeconds > 600 ? null : samples);
        }
        progress?.Report(1);
        return result;
    }
}
