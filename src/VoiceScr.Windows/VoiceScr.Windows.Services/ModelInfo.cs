using System.Collections.Generic;

namespace VoiceScr.Windows.Services;

public class ModelInfo
{
	public string Id { get; init; } = "";


	public string Name { get; init; } = "";


	public string Display { get; init; } = "";


	public string Description { get; init; } = "";


	public string ProviderId { get; init; } = "whisper";


	public string ProviderName { get; init; } = "Whisper";


	public ModelKind Kind { get; init; }

	public string Size { get; init; } = "";


	public double Speed { get; init; }

	public double Accuracy { get; init; }

	public double Ram { get; init; }

	public bool SupportsStreaming { get; init; }

	public bool Imported { get; init; }

	public IReadOnlyDictionary<string, string> Languages { get; init; } = new Dictionary<string, string>();


	public bool IsMultilingual => Languages.Count > 1;

	public bool SupportsLanguage(string code)
	{
		if (!string.IsNullOrEmpty(code) && !Languages.ContainsKey(code))
		{
			return Languages.ContainsKey(BaseCode(code));
		}
		return true;
	}

	public static string BaseCode(string c)
	{
		int num = c.IndexOfAny(new char[2] { '-', '_' });
		if (num <= 0)
		{
			return c;
		}
		return c.Substring(0, num);
	}
}
