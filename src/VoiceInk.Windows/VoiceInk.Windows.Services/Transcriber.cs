using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace VoiceInk.Windows.Services;

public sealed class Transcriber : IDisposable
{
	private WhisperFactory? _factory;

	private string? _loadedPath;

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	private static readonly Regex NonSpeech = new Regex("\\[(BLANK_AUDIO|MUSIC|NOISE|SILENCE|Music|Silence|Applause|Laughter)\\]|\\((music|silence|noise)\\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	public static string RuntimeNote
	{
		get
		{
			try
			{
				RuntimeLibrary? loadedLibrary = RuntimeOptions.LoadedLibrary;
				if (loadedLibrary.HasValue)
				{
					return $"Runtime: {loadedLibrary}" + (loadedLibrary.ToString().Contains("Cpu", StringComparison.OrdinalIgnoreCase) ? " (no GPU acceleration; add Whisper.net.Runtime.Cuda/Vulkan to enable)" : "");
				}
			}
			catch
			{
			}
			return "Runtime: whisper.cpp CPU (loads on first transcription)";
		}
	}

	public Task<string> TranscribeAsync(float[] samples, AppSettings s)
	{
		return TranscribeAsync(samples, s.ModelName, s.Language, s.Vocabulary, CancellationToken.None);
	}

	public async Task<string> TranscribeAsync(float[] samples, string modelId, string language, IReadOnlyList<string> vocabulary, CancellationToken ct)
	{
		string path = ModelManager.PathFor(modelId);
		if (!File.Exists(path))
		{
			throw new InvalidOperationException("Model '" + modelId + "' is not downloaded. Open the Models page to download it.");
		}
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
			string language2 = (modelId.EndsWith(".en", StringComparison.OrdinalIgnoreCase) ? "en" : (string.IsNullOrEmpty(language) ? "auto" : ModelInfo.BaseCode(language)));
			WhisperProcessorBuilder whisperProcessorBuilder = _factory.CreateBuilder().WithLanguage(language2).WithThreads(Math.Max(2, Environment.ProcessorCount));
			if (vocabulary.Count > 0)
			{
				string text = string.Join(", ", vocabulary);
				if (text.Length > 800)
				{
					text = text.Substring(0, 800);
				}
				whisperProcessorBuilder = whisperProcessorBuilder.WithPrompt(text);
			}
			using WhisperProcessor processor = whisperProcessorBuilder.Build();
			StringBuilder sb = new StringBuilder();
			await foreach (SegmentData item in processor.ProcessAsync(samples, ct))
			{
				sb.Append(item.Text);
			}
			return NonSpeech.Replace(sb.ToString(), "").Trim();
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task PrewarmAsync(string modelId, string language)
	{
		try
		{
			Random random = new Random(1);
			float[] array = new float[32000];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = (float)(random.NextDouble() - 0.5) * 0.02f;
			}
			await TranscribeAsync(array, modelId, language, Array.Empty<string>(), CancellationToken.None);
		}
		catch
		{
		}
	}

	public void Unload()
	{
		_gate.Wait();
		try
		{
			_factory?.Dispose();
			_factory = null;
			_loadedPath = null;
		}
		finally
		{
			_gate.Release();
		}
	}

	public void Dispose()
	{
		_factory?.Dispose();
	}
}
