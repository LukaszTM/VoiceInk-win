using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class ShortcutActions
{
	public static string DisplayName(ShortcutAction a)
	{
		return a switch
		{
			ShortcutAction.Primary => Loc.T("Primary recording shortcut"), 
			ShortcutAction.Secondary => Loc.T("Secondary recording shortcut"), 
			ShortcutAction.Cancel => Loc.T("Cancel recording"), 
			ShortcutAction.PasteLast => Loc.T("Paste last transcription"), 
			ShortcutAction.RetryLast => Loc.T("Retry last transcription"), 
			_ => Loc.F("Switch to mode {0}", (int)(a - 5 + 1)), 
		};
	}

	public static bool IsRecording(ShortcutAction a)
	{
		if ((uint)a <= 1u)
		{
			return true;
		}
		return false;
	}

	public static bool IsMode(ShortcutAction a)
	{
		return a >= ShortcutAction.Mode1;
	}

	public static int ModeIndex(ShortcutAction a)
	{
		return (int)(a - 5);
	}
}
