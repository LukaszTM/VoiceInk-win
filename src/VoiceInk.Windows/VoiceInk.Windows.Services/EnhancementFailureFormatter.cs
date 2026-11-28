using System;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class EnhancementFailureFormatter
{
	public static string Description(Exception ex)
	{
		string text = (ex.Message ?? "").Trim();
		if (text.Length <= 0)
		{
			return Loc.T("AI enhancement failed to process the text.");
		}
		return text;
	}

	public static string Message(Exception ex)
	{
		return Message(Description(ex));
	}

	public static string Message(string description)
	{
		return Loc.T("Enhancement failed: ") + description;
	}

	public static string ReEnhancementMessage(string description)
	{
		return Loc.T("Re-enhancement failed: ") + description;
	}

	public static string TranscriptionSavedMessage(string description)
	{
		return Loc.T("Transcription saved, but enhancement failed: ") + description;
	}
}
