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

	private readonly Timer _idleTimer;

	private long _lastUse = Environment.TickCount64;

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

	public Transcriber()
	{
		_idleTimer = new Timer(delegate
		{
			UnloadIfIdle();
		}, null, TimeSpan.FromMinutes(1.0), TimeSpan.FromMinutes(1.0));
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
			await LoadAsync(path, ct);
			string language2 = (modelId.EndsWith(".en", StringComparison.OrdinalIgnoreCase) ? "en" : (string.IsNullOrEmpty(language) ? "auto" : ModelInfo.BaseCode(language)));
			WhisperProcessorBuilder whisperProcessorBuilder = _factory.CreateBuilder().WithLanguage(language2).WithThreads(PerformanceTuning.WhisperThreads);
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
			Interlocked.Exchange(ref _lastUse, Environment.TickCount64);
			_gate.Release();
		}
	}

	private async Task LoadAsync(string path, CancellationToken ct)
	{
		Interlocked.Exchange(ref _lastUse, Environment.TickCount64);
		if (_factory == null || _loadedPath != path)
		{
			_factory?.Dispose();
			_factory = null;
			_loadedPath = null;
			_factory = await Task.Run(() => WhisperFactory.FromPath(path), ct);
			_loadedPath = path;
		}
	}

	/// <summary>
	/// Loads the model in the background if it is not in memory (after an idle
	/// unload or a model switch), so it is ready when the recording ends.
	/// </summary>
	public async Task EnsureLoadedAsync(string modelId)
	{
		try
		{
			string path = ModelManager.PathFor(modelId);
			if (!File.Exists(path))
			{
				return;
			}
			await _gate.WaitAsync();
			try
			{
				await LoadAsync(path, CancellationToken.None);
			}
			finally
			{
				_gate.Release();
			}
		}
		catch
		{
		}
	}

	private void UnloadIfIdle()
	{
		try
		{
			int minutes = PerformanceTuning.IdleUnloadMinutes;
			if (minutes <= 0 || _factory == null || Environment.TickCount64 - Interlocked.Read(ref _lastUse) < (long)minutes * 60000L || !_gate.Wait(0))
			{
				return;
			}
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
		catch
		{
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
		_idleTimer.Dispose();
		_factory?.Dispose();
	}
}
