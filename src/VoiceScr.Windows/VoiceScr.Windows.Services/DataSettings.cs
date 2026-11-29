using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public class DataSettings
{
	private static DataSettings? _current;

	public string Theme { get; set; } = "system";


	public bool StartMinimized { get; set; }

	public bool OnboardingDone { get; set; }

	public bool PhoneticMatching { get; set; } = true;


	public bool ParagraphFormatting { get; set; }

	public bool AutoLearn { get; set; } = true;


	public List<string> FillerWords { get; set; } = new List<string>(FillerWordManager.DefaultFillerWords);


	public string VocabularySort { get; set; } = "wordAsc";


	public string ReplacementSort { get; set; } = "originalAsc";


	public bool MigratedLegacyDictionary { get; set; }

	public bool SaveAudio { get; set; } = true;


	public int TranscriptRetentionDays { get; set; }

	public int AudioRetentionDays { get; set; }

	public int MaxHistoryEntries { get; set; } = 5000;


	public bool ImportEnhance { get; set; }

	public bool ImportSaveHistory { get; set; } = true;


	[JsonIgnore]
	public static DataSettings Current => _current ?? (_current = JsonStore.Load<DataSettings>("data-settings"));

	public static void Save()
	{
		if (_current != null)
		{
			try
			{
				JsonStore.Save("data-settings", _current);
			}
			catch (Exception ex)
			{
				DataLog.Write("DataSettings.Save: " + ex.Message);
			}
		}
	}

	public static void Reload()
	{
		_current = null;
	}
}
