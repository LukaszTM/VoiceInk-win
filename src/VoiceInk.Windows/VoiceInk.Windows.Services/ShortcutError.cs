namespace VoiceInk.Windows.Services;

public enum ShortcutError
{
	None,
	PlainKeyNeedsModifier,
	ShiftNeedsMoreModifiers,
	ReservedBySystem,
	AlreadyUsed,
	UnsupportedMouse
}
