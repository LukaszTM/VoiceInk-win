using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.Core;

public static class TextProcessor
{
	private static readonly Regex StretchedFillers = new Regex("(?<![\\p{L}\\p{N}])(?:u+h+m*|u+m+|e+r+m*|h+m+|m+h+m+|eee+|yyy+|yhm+)(?![\\p{L}\\p{N}])[,.]?\\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex Annotations = new Regex("\\[(?:BLANK_AUDIO|MUSIC|NOISE|SILENCE)\\]|\\((?:music|silence|noise)\\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	public static string StripAnnotations(string text)
	{
		return Annotations.Replace(text, " ");
	}

	public static string RemoveFillers(string text, IEnumerable<string> fillers)
	{
		List<string> list = (from f in fillers
			where !string.IsNullOrWhiteSpace(f)
			select Regex.Escape(f.Trim())).ToList();
		if (list.Count > 0)
		{
			text = new Regex("(?<![\\p{L}\\p{N}])(?:" + string.Join("|", list) + ")(?![\\p{L}\\p{N}])[,.]?\\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Replace(text, "");
			if (fillers.Any((string f) => f.Equals("um", StringComparison.OrdinalIgnoreCase) || f.Equals("uh", StringComparison.OrdinalIgnoreCase)))
			{
				text = StretchedFillers.Replace(text, "");
			}
		}
		return text;
	}

	public static string NormalizeSpaces(string text)
	{
		return Regex.Replace(text, "[ \\t]{2,}", " ").Trim();
	}

	public static string Clean(string text, AppSettings s)
	{
		text = StripAnnotations(text);
		if (s.RemoveFillers)
		{
			text = RemoveFillers(text, FillerWordManager.Words);
		}
		foreach (Replacement replacement in s.Replacements)
		{
			if (!string.IsNullOrWhiteSpace(replacement.Original))
			{
				string pattern = "(?<![\\p{L}\\p{N}])" + Regex.Escape(replacement.Original.Trim()) + "(?![\\p{L}\\p{N}])";
				string repl = replacement.Replacement_;
				text = Regex.Replace(text, pattern, (Match _) => repl, RegexOptions.IgnoreCase);
			}
		}
		return NormalizeSpaces(text);
	}

	public static string StripReasoning(string text)
	{
		string[] array = new string[3] { "thinking", "think", "reasoning" };
		foreach (string value in array)
		{
			text = Regex.Replace(text, $"<{value}>.*?</{value}>", "", RegexOptions.Singleline);
		}
		return text.Trim();
	}

	public static int CountWords(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return 0;
		}
		return text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
	}
}
