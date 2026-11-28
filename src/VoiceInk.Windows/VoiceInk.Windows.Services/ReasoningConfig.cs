using System.Collections.Generic;

namespace VoiceInk.Windows.Services;

public static class ReasoningConfig
{
	private static readonly HashSet<string> GeminiLow = new HashSet<string> { "gemini-3.8-flash", "gemini-3.7-flash", "gemini-3.1-pro-preview" };

	private static readonly HashSet<string> GeminiMinimal = new HashSet<string> { "gemini-3.6-flash", "gemini-3.5-flash-lite", "gemini-3.5-flash", "gemini-3.1-flash-lite" };

	private static readonly HashSet<string> OpenAINone = new HashSet<string> { "gpt-6-luna", "gpt-6-sol", "gpt-5.6-luna", "gpt-5.6-terra", "gpt-5.6-sol", "gpt-5.5", "gpt-5.4", "gpt-5.4-mini", "gpt-5.4-nano" };

	public static string? GeminiThinkingLevel(string model)
	{
		if (!GeminiMinimal.Contains(model))
		{
			if (!GeminiLow.Contains(model))
			{
				return null;
			}
			return "low";
		}
		return "minimal";
	}

	public static string? ReasoningEffort(string providerId, string model)
	{
		switch (providerId)
		{
		case "openai":
			return OpenAINone.Contains(model) ? "none" : null;
		case "cerebras":
			return (model == "gpt-oss-120b") ? "low" : ((model == "qwen-3.8-27b") ? "none" : null);
		case "groq":
		{
			bool flag = ((model == "openai/gpt-oss-120b" || model == "openai/gpt-oss-20b") ? true : false);
			return flag ? "low" : ((model == "qwen/qwen3.8-27b") ? "none" : null);
		}
		default:
			return null;
		}
	}

	public static Dictionary<string, object>? ExtraBody(string providerId, string model)
	{
		if (providerId == "cerebras" && model == "gpt-oss-120b")
		{
			return new Dictionary<string, object> { ["reasoning_format"] = "hidden" };
		}
		bool flag = providerId == "groq";
		if (flag)
		{
			bool flag2 = ((model == "openai/gpt-oss-120b" || model == "openai/gpt-oss-20b") ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return new Dictionary<string, object> { ["include_reasoning"] = false };
		}
		return null;
	}
}
