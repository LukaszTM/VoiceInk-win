using System;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public class EnhancementException : Exception
{
	public static EnhancementException NotConfigured => new EnhancementException(Loc.T("AI provider not configured. Please check your API key."));

	public static EnhancementException Failed => new EnhancementException(Loc.T("AI enhancement failed to process the text."));

	public static EnhancementException Timeout => new EnhancementException(Loc.T("Enhancement request timed out. Check your connection or increase the timeout duration."));

	public static EnhancementException Network => new EnhancementException(Loc.T("Network connection failed. Check your internet."));

	public static EnhancementException RateLimit => new EnhancementException(Loc.T("Rate limit exceeded. Please try again later."));

	public static EnhancementException Server => new EnhancementException(Loc.T("The AI provider's server encountered an error. Please try again later."));

	public static EnhancementException Truncated => new EnhancementException(Loc.T("The AI provider stopped before completing the enhancement."));

	public EnhancementException(string message, Exception? inner = null)
		: base(message, inner)
	{
	}
}
