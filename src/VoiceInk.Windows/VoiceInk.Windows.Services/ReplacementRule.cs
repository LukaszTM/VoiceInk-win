using System;

namespace VoiceInk.Windows.Services;

public class ReplacementRule
{
	public Guid Id { get; set; } = Guid.NewGuid();


	public string Original { get; set; } = "";


	public string Replacement { get; set; } = "";


	public DateTime DateAdded { get; set; } = DateTime.Now;

}
