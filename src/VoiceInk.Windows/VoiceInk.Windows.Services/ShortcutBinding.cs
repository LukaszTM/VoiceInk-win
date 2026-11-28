namespace VoiceInk.Windows.Services;

public sealed class ShortcutBinding
{
	public ShortcutAction Action { get; set; }

	public Shortcut? Shortcut { get; set; }

	public RecordingMode Mode { get; set; } = RecordingMode.PushToTalk;

}
