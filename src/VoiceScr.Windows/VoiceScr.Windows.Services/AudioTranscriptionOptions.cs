namespace VoiceScr.Windows.Services;

public class AudioTranscriptionOptions
{
	public string? ModelId { get; set; }

	public string? Language { get; set; }

	public bool Enhance { get; set; }

	public bool SaveToHistory { get; set; } = true;

}
