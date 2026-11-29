using System;

namespace VoiceScr.Windows.Services;

[Flags]
public enum ShortcutMods
{
	None = 0,
	Ctrl = 1,
	Alt = 2,
	Shift = 4,
	Win = 8
}
