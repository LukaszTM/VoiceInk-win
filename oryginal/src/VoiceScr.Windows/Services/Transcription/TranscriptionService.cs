using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

/// <summary>Routes a dictation to local whisper.cpp or a cloud provider by cfg.ModelId.</summary>
public static class TranscriptionService
{
    static readonly Transcriber Local = new();

    /// <summary>Trim leading/trailing silence before transcribing (energy based). Default on.</summary>
    public static bool TrimSilence { get; set; } = true;

    public static string LocalRuntimeNote => Transcriber.RuntimeNote;

    public static void UnloadLocal() => Local.Unload();

    /// <summary>Starts loading the local model for <paramref name="modelId"/> without blocking (no-op for cloud models).</summary>
    public static void PreloadLocal(string? modelId)
    {
        try
        {
            var id = string.IsNullOrEmpty(modelId) ? "ggml-base" : modelId;
            var model = ModelCatalog.Find(id);
            if (model == null || model.Kind == ModelKind.Local)
            {
                var localId = model?.Id ?? id;
                Task.Run(() => Local.EnsureLoadedAsync(localId));
            }
        }
        catch { }
    }

    /// <summary>True when <paramref name="modelId"/> is a local model that is already downloaded.</summary>
    public static bool IsLocalReady(string? modelId)
    {
        var id = string.IsNullOrEmpty(modelId) ? "ggml-base" : modelId;
        var model = ModelCatalog.Find(id);
        if (model != null && model.Kind != ModelKind.Local) return false;
        return ModelManager.IsDownloaded(model?.Id ?? id);
    }

    /// <summary>Quick transcription of a recording in progress, for the live preview.</summary>
    public static async Task<string> PreviewLocalAsync(float[] samples16k, ResolvedConfig cfg, CancellationToken ct)
    {
        var id = string.IsNullOrEmpty(cfg.ModelId) ? "ggml-base" : cfg.ModelId;
        var model = ModelCatalog.Find(id);
        return await Local.TranscribeAsync(samples16k, model?.Id ?? id, cfg.Language, Array.Empty<string>(), ct);
    }

    /// <summary>Warm up the local model in the background (no-op for cloud/missing models). Waits a moment first so the app appears quickly on slow computers.</summary>
    public static Task PrewarmAsync(string modelId, string language)
    {
        if (!ModelManager.IsDownloaded(modelId)) return Task.CompletedTask;
        return Task.Run(async () =>
        {
            await Task.Delay(PerformanceTuning.PrewarmDelayMs);
            await Local.PrewarmAsync(modelId, language);
        });
    }

    public static async Task<string> TranscribeAsync(float[] samples16k, ResolvedConfig cfg, IReadOnlyList<string> vocabulary, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var id = string.IsNullOrEmpty(cfg.ModelId) ? "ggml-base" : cfg.ModelId;
        var model = ModelCatalog.Find(id);
        var audio = TrimSilence ? AudioUtil.TrimSilence(samples16k) : samples16k;
        if (audio.Length < AudioUtil.SampleRate / 10) return "";

        if (model == null || model.Kind == ModelKind.Local)
            return await Local.TranscribeAsync(audio, model?.Id ?? id, cfg.Language, vocabulary, ct);

        var lang = ModelCatalog.ResolveLanguage(model, cfg.Language);

        if (model.Kind == ModelKind.Custom)
        {
            var cm = ModelCatalog.FindCustom(model.Id) ?? throw new InvalidOperationException(Loc.T("Custom model no longer exists."));
            return await CloudClients.TranscribeCustomAsync(cm, audio, lang, ct);
        }

        var key = CloudKeys.Get(model.ProviderId);
        if (string.IsNullOrEmpty(key))
            throw new InvalidOperationException(Loc.F("No API key for {0}. Add one on the Models page.", model.ProviderName));
        return await CloudClients.TranscribeAsync(model, key, audio, lang, vocabulary, ct);
    }
}
