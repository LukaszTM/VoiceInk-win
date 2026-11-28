using System;

namespace VoiceInk.Windows.Services;

public class AssistantMessage
{
	public Guid Id { get; } = Guid.NewGuid();


	public AssistantRole Role { get; init; }

	public string Content { get; init; } = "";


	public DateTime CreatedAt { get; } = DateTime.Now;

}
