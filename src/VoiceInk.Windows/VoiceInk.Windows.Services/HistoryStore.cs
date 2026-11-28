using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows;
using NAudio.Wave;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public sealed class HistoryStore
{
	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = false
	};

	private object _saveLock = new object();

	private static string FilePath => Path.Combine(AppSettings.Dir, "history.json");

	public static string AudioDir => Path.Combine(AppSettings.Dir, "audio");

	public ObservableCollection<HistoryEntry> Items { get; } = new ObservableCollection<HistoryEntry>();


	public int TotalWords => Items.Sum((HistoryEntry i) => i.Words);

	public event Action? Changed;

	public HistoryStore()
	{
		try
		{
			if (File.Exists(FilePath))
			{
				HistoryEntry[] array = JsonSerializer.Deserialize<HistoryEntry[]>(File.ReadAllText(FilePath)) ?? Array.Empty<HistoryEntry>();
				foreach (HistoryEntry item in array)
				{
					Items.Add(item);
				}
			}
		}
		catch (Exception ex)
		{
			DataLog.Write("History load failed: " + ex.Message);
		}
		try
		{
			Sweep();
		}
		catch (Exception ex2)
		{
			DataLog.Write("History sweep failed: " + ex2.Message);
		}
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			ThemeService.Apply();
			_ = DictionaryService.Vocabulary;
		});
	}

	public void Add(HistoryEntry e, float[]? audio = null)
	{
		if (audio != null && audio.Length != 0 && DataSettings.Current.SaveAudio && string.IsNullOrEmpty(e.AudioFile))
		{
			try
			{
				Directory.CreateDirectory(AudioDir);
				string text = $"{e.Time:yyyyMMdd-HHmmss}-{e.Id.ToString("N").Substring(0, 8)}.wav";
				WriteWav(Path.Combine(AudioDir, text), audio);
				e.AudioFile = text;
			}
			catch (Exception ex)
			{
				DataLog.Write("Saving audio failed: " + ex.Message);
			}
		}
		Items.Insert(0, e);
		Trim();
		Save();
		Sweep();
		this.Changed?.Invoke();
	}

	public void Update(HistoryEntry e)
	{
		Save();
		this.Changed?.Invoke();
	}

	public void Remove(HistoryEntry e)
	{
		RemoveMany(new HistoryEntry[1] { e });
	}

	public void RemoveMany(IEnumerable<HistoryEntry> entries)
	{
		foreach (HistoryEntry item in entries.ToList())
		{
			DeleteAudio(item);
			Items.Remove(item);
		}
		Save();
		this.Changed?.Invoke();
	}

	public void Clear()
	{
		foreach (HistoryEntry item in Items)
		{
			DeleteAudio(item);
		}
		Items.Clear();
		Save();
		this.Changed?.Invoke();
	}

	private void Trim()
	{
		int num = Math.Max(50, DataSettings.Current.MaxHistoryEntries);
		while (Items.Count > num)
		{
			ObservableCollection<HistoryEntry> items = Items;
			DeleteAudio(items[items.Count - 1]);
			Items.RemoveAt(Items.Count - 1);
		}
	}

	private static void DeleteAudio(HistoryEntry e)
	{
		try
		{
			if (e.AudioPath != null && File.Exists(e.AudioPath))
			{
				File.Delete(e.AudioPath);
			}
		}
		catch
		{
		}
		e.AudioFile = null;
	}

	private void Save()
	{
		lock (_saveLock)
		{
			try
			{
				Directory.CreateDirectory(AppSettings.Dir);
				string text = FilePath + ".tmp";
				File.WriteAllText(text, JsonSerializer.Serialize(Items.ToArray(), Json));
				File.Move(text, FilePath, overwrite: true);
			}
			catch (Exception ex)
			{
				DataLog.Write("History save failed: " + ex.Message);
			}
		}
	}

	public int Sweep()
	{
		DataSettings current = DataSettings.Current;
		int num = 0;
		bool flag = false;
		if (current.TranscriptRetentionDays > 0)
		{
			DateTime cutoff2 = DateTime.Now.AddDays(-current.TranscriptRetentionDays);
			foreach (HistoryEntry item in Items.Where((HistoryEntry i) => i.Time < cutoff2).ToList())
			{
				DeleteAudio(item);
				Items.Remove(item);
				num++;
				flag = true;
			}
		}
		if (current.AudioRetentionDays > 0)
		{
			DateTime cutoff = DateTime.Now.AddDays(-current.AudioRetentionDays);
			foreach (HistoryEntry item2 in Items.Where((HistoryEntry i) => i.Time < cutoff && i.AudioFile != null).ToList())
			{
				DeleteAudio(item2);
				flag = true;
			}
		}
		try
		{
			if (Directory.Exists(AudioDir))
			{
				HashSet<string> hashSet = new HashSet<string>(from i in Items
					where i.AudioFile != null
					select i.AudioFile, StringComparer.OrdinalIgnoreCase);
				string[] files = Directory.GetFiles(AudioDir, "*.wav");
				foreach (string path in files)
				{
					if (!hashSet.Contains(Path.GetFileName(path)) && File.GetLastWriteTime(path) < DateTime.Now.AddHours(-1.0))
					{
						File.Delete(path);
					}
				}
			}
		}
		catch
		{
		}
		if (flag)
		{
			Save();
			this.Changed?.Invoke();
		}
		return num;
	}

	public long AudioBytes()
	{
		try
		{
			return Directory.Exists(AudioDir) ? Directory.GetFiles(AudioDir).Sum((string f) => new FileInfo(f).Length) : 0;
		}
		catch
		{
			return 0L;
		}
	}

	public static void WriteWav(string path, float[] samples16k)
	{
		using WaveFileWriter waveFileWriter = new WaveFileWriter(path, new WaveFormat(16000, 16, 1));
		byte[] array = new byte[32000];
		for (int i = 0; i < samples16k.Length; i += 16000)
		{
			int num = Math.Min(16000, samples16k.Length - i);
			for (int j = 0; j < num; j++)
			{
				short num2 = (short)Math.Clamp((int)Math.Round(samples16k[i + j] * 32767f), -32768, 32767);
				array[j * 2] = (byte)((uint)num2 & 0xFFu);
				array[j * 2 + 1] = (byte)((uint)(num2 >> 8) & 0xFFu);
			}
			waveFileWriter.Write(array, 0, num * 2);
		}
	}

	public static float[]? LoadSamples(HistoryEntry e)
	{
		string audioPath = e.AudioPath;
		if (audioPath == null || !File.Exists(audioPath))
		{
			return null;
		}
		try
		{
			return AudioFileTranscriptionService.DecodeTo16kMono(audioPath);
		}
		catch (Exception ex)
		{
			DataLog.Write("LoadSamples: " + ex.Message);
			return null;
		}
	}

	public static void ExportCsv(string path, IEnumerable<HistoryEntry> entries)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("Original Transcript,Enhanced Transcript,Enhancement Model,Prompt Name,Transcription Model,Mode,Enhancement Time,Transcription Time,Timestamp,Duration\n");
		foreach (HistoryEntry entry in entries)
		{
			string s = ((entry.Raw.Length > 0) ? entry.Raw : entry.Text);
			stringBuilder.Append(Esc(s)).Append(',').Append(Esc(entry.Enhanced ? entry.Text : ""))
				.Append(',')
				.Append(Esc(entry.EnhancementModel ?? ""))
				.Append(',')
				.Append(Esc(entry.PromptName ?? ""))
				.Append(',')
				.Append(Esc(entry.ModelId))
				.Append(',')
				.Append(Esc(entry.ModeName))
				.Append(',')
				.Append(entry.EnhancementSeconds.ToString("0.###", CultureInfo.InvariantCulture))
				.Append(',')
				.Append(entry.TranscriptionSeconds.ToString("0.###", CultureInfo.InvariantCulture))
				.Append(',')
				.Append(entry.Time.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ"))
				.Append(',')
				.Append(entry.Seconds.ToString("0.###", CultureInfo.InvariantCulture))
				.Append('\n');
		}
		File.WriteAllText(path, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
	}

	private static string Esc(string s)
	{
		s = s.Replace("\"", "\"\"");
		if (s.IndexOfAny(new char[4] { ',', '\n', '\r', '"' }) < 0)
		{
			return s;
		}
		return "\"" + s + "\"";
	}
}
