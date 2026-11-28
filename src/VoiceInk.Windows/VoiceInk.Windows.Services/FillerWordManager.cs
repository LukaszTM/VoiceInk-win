using System;
using System.Collections.Generic;

namespace VoiceInk.Windows.Services;

public static class FillerWordManager
{
	public static readonly string[] DefaultFillerWords = new string[12]
	{
		"uh", "um", "uhm", "umm", "uhh", "uhhh", "hmm", "hm", "mmm", "mm",
		"mh", "ehh"
	};

	public static IReadOnlyList<string> Words => DataSettings.Current.FillerWords;

	public static bool Add(string word)
	{
		string i = (word ?? "").Trim().ToLowerInvariant();
		if (i.Length == 0)
		{
			return false;
		}
		List<string> fillerWords = DataSettings.Current.FillerWords;
		if (fillerWords.Exists((string w) => w.Equals(i, StringComparison.OrdinalIgnoreCase)))
		{
			return false;
		}
		fillerWords.Add(i);
		DataSettings.Save();
		return true;
	}

	public static void Remove(string word)
	{
		string word2 = word;
		DataSettings.Current.FillerWords.RemoveAll((string w) => w.Equals(word2, StringComparison.OrdinalIgnoreCase));
		DataSettings.Save();
	}

	public static void Reset()
	{
		DataSettings.Current.FillerWords = new List<string>(DefaultFillerWords);
		DataSettings.Save();
	}

	public static void RemoveWord(string word)
	{
		Remove(word);
	}

	public static void ResetToDefaults()
	{
		Reset();
	}
}
