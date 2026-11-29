using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NAudio.Wave;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public class HistoryEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Time { get; set; } = DateTime.Now;
    /// <summary>Raw transcript (after transcription, before dictionary/AI).</summary>
    public string Raw { get; set; } = "";
    /// <summary>Final text that was pasted.</summary>
    public string Text { get; set; } = "";
    public bool Enhanced { get; set; }
    /// <summary>Audio duration in seconds.</summary>
    public double Seconds { get; set; }
    public string ModelId { get; set; } = "";
    public string ModeName { get; set; } = "";
    public string Language { get; set; } = "";
    /// <summary>File name (inside %APPDATA%\VoiceScr\audio) of the saved recording.</summary>
    public string? AudioFile { get; set; }

    // Optional extra metrics (set by pipeline / import when known; used by the Dashboard)
    public string? EnhancementModel { get; set; }
    public string? PromptName { get; set; }
    public double TranscriptionSeconds { get; set; }
    public double EnhancementSeconds { get; set; }
    /// <summary>"dictation" or "import:&lt;file name&gt;".</summary>
    public string Source { get; set; } = "dictation";

    [JsonIgnore] public string WordsLabel => Loc.F("words: {0}", Words);
    [JsonIgnore] public string TimeText => Time.ToString("yyyy-MM-dd HH:mm");
    [JsonIgnore] public int Words => TextProcessor.CountWords(Text);
    [JsonIgnore] public string Preview => Text.Length > 140 ? Text[..140].Replace('\n', ' ') + "..." : Text.Replace('\n', ' ');
    [JsonIgnore] public string? AudioPath => string.IsNullOrEmpty(AudioFile) ? null : Path.Combine(HistoryStore.AudioDir, AudioFile);
    [JsonIgnore] public bool HasAudio => AudioPath != null && File.Exists(AudioPath);
}

public sealed class HistoryStore
{
    static string FilePath => Path.Combine(AppSettings.Dir, "history.json");
    public static string AudioDir => Path.Combine(AppSettings.Dir, "audio");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public ObservableCollection<HistoryEntry> Items { get; } = new();
    /// <summary>Raised after any add/remove/update/clear.</summary>
    public event Action? Changed;

    public HistoryStore()
    {
        try
        {
            if (File.Exists(FilePath))
                foreach (var e in JsonSerializer.Deserialize<HistoryEntry[]>(File.ReadAllText(FilePath)) ?? Array.Empty<HistoryEntry>())
                    Items.Add(e);
        }
        catch (Exception ex) { DataLog.Write("History load failed: " + ex.Message); }

        try { Sweep(); } catch (Exception ex) { DataLog.Write("History sweep failed: " + ex.Message); }
        // Module bootstrap: theme + dictionary warm-up happen here because App.xaml.cs constructs the store at startup.
        System.Windows.Application.Current?.Dispatcher.BeginInvoke((Action)(() =>
        {
            ThemeService.Apply();
            _ = DictionaryService.Vocabulary;
        }));
    }

    /// <param name="audio">16 kHz mono samples of the recording; saved as WAV when "save audio" is enabled.</param>
    public void Add(HistoryEntry e, float[]? audio = null)
    {
        if (audio != null && audio.Length > 0 && DataSettings.Current.SaveAudio && string.IsNullOrEmpty(e.AudioFile))
        {
            try
            {
                Directory.CreateDirectory(AudioDir);
                var name = $"{e.Time:yyyyMMdd-HHmmss}-{e.Id.ToString("N")[..8]}.wav";
                WriteWav(Path.Combine(AudioDir, name), audio);
                e.AudioFile = name;
            }
            catch (Exception ex) { DataLog.Write("Saving audio failed: " + ex.Message); }
        }
        Items.Insert(0, e);
        Trim();
        Save();
        Sweep();
        Changed?.Invoke();
    }

    public void Update(HistoryEntry e) { Save(); Changed?.Invoke(); }

    public void Remove(HistoryEntry e) => RemoveMany(new[] { e });

    public void RemoveMany(IEnumerable<HistoryEntry> entries)
    {
        foreach (var e in entries.ToList())
        {
            DeleteAudio(e);
            Items.Remove(e);
        }
        Save();
        Changed?.Invoke();
    }

    public void Clear()
    {
        foreach (var e in Items) DeleteAudio(e);
        Items.Clear();
        Save();
        Changed?.Invoke();
    }

    void Trim()
    {
        int max = Math.Max(50, DataSettings.Current.MaxHistoryEntries);
        while (Items.Count > max) { DeleteAudio(Items[^1]); Items.RemoveAt(Items.Count - 1); }
    }

    static void DeleteAudio(HistoryEntry e)
    {
        try { if (e.AudioPath != null && File.Exists(e.AudioPath)) File.Delete(e.AudioPath); } catch { }
        e.AudioFile = null;
    }

