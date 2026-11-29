using System;

namespace VoiceScr.Windows.Services;

public class AutoLearnProposal
{
	public Guid Id { get; set; } = Guid.NewGuid();


	public string Source { get; set; } = "";


	public string Destination { get; set; } = "";


	public string? App { get; set; }

	public DateTime Date { get; set; } = DateTime.Now;

}
