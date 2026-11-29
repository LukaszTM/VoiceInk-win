using System;

namespace VoiceScr.Windows.Core;

public class PromptEntry
{
	public Guid Id { get; set; } = Guid.NewGuid();


	public string Title { get; set; } = "";


	public string Text { get; set; } = "";


	public bool UseSystemInstructions { get; set; } = true;


	public override string ToString()
	{
		return Title;
	}
}
