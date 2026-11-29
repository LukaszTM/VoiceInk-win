using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace VoiceInk.Windows.Services;

public record WhisperModelInfo(string Name, string Display, string Size, string Description);

public static class ModelManager
{
    /// <summary>Built-in whisper.cpp ggml line-up (kept for the legacy settings window; see ModelCatalog for full metadata).</summary>
    public static readonly WhisperModelInfo[] Models = ModelCatalog.BuiltInLocalModels
        .Select(m => new WhisperModelInfo(m.Id, m.Display, m.Size, m.Description)).ToArray();

    public static string Dir => Path.Combine(Core.AppSettings.Dir, "models");
    public static string PathFor(string name) => Path.Combine(Dir, name + ".bin");
    public static bool IsDownloaded(string name) => File.Exists(PathFor(name));

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromHours(2) };

    public static async Task DownloadAsync(string name, IProgress<double> progress, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Dir);
        var url = $"https://huggingface.co/ggerganov/whisper.cpp/resolve/main/{name}.bin";
        var tmp = PathFor(name) + ".part";
        try
        {
            using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? -1;
            await using (var src = await resp.Content.ReadAsStreamAsync(ct))
            await using (var dst = File.Create(tmp))
            {
                var buf = new byte[81920];
                long done = 0; int n;
                while ((n = await src.ReadAsync(buf, ct)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), ct);
                    done += n;
                    if (total > 0) progress.Report((double)done / total);
                }
            }
            File.Move(tmp, PathFor(name), true);
            progress.Report(1);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            throw;
        }
    }

    public static void Delete(string name)
    {
        TranscriptionService.UnloadLocal();
        if (IsDownloaded(name)) File.Delete(PathFor(name));
    }

    /// <summary>Copy a user-supplied ggml .bin into the models folder. Returns the model id (file stem).</summary>
    public static string Import(string sourceFile)
    {
        if (!File.Exists(sourceFile)) throw new FileNotFoundException("File not found", sourceFile);
        if (!string.Equals(Path.GetExtension(sourceFile), ".bin", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Expected a whisper.cpp ggml .bin model file.");
        using (var fs = File.OpenRead(sourceFile))
        {
            var magic = new byte[4];
            if (fs.Read(magic, 0, 4) < 4 || !(magic[0] == 0x6c && magic[1] == 0x6d && magic[2] == 0x67 && magic[3] == 0x67)) // "lmgg" (little-endian 'ggml')
                throw new InvalidOperationException("This does not look like a ggml model file (bad header).");
        }
        var stem = new string(Path.GetFileNameWithoutExtension(sourceFile).Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray());
        Directory.CreateDirectory(Dir);
        File.Copy(sourceFile, PathFor(stem), true);
        return stem;
    }

    public static string FormatSize(string name)
    {
        try { var l = new FileInfo(PathFor(name)).Length; return l > 1 << 30 ? $"{l / 1073741824.0:0.0} GB" : $"{l / 1048576.0:0} MB"; }
        catch { return ""; }
    }
}
