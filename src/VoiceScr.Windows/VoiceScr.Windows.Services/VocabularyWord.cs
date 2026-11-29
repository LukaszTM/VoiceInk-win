using System;

namespace VoiceScr.Windows.Services;

public class VocabularyWord
{
	public Guid Id { get; set; } = Guid.NewGuid();


	public string Word { get; set; } = "";


	public DateTime DateAdded { get; set; } = DateTime.Now;

}
