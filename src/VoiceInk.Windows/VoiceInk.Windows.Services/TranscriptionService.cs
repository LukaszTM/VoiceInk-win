using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class TranscriptionService
{
	private static readonly Transcriber Local = new Transcriber();

	public static bool TrimSilence { get; set; } = true;


	public static string LocalRuntimeNote => Transcriber.RuntimeNote;

	public static void UnloadLocal()
	{
		Local.Unload();
	}

	/// <summary>Starts loading the local model for <paramref name="modelId"/> without blocking.</summary>
	public static void PreloadLocal(string? modelId)
	{
		try
		{
			string text = (string.IsNullOrEmpty(modelId) ? "ggml-base" : modelId);
			ModelInfo modelInfo = ModelCatalog.Find(text);
			if (modelInfo == null || modelInfo.Kind == ModelKind.Local)
			{
				string id = modelInfo?.Id ?? text;
				Task.Run(() => Local.EnsureLoadedAsync(id));
			}
		}
		catch
		{
		}
	}

	/// <summary>True when <paramref name="modelId"/> is a local model that is already downloaded.</summary>
	public static bool IsLocalReady(string? modelId)
	{
		string text = (string.IsNullOrEmpty(modelId) ? "ggml-base" : modelId);
		ModelInfo modelInfo = ModelCatalog.Find(text);
		if (modelInfo != null && modelInfo.Kind != ModelKind.Local)
		{
			return false;
		}
		return ModelManager.IsDownloaded(modelInfo?.Id ?? text);
	}

	/// <summary>Quick transcription of a recording in progress, for the live preview.</summary>
	public static async Task<string> PreviewLocalAsync(float[] samples16k, ResolvedConfig cfg, CancellationToken ct)
	{
		string text = (string.IsNullOrEmpty(cfg.ModelId) ? "ggml-base" : cfg.ModelId);
		ModelInfo modelInfo = ModelCatalog.Find(text);
		return await Local.TranscribeAsync(samples16k, modelInfo?.Id ?? text, cfg.Language, Array.Empty<string>(), ct);
	}

	public static Task PrewarmAsync(string modelId, string language)
	{
		string modelId2 = modelId;
		string language2 = language;
		if (!ModelManager.IsDownloaded(modelId2))
		{
			return Task.CompletedTask;
		}
		return Task.Run(async delegate
		{
			await Task.Delay(PerformanceTuning.PrewarmDelayMs);
			await Local.PrewarmAsync(modelId2, language2);
		});
	}

	public static async Task<string> TranscribeAsync(float[] samples16k, ResolvedConfig cfg, IReadOnlyList<string> vocabulary, CancellationToken ct = default(CancellationToken))
	{
		ct.ThrowIfCancellationRequested();
		string text = (string.IsNullOrEmpty(cfg.ModelId) ? "ggml-base" : cfg.ModelId);
		ModelInfo modelInfo = ModelCatalog.Find(text);
		float[] array = (TrimSilence ? AudioUtil.TrimSilence(samples16k) : samples16k);
		if (array.Length < 1600)
		{
			return "";
		}
		if (modelInfo == null || modelInfo.Kind == ModelKind.Local)
		{
			return await Local.TranscribeAsync(array, modelInfo?.Id ?? text, cfg.Language, vocabulary, ct);
		}
		string lang = ModelCatalog.ResolveLanguage(modelInfo, cfg.Language);
		if (modelInfo.Kind == ModelKind.Custom)
		{
			return await CloudClients.TranscribeCustomAsync(ModelCatalog.FindCustom(modelInfo.Id) ?? throw new InvalidOperationException(Loc.T("Custom model no longer exists.")), array, lang, ct);
		}
		string text2 = CloudKeys.Get(modelInfo.ProviderId);
		if (string.IsNullOrEmpty(text2))
		{
			throw new InvalidOperationException(Loc.F("No API key for {0}. Add one on the Models page.", modelInfo.ProviderName));
		}
		return await CloudClients.TranscribeAsync(modelInfo, text2, array, lang, vocabulary, ct);
	}
}
