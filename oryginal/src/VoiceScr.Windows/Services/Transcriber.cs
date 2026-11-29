using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Whisper.net;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

/// <summary>Local transcription through whisper.cpp (Whisper.net).</summary>
public sealed class Transcriber : IDisposable
{
    WhisperFactory? _factory;
    string? _loadedPath;
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly Timer _idleTimer;
    long _lastUse = Environment.TickCount64;

    static readonly Regex NonSpeech = new(@"\[(BLANK_AUDIO|MUSIC|NOISE|SILENCE|Music|Silence|Applause|Laughter)\]|\((music|silence|noise)\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Which whisper.cpp runtime was loaded (CPU / CUDA / Vulkan ...), or a hint if not loaded yet.</summary>
    public static string RuntimeNote
    {
        get
        {
            try
            {
                var lib = Whisper.net.LibraryLoader.RuntimeOptions.LoadedLibrary;
                if (lib != null) return $"Runtime: {lib}";
            }
            catch { }
            return "Runtime: whisper.cpp CPU (loads on first transcription)";
        }
    }

    public Transcriber()
    {
        // Looks once a minute whether the model has been idle long enough to be released.
        _idleTimer = new Timer(_ => UnloadIfIdle(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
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
            await LoadAsync(path, ct);

            bool englishOnly = modelId.EndsWith(".en", StringComparison.OrdinalIgnoreCase);
            var lang = englishOnly ? "en" : (string.IsNullOrEmpty(language) ? "auto" : ModelInfo.BaseCode(language));
            var builder = _factory.CreateBuilder().WithLanguage(lang).WithThreads(PerformanceTuning.WhisperThreads);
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
        finally { Interlocked.Exchange(ref _lastUse, Environment.TickCount64); _gate.Release(); }
    }

    /// <summary>Loads the model if it is not in memory (first use, model switch or idle unload). Call with the gate held.</summary>
    async Task LoadAsync(string path, CancellationToken ct)
    {
        Interlocked.Exchange(ref _lastUse, Environment.TickCount64);
        if (_factory != null && _loadedPath == path) return;
        _factory?.Dispose();
        _factory = null;
        _loadedPath = null;
        _factory = await Task.Run(() => Acceleration.CreateFactoryAsync(path), ct);
        _loadedPath = path;
    }

    /// <summary>
    /// Loads the model in the background if it is not in memory, so it is ready when the recording ends.
    /// </summary>
    public async Task EnsureLoadedAsync(string modelId)
    {
        try
        {
            var path = ModelManager.PathFor(modelId);
            if (!System.IO.File.Exists(path)) return;
            await _gate.WaitAsync();
            try { await LoadAsync(path, CancellationToken.None); }
            finally { _gate.Release(); }
        }
        catch { /* best effort */ }
    }

    /// <summary>Releases the model after <see cref="PerformanceTuning.IdleUnloadMinutes"/> without use. Never waits for a transcription in progress.</summary>
    void UnloadIfIdle()
    {
        try
        {
            int minutes = PerformanceTuning.IdleUnloadMinutes;
            if (minutes <= 0 || _factory == null) return;
            if (Environment.TickCount64 - Interlocked.Read(ref _lastUse) < minutes * 60000L) return;
            if (!_gate.Wait(0)) return;
            try { _factory?.Dispose(); _factory = null; _loadedPath = null; }
            finally { _gate.Release(); }
        }
        catch { }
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

    public void Dispose()
    {
        _idleTimer.Dispose();
        _factory?.Dispose();
    }
}
