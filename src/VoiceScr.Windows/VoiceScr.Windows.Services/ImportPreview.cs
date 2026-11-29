using System.Collections.Generic;

namespace VoiceScr.Windows.Services;

public class ImportPreview
{
	public int DuplicateWords;

	public int DuplicateRules;

	public int InvalidRules;

	public List<string> Words { get; } = new List<string>();


	public List<(string original, string replacement)> Rules { get; } = new List<(string, string)>();

}
