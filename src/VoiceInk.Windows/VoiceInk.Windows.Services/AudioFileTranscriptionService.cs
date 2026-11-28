using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class AudioFileTranscriptionService
{
	public static readonly string[] SupportedExtensions = new string[12]
	{
		".mp3", ".m4a", ".wav", ".flac", ".mp4", ".aac", ".wma", ".ogg", ".mov", ".mkv",
		".webm", ".aiff"
	};

	private const int Rate = 16000;

	private const double ChunkSeconds = 28.0;

	public static string FileFilter => Loc.T("Audio / video") + "|" + string.Join(";", SupportedExtensions.Select((string e) => "*" + e)) + "|" + Loc.T("All files") + "|*.*";

	public static float[] DecodeTo16kMono(string path)
	{
		using MediaFoundationReader waveProvider = new MediaFoundationReader(path);
		ISampleProvider sampleProvider = waveProvider.ToSampleProvider();
		int channels = sampleProvider.WaveFormat.Channels;
		if (sampleProvider.WaveFormat.SampleRate != 16000)
		{
			sampleProvider = new WdlResamplingSampleProvider(sampleProvider, 16000);
		}
		List<float> list = new List<float>(960000);
		float[] array = new float[16000 * channels];
		int num;
		while ((num = sampleProvider.Read(array.AsSpan())) > 0)
		{
			if (channels == 1)
			{
				for (int i = 0; i < num; i++)
				{
					list.Add(array[i]);
				}
				continue;
			}
			for (int j = 0; j + channels <= num; j += channels)
			{
				float num2 = 0f;
				for (int k = 0; k < channels; k++)
				{
					num2 += array[j + k];
				}
				list.Add(num2 / (float)channels);
			}
		}
		return list.ToArray();
	}

	private static List<(int start, int end)> Chunk(float[] s)
	{
		List<(int, int)> list = new List<(int, int)>();
		int num = 0;
		int num2 = 448000;
		int num3 = 800;
		while (num < s.Length)
		{
			int num4 = Math.Min(s.Length, num + num2);
			if (num4 < s.Length)
			{
				int num5 = Math.Max(num + num2 / 2, num4 - 80000);
				int num6 = num4;
				double num7 = double.MaxValue;
				for (int i = num5; i + num3 < num4; i += num3 / 2)
				{
					double num8 = 0.0;
					for (int j = 0; j < num3; j++)
					{
						num8 += (double)(s[i + j] * s[i + j]);
					}
					if (num8 < num7)
					{
						num7 = num8;
						num6 = i + num3 / 2;
					}
				}
				num4 = num6;
			}
			list.Add((num, num4));
			num = num4;
		}
		return list;
	}

	public static async Task<AudioTranscriptionResult> TranscribeFileAsync(string path, AudioTranscriptionOptions? options = null, IProgress<double>? progress = null, CancellationToken ct = default(CancellationToken))
	{
		string path2 = path;
		if (options == null)
		{
			options = new AudioTranscriptionOptions();
		}
		AppSettings settings = App.Instance.Settings;
		ResolvedConfig cfg = new ResolvedConfig
		{
			ModelId = (options.ModelId ?? settings.ModelName),
			Language = (options.Language ?? settings.Language),
			EnhanceEnabled = options.Enhance,
			PromptId = settings.ActivePromptId,
			AiModel = settings.ApiModel,
			ModeName = "Audio import"
		};
		progress?.Report(0.02);
		float[] samples = await Task.Run(() => DecodeTo16kMono(path2), ct);
		AudioTranscriptionResult result = new AudioTranscriptionResult
		{
			Path = path2,
			DurationSeconds = (double)samples.Length / 16000.0
		};
		if (samples.Length < 4000)
		{
			throw new InvalidOperationException(Loc.T("The file contains no audio."));
		}
		progress?.Report(0.08);
		List<(int start, int end)> chunks = Chunk(samples);
		Stopwatch sw = Stopwatch.StartNew();
		StringBuilder raw = new StringBuilder();
		StringBuilder fin = new StringBuilder();
		for (int i = 0; i < chunks.Count; i++)
		{
			ct.ThrowIfCancellationRequested();
			var (a, b) = chunks[i];
			if (b - a < 3200)
			{
				continue;
			}
			float[] array = new float[b - a];
			Array.Copy(samples, a, array, 0, array.Length);
			string text = await TranscriptionService.TranscribeAsync(array, cfg, DictionaryService.Vocabulary, ct);
			string text2 = DictionaryService.Apply(text ?? "");
			if (!string.IsNullOrWhiteSpace(text2))
			{
				result.Segments.Add(new TranscriptSegment((double)a / 16000.0, (double)b / 16000.0, text2));
				if (raw.Length > 0)
				{
					raw.Append(' ');
				}
				raw.Append((text ?? "").Trim());
				if (fin.Length > 0)
				{
					fin.Append(' ');
				}
				fin.Append(text2.Trim());
			}
			progress?.Report(0.08 + 0.87 * (double)(i + 1) / (double)chunks.Count);
		}
		sw.Stop();
		result.TranscriptionSeconds = sw.Elapsed.TotalSeconds;
		result.Raw = raw.ToString();
		result.Text = fin.ToString();
		if (string.IsNullOrWhiteSpace(result.Text))
		{
			throw new InvalidOperationException(Loc.T("No speech was detected."));
		}
		double enhanceSecs = 0.0;
		if (options.Enhance)
		{
			try
			{
				DateTime t0 = DateTime.Now;
				string text3 = await EnhancementService.EnhanceAsync(result.Text, cfg, new DictationContext(), ct);
				if (!string.IsNullOrWhiteSpace(text3))
				{
					result.Text = text3.Trim();
					result.Enhanced = true;
				}
				enhanceSecs = (DateTime.Now - t0).TotalSeconds;
			}
			catch (OperationCanceledException)
			{
				throw;
			}
			catch (Exception ex2)
			{
				DataLog.Write("Import enhancement failed: " + ex2.Message);
			}
		}
		if (options.SaveToHistory)
		{
			HistoryEntry historyEntry = new HistoryEntry
			{
				Raw = result.Raw,
				Text = result.Text,
				Enhanced = result.Enhanced,
				Seconds = result.DurationSeconds,
				ModelId = cfg.ModelId,
				ModeName = "Audio import",
				Language = cfg.Language,
				TranscriptionSeconds = result.TranscriptionSeconds,
				EnhancementSeconds = enhanceSecs,
				Source = "import:" + Path.GetFileName(path2)
			};
			if (result.Enhanced)
			{
				historyEntry.EnhancementModel = cfg.AiModel;
			}
			App.Instance.History.Add(historyEntry, (result.DurationSeconds > 600.0) ? null : samples);
		}
		progress?.Report(1.0);
		return result;
	}
}
