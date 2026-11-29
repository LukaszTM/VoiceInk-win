using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

/// <summary>Backup/restore of all app data as one zip (port of ImportExportService / BackupImporter, adapted to the JSON stores).</summary>
public static class BackupService
{
    const string Manifest = "backup-manifest.json";

    static string Dir => AppSettings.Dir;

    public static string Export(string zipPath, bool includeAudio)
    {
        if (File.Exists(zipPath)) File.Delete(zipPath);
        int files = 0;
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            if (Directory.Exists(Dir))
            {
                foreach (var f in Directory.GetFiles(Dir, "*.json"))
                {
                    var name = Path.GetFileName(f);
                    if (name == Manifest || IsSecretFile(name)) continue;
                    string content;
                    try { content = File.ReadAllText(f); } catch { continue; }
                    content = StripSecrets(content);
                    var e = zip.CreateEntry(name, CompressionLevel.Optimal);
                    using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
                    w.Write(content);
                    files++;
                }
                var audio = Path.Combine(Dir, "audio");
                if (includeAudio && Directory.Exists(audio))
                    foreach (var f in Directory.GetFiles(audio, "*.wav"))
                    {
                        zip.CreateEntryFromFile(f, "audio/" + Path.GetFileName(f), CompressionLevel.Fastest);
                        files++;
                    }
            }
            var m = zip.CreateEntry(Manifest);
            using var mw = new StreamWriter(m.Open(), new UTF8Encoding(false));
            mw.Write(JsonSerializer.Serialize(new { app = "VoiceScr.Windows", version = "1", created = DateTime.UtcNow, files }, new JsonSerializerOptions { WriteIndented = true }));
        }
        return Loc.F("Backed up {0} file(s). API keys are not included in backups.", files);
    }

    /// <summary>Files that only hold API keys are never exported or restored.</summary>
    static bool IsSecretFile(string name) => name.Equals("cloud_keys.json", StringComparison.OrdinalIgnoreCase);

    static bool IsSecretName(string n) => n.Contains("ApiKey", StringComparison.OrdinalIgnoreCase);

    /// <summary>Blanks every property whose name contains "ApiKey" (at any depth).</summary>
    internal static string StripSecrets(string json)
    {
        try
        {
            var node = JsonNode.Parse(json);
            if (node == null) return json;
            Strip(node);
            return node.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }
        catch { return json; }
    }

    static void Strip(JsonNode node)
    {
        if (node is JsonObject o)
        {
            foreach (var k in o.Select(kv => kv.Key).ToList())
            {
                if (IsSecretName(k) && o[k] is JsonValue) o[k] = "";
                else if (o[k] is JsonNode child) Strip(child);
            }
        }
        else if (node is JsonArray a) foreach (var child in a) if (child != null) Strip(child);
    }

    /// <summary>Copies blank secret fields in <paramref name="restored"/> from the user's current file so a restore keeps existing keys.</summary>
    internal static void MergeSecrets(JsonNode restored, JsonNode? current)
    {
        if (restored is JsonObject r && current is JsonObject c)
        {
            foreach (var k in r.Select(kv => kv.Key).ToList())
            {
                if (IsSecretName(k) && r[k] is JsonValue v && string.IsNullOrEmpty(v.ToString()) && c[k] is JsonValue cv) r[k] = cv.ToString();
                else if (r[k] is JsonNode child && c[k] is JsonNode cc) MergeSecrets(child, cc);
            }
        }
    }

    /// <summary>Restores a backup zip. The app should be restarted afterwards. Returns a status message.</summary>
    public static string Import(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        if (zip.GetEntry(Manifest) == null && !zip.Entries.Any(e => e.FullName.Equals("settings.json", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException(Loc.T("This does not look like a VoiceScr backup."));

        Directory.CreateDirectory(Dir);
        // safety copy of current data
        var safety = Path.Combine(Dir, "pre-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(safety);
        foreach (var f in Directory.GetFiles(Dir, "*.json")) File.Copy(f, Path.Combine(safety, Path.GetFileName(f)), true);

        int restored = 0;
        foreach (var e in zip.Entries)
        {
            if (string.IsNullOrEmpty(e.Name)) continue;
            var name = e.Name; // flatten: prevents path traversal
            if (e.FullName.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(Path.Combine(Dir, "audio"));
                e.ExtractToFile(Path.Combine(Dir, "audio", name), true); restored++;
            }
            else if (!e.FullName.Contains('/') && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && name != Manifest && !IsSecretFile(name))
            {
                string content;
                using (var r = new StreamReader(e.Open(), Encoding.UTF8)) content = r.ReadToEnd();
                JsonNode? parsed;
                try { parsed = JsonNode.Parse(content); } catch { continue; } // skip corrupt files
                if (parsed != null)
                {
                    try
                    {
                        var existing = Path.Combine(Dir, name);
                        if (File.Exists(existing)) MergeSecrets(parsed, JsonNode.Parse(File.ReadAllText(existing)));
                        content = parsed.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                    }
                    catch { }
                }
                File.WriteAllText(Path.Combine(Dir, name), content, new UTF8Encoding(false)); restored++;
            }
        }
        DataSettings.Reload();
        return Loc.F("Restored {0} file(s). Restart VoiceScr to apply. (Previous data saved in {1}.)", restored, Path.GetFileName(safety));
    }

    /// <summary>Deletes all user data (settings, dictionary, history, audio). Downloaded models are kept.</summary>
    public static void ResetAll()
    {
        if (!Directory.Exists(Dir)) return;
        foreach (var f in Directory.GetFiles(Dir, "*.json")) { try { File.Delete(f); } catch { } }
        try { var a = Path.Combine(Dir, "audio"); if (Directory.Exists(a)) Directory.Delete(a, true); } catch { }
        DataSettings.Reload();
    }

    /// <summary>Starts a fresh instance after this one exits and shuts the app down.</summary>
    public static void Restart()
    {
        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe))
        {
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 >nul & start \"\" \"{exe}\"") { CreateNoWindow = true, UseShellExecute = false });
        }
        System.Windows.Application.Current.Shutdown();
    }
}

