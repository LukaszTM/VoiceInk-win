using System;

namespace VoiceInk.Windows.Services;

public class AiProviderInfo
{
	public string Id { get; init; } = "";


	public string Name { get; init; } = "";


	public ProviderKind Kind { get; init; }

	public string DefaultBaseUrl { get; init; } = "";


	public string DefaultModel { get; init; } = "";


	public string[] Models { get; init; } = Array.Empty<string>();


	public bool RequiresKey { get; init; } = true;


	public bool EditableBaseUrl { get; init; }

	public override string ToString()
	{
		return Name;
	}
}