    object _saveLock = new();
    void Save()
    {
        lock (_saveLock)
        {
            try
            {
                Directory.CreateDirectory(AppSettings.Dir);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(Items.ToArray(), Json));
                File.Move(tmp, FilePath, true);
            }
            catch (Exception ex) { DataLog.Write("History save failed: " + ex.Message); }
        }
    }

    /// <summary>Applies retention settings (port of TranscriptionAutoCleanupService / AudioCleanupManager). Returns number of removed entries.</summary>
    public int Sweep()
    {
        var ds = DataSettings.Current;
        int removed = 0; bool dirty = false;
        if (ds.TranscriptRetentionDays > 0)
        {
            var cutoff = DateTime.Now.AddDays(-ds.TranscriptRetentionDays);
            foreach (var e in Items.Where(i => i.Time < cutoff).ToList()) { DeleteAudio(e); Items.Remove(e); removed++; dirty = true; }
        }
        if (ds.AudioRetentionDays > 0)
        {
            var cutoff = DateTime.Now.AddDays(-ds.AudioRetentionDays);
            foreach (var e in Items.Where(i => i.Time < cutoff && i.AudioFile != null).ToList()) { DeleteAudio(e); dirty = true; }
        }
        // orphan audio files
        try
        {
            if (Directory.Exists(AudioDir))
            {
                var used = new HashSet<string>(Items.Where(i => i.AudioFile != null).Select(i => i.AudioFile!), StringComparer.OrdinalIgnoreCase);
                foreach (var f in Directory.GetFiles(AudioDir, "*.wav"))
                    if (!used.Contains(Path.GetFileName(f)) && File.GetLastWriteTime(f) < DateTime.Now.AddHours(-1)) File.Delete(f);
            }
        }
        catch { }
        if (dirty) { Save(); Changed?.Invoke(); }
        return removed;
    }

    public long AudioBytes()
    {
        try { return Directory.Exists(AudioDir) ? Directory.GetFiles(AudioDir).Sum(f => new FileInfo(f).Length) : 0; } catch { return 0; }
    }

    public int TotalWords => Items.Sum(i => i.Words);

    // ---------------------------------------------------------------- audio helpers

    public static void WriteWav(string path, float[] samples16k)
    {
        using var w = new WaveFileWriter(path, new WaveFormat(16000, 16, 1));
        const int chunk = 16000;
        var buf = new byte[chunk * 2];
        for (int i = 0; i < samples16k.Length; i += chunk)
        {
            int n = Math.Min(chunk, samples16k.Length - i);
            for (int k = 0; k < n; k++)
            {
                var v = (short)Math.Clamp((int)Math.Round(samples16k[i + k] * 32767f), short.MinValue, short.MaxValue);
                buf[k * 2] = (byte)(v & 0xFF); buf[k * 2 + 1] = (byte)((v >> 8) & 0xFF);
            }
            w.Write(buf, 0, n * 2);
        }
    }

    /// <summary>Loads a history recording back as 16 kHz mono floats (for re-transcription).</summary>
    public static float[]? LoadSamples(HistoryEntry e)
    {
        var p = e.AudioPath;
        if (p == null || !File.Exists(p)) return null;
        try { return AudioFileTranscriptionService.DecodeTo16kMono(p); }
        catch (Exception ex) { DataLog.Write("LoadSamples: " + ex.Message); return null; }
    }

    // ---------------------------------------------------------------- CSV export (port of VoiceInkCSVExportService)

    public static void ExportCsv(string path, IEnumerable<HistoryEntry> entries)
    {
        var sb = new StringBuilder();
        sb.Append("Original Transcript,Enhanced Transcript,Enhancement Model,Prompt Name,Transcription Model,Mode,Enhancement Time,Transcription Time,Timestamp,Duration\n");
        foreach (var e in entries)
        {
            var original = e.Raw.Length > 0 ? e.Raw : e.Text;
            sb.Append(Esc(original)).Append(',')
              .Append(Esc(e.Enhanced ? e.Text : "")).Append(',')
              .Append(Esc(e.EnhancementModel ?? "")).Append(',')
              .Append(Esc(e.PromptName ?? "")).Append(',')
              .Append(Esc(e.ModelId)).Append(',')
              .Append(Esc(e.ModeName)).Append(',')
              .Append(e.EnhancementSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
              .Append(e.TranscriptionSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
              .Append(e.Time.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")).Append(',')
              .Append(e.Seconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    static string Esc(string s)
    {
        s = s.Replace("\"", "\"\"");
        return s.IndexOfAny(new[] { ',', '\n', '\r', '"' }) >= 0 ? "\"" + s + "\"" : s;
    }
}