public static class DiagnosticsService
{
    public static string Collect()
    {
        var sb = new StringBuilder();
        var asm = typeof(DiagnosticsService).Assembly.GetName();
        sb.AppendLine("VoiceScr for Windows diagnostics");
        sb.AppendLine("Generated: " + DateTime.Now.ToString("u"));
        sb.AppendLine("App version: " + asm.Version);
        sb.AppendLine("OS: " + System.Runtime.InteropServices.RuntimeInformation.OSDescription + " (" + System.Runtime.InteropServices.RuntimeInformation.OSArchitecture + ")");
        sb.AppendLine(".NET: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
        sb.AppendLine("CPU cores: " + Environment.ProcessorCount);
        sb.AppendLine(PerformanceTuning.Summary);
        sb.AppendLine("Acceleration: " + AccelerationSettings.Current.Mode + ", " + TranscriptionService.LocalRuntimeNote + ", GPU failed: " + AccelerationSettings.Current.GpuFailed);
        try
        {
            var gc = GC.GetGCMemoryInfo();
            sb.AppendLine("Total memory: " + gc.TotalAvailableMemoryBytes / (1024 * 1024) + " MB");
        }
        catch { }
        try
        {
            var s = App.Instance.Settings;
            sb.AppendLine($"Model: {s.ModelName}, language: {s.Language}, enhancement: {s.EnhanceEnabled}");
            sb.AppendLine($"History entries: {App.Instance.History.Items.Count}, audio: {App.Instance.History.AudioBytes() / (1024 * 1024)} MB");
            sb.AppendLine($"Dictionary: {DictionaryService.Words.Count} words, {DictionaryService.Rules.Count} rules");
        }
        catch { }
        try
        {
            sb.AppendLine("Downloaded models: " + (Directory.Exists(ModelManager.Dir)
                ? string.Join(", ", Directory.GetFiles(ModelManager.Dir, "*.bin").Select(Path.GetFileNameWithoutExtension)) : "none"));
        }
        catch { }
        try
        {
            var devs = NAudio.Wave.WaveInEvent.DeviceCount;
            sb.AppendLine("Input devices: " + devs);
            for (int i = 0; i < devs; i++) sb.AppendLine("  - " + NAudio.Wave.WaveInEvent.GetCapabilities(i).ProductName);
        }
        catch { }
        sb.AppendLine("Launch at login: " + StartupService.IsEnabled);
        sb.AppendLine("Theme: " + DataSettings.Current.Theme + (ThemeService.IsDark ? " (dark)" : " (light)"));
        sb.AppendLine("Data folder: " + AppSettings.Dir);
        sb.AppendLine();
        sb.AppendLine("--- Recent log ---");
        sb.AppendLine(DataLog.ReadTail(80));
        return sb.ToString();
    }
}
