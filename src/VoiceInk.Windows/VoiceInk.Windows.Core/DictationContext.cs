namespace VoiceInk.Windows.Core;

public class DictationContext
{
	public WindowInfo? Window { get; set; }

	public string? SelectedText { get; set; }

	public string? ClipboardText { get; set; }

	public string? ScreenText { get; set; }
}
