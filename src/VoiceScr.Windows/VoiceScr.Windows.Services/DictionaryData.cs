using System.Collections.Generic;

namespace VoiceScr.Windows.Services;

public class DictionaryData
{
	public List<VocabularyWord> Words { get; set; } = new List<VocabularyWord>();


	public List<ReplacementRule> Rules { get; set; } = new List<ReplacementRule>();

}
