using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

/// <summary>Routes a dictation to local whisper.cpp or a cloud provider by cfg.ModelId.</summary>
public static class TranscriptionService
{
    static readonly Transcriber Local = new();

    /// <summary>Trim leading/trailing silence before transcribing (energy based). Default on.</summary>
    public static bool TrimSilence { get; set; } = true;

    public static string LocalRuntimeNote => Transcriber.RuntimeNote;

    public static void UnloadLocal() => Local.Unload();

    /// <summary>Warm up the local model in the background (no-op for cloud/missing models).</summary>
    public static Task PrewarmAsync(string modelId, string language)
        => ModelManager.IsDownloaded(modelId) ? Task.Run(() => Local.PrewarmAsync(modelId, language)) : Task.CompletedTask;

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
