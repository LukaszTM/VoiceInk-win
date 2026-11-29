using System.Text.RegularExpressions;

namespace VoiceScr.Windows.Services;

public static class AIEnhancementOutputFilter
{
	private static readonly Regex[] Patterns = new Regex[3]
	{
		new Regex("<thinking>.*?</thinking>", RegexOptions.Compiled | RegexOptions.Singleline),
		new Regex("<think>.*?</think>", RegexOptions.Compiled | RegexOptions.Singleline),
		new Regex("<reasoning>.*?</reasoning>", RegexOptions.Compiled | RegexOptions.Singleline)
	};

	public static string Filter(string text)
	{
		Regex[] patterns = Patterns;
		for (int i = 0; i < patterns.Length; i++)
		{
			text = patterns[i].Replace(text, "");
		}
		return text.Trim();
	}
}
