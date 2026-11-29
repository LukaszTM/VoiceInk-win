using System.Linq;

namespace VoiceScr.Windows.Services;

public static class AiProviders
{
	public const string OpenAI = "openai";

	public const string Anthropic = "anthropic";

	public const string Gemini = "gemini";

	public const string Groq = "groq";

	public const string Cerebras = "cerebras";

	public const string Mistral = "mistral";

	public const string OpenRouter = "openrouter";

	public const string XAI = "xai";

	public const string Ollama = "ollama";

	public const string LmStudio = "lmstudio";

	public const string Custom = "custom";

	public const string LocalCli = "localcli";

	public static readonly AiProviderInfo[] All = new AiProviderInfo[12]
	{
		new AiProviderInfo
		{
			Id = "openai",
			Name = "OpenAI",
			Kind = ProviderKind.OpenAICompat,
			DefaultBaseUrl = "https://api.openai.com/v1",
			DefaultModel = "gpt-4o-mini",
			Models = new string[9] { "gpt-4o-mini", "gpt-4o", "gpt-4.1", "gpt-4.1-mini", "gpt-4.1-nano", "gpt-5.4", "gpt-5.4-mini", "gpt-5.4-nano", "gpt-5.5" }
		},
		new AiProviderInfo
		{
			Id = "anthropic",
			Name = "Anthropic",
			Kind = ProviderKind.Anthropic,
			DefaultBaseUrl = "https://api.anthropic.com/v1",
			DefaultModel = "claude-sonnet-5-5",
			Models = new string[2] { "claude-sonnet-5-5", "claude-haiku-5-5" }
		},
		new AiProviderInfo
		{
			Id = "gemini",
			Name = "Google Gemini",
			Kind = ProviderKind.Gemini,
			DefaultBaseUrl = "https://generativelanguage.googleapis.com/v1beta",
			DefaultModel = "gemini-2.5-flash-lite",
			Models = new string[8] { "gemini-3.8-flash", "gemini-3.7-flash", "gemini-3.6-flash", "gemini-3.5-flash-lite", "gemini-3.5-flash", "gemini-3.1-pro-preview", "gemini-3.1-flash-lite", "gemini-2.5-flash-lite" }
		},
		new AiProviderInfo
		{
			Id = "groq",
			Name = "Groq",
			Kind = ProviderKind.OpenAICompat,
			DefaultBaseUrl = "https://api.groq.com/openai/v1",
			DefaultModel = "openai/gpt-oss-20b",
			Models = new string[3] { "qwen/qwen3.8-27b", "openai/gpt-oss-120b", "openai/gpt-oss-20b" }
		},
		new AiProviderInfo
		{
			Id = "cerebras",
			Name = "Cerebras",
			Kind = ProviderKind.OpenAICompat,
			DefaultBaseUrl = "https://api.cerebras.ai/v1",
			DefaultModel = "gpt-oss-120b",
			Models = new string[2] { "qwen-3.8-27b", "gpt-oss-120b" }
		},
		new AiProviderInfo
		{
			Id = "mistral",
			Name = "Mistral",
			Kind = ProviderKind.OpenAICompat,
			DefaultBaseUrl = "https://api.mistral.ai/v1",
			DefaultModel = "mistral-small-latest",
			Models = new string[3] { "mistral-small-latest", "mistral-medium-latest", "mistral-large-latest" }
		},
		new AiProviderInfo
		{
			Id = "openrouter",
			Name = "OpenRouter",
			Kind = ProviderKind.OpenRouter,
			DefaultBaseUrl = "https://openrouter.ai/api/v1",
			DefaultModel = "qwen/qwen3.8-27b"
		},
		new AiProviderInfo
		{
			Id = "xai",
			Name = "xAI (Grok)",
			Kind = ProviderKind.OpenAICompat,
			DefaultBaseUrl = "https://api.x.ai/v1",
			DefaultModel = "grok-4-fast",
			Models = new string[3] { "grok-4-fast", "grok-4", "grok-3-mini" }
		},
		new AiProviderInfo
		{
			Id = "ollama",
			Name = "Ollama (local)",
			Kind = ProviderKind.Ollama,
			DefaultBaseUrl = "http://localhost:11434",
			DefaultModel = "llama3.2",
			RequiresKey = false,
			EditableBaseUrl = true
		},
		new AiProviderInfo
		{
			Id = "lmstudio",
			Name = "LM Studio (local)",
			Kind = ProviderKind.OpenAICompat,
			DefaultBaseUrl = "http://localhost:1234/v1",
			DefaultModel = "local-model",
			RequiresKey = false,
			EditableBaseUrl = true
		},
		new AiProviderInfo
		{
			Id = "custom",
			Name = "Custom (OpenAI-compatible)",
			Kind = ProviderKind.OpenAICompat,
			DefaultBaseUrl = "",
			DefaultModel = "",
			EditableBaseUrl = true
		},
		new AiProviderInfo
		{
			Id = "localcli",
			Name = "Local CLI",
			Kind = ProviderKind.LocalCli,
			DefaultModel = "local-cli",
			RequiresKey = false
		}
	};

	public static AiProviderInfo? Find(string? id)
	{
		string id2 = id;
		return All.FirstOrDefault((AiProviderInfo p) => p.Id == id2);
	}
}
