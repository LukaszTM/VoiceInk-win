using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Whisper.net;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

/// <summary>Local transcription through whisper.cpp (Whisper.net).</summary>
public sealed class Transcriber : IDisposable
{
    WhisperFactory? _factory;
    string? _loadedPath;
    readonly SemaphoreSlim _gate = new(1, 1);

    static readonly Regex NonSpeech = new(@"\[(BLANK_AUDIO|MUSIC|NOISE|SILENCE|Music|Silence|Applause|Laughter)\]|\((music|silence|noise)\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Which whisper.cpp runtime was loaded (CPU / CUDA / Vulkan ...), or a hint if not loaded yet.</summary>
    public static string RuntimeNote
    {
        get
        {
            try
            {
                var lib = Whisper.net.LibraryLoader.RuntimeOptions.LoadedLibrary;
                if (lib != null) return $"Runtime: {lib}" + (lib.ToString()!.Contains("Cpu", StringComparison.OrdinalIgnoreCase) ? " (no GPU acceleration; add Whisper.net.Runtime.Cuda/Vulkan to enable)" : "");
            }
            catch { }
            return "Runtime: whisper.cpp CPU (loads on first transcription)";
        }
    }

    /// <summary>Legacy entry point (uses settings model/language/vocabulary).</summary>
    public Task<string> TranscribeAsync(float[] samples, AppSettings s) =>
        TranscribeAsync(samples, s.ModelName, s.Language, s.Vocabulary, CancellationToken.None);

    public async Task<string> TranscribeAsync(float[] samples, string modelId, string language, IReadOnlyList<string> vocabulary, CancellationToken ct)
    {
        var path = ModelManager.PathFor(modelId);
        if (!System.IO.File.Exists(path))
            throw new InvalidOperationException($"Model '{modelId}' is not downloaded. Open the Models page to download it.");

        await _gate.WaitAsync(ct);
        try
        {
            if (_factory == null || _loadedPath != path)
            {
                _factory?.Dispose();
                _factory = null;
                _factory = await Task.Run(() => WhisperFactory.FromPath(path), ct);
                _loadedPath = path;
            }

            bool englishOnly = modelId.EndsWith(".en", StringComparison.OrdinalIgnoreCase);
            var lang = englishOnly ? "en" : (string.IsNullOrEmpty(language) ? "auto" : ModelInfo.BaseCode(language));
            var builder = _factory.CreateBuilder().WithLanguage(lang).WithThreads(Math.Max(2, Environment.ProcessorCount));
            if (vocabulary.Count > 0)
            {
                var prompt = string.Join(", ", vocabulary);
                if (prompt.Length > 800) prompt = prompt[..800];
                builder = builder.WithPrompt(prompt);
            }

            using var processor = builder.Build();
            var sb = new StringBuilder();
            await foreach (var seg in processor.ProcessAsync(samples, ct))
                sb.Append(seg.Text);
            return NonSpeech.Replace(sb.ToString(), "").Trim();
        }
        finally { _gate.Release(); }
    }

    /// <summary>Loads the model and runs a short dummy pass so the first real dictation is fast (GPU shader compile, caches).</summary>
    public async Task PrewarmAsync(string modelId, string language)
    {
        try
        {
            var rnd = new Random(1);
            var noise = new float[16000 * 2];
            for (int i = 0; i < noise.Length; i++) noise[i] = (float)(rnd.NextDouble() - 0.5) * 0.02f;
            await TranscribeAsync(noise, modelId, language, Array.Empty<string>(), CancellationToken.None);
        }
        catch { /* best effort */ }
    }

    /// <summary>Release the loaded model (e.g. before deleting its file).</summary>
    public void Unload()
    {
        _gate.Wait();
        try { _factory?.Dispose(); _factory = null; _loadedPath = null; }
        finally { _gate.Release(); }
    }

    public void Dispose() => _factory?.Dispose();
}
