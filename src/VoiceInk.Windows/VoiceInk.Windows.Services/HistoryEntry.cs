using System;
using System.IO;
using System.Text.Json.Serialization;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public class HistoryEntry
{
	public Guid Id { get; set; } = Guid.NewGuid();


	public DateTime Time { get; set; } = DateTime.Now;


	public string Raw { get; set; } = "";


	public string Text { get; set; } = "";


	public bool Enhanced { get; set; }

	public double Seconds { get; set; }

	public string ModelId { get; set; } = "";


	public string ModeName { get; set; } = "";


	public string Language { get; set; } = "";


	public string? AudioFile { get; set; }

	public string? EnhancementModel { get; set; }

	public string? PromptName { get; set; }

	public double TranscriptionSeconds { get; set; }

	public double EnhancementSeconds { get; set; }

	public string Source { get; set; } = "dictation";


	[JsonIgnore]
	public string WordsLabel => Loc.F("words: {0}", Words);

	[JsonIgnore]
	public string TimeText => Time.ToString("yyyy-MM-dd HH:mm");

	[JsonIgnore]
	public int Words => TextProcessor.CountWords(Text);

	[JsonIgnore]
	public string Preview
	{
		get
		{
			if (Text.Length <= 140)
			{
				return Text.Replace('\n', ' ');
			}
			return Text.Substring(0, 140).Replace('\n', ' ') + "...";
		}
	}

	[JsonIgnore]
	public string? AudioPath
	{
		get
		{
			if (!string.IsNullOrEmpty(AudioFile))
			{
				return Path.Combine(HistoryStore.AudioDir, AudioFile);
			}
			return null;
		}
	}

	[JsonIgnore]
	public bool HasAudio
	{
		get
		{
			if (AudioPath != null)
			{
				return File.Exists(AudioPath);
			}
			return false;
		}
	}
}
