using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public enum ProviderKind { OpenAICompat, Anthropic, Gemini, OpenRouter, Ollama, LocalCli }

/// <summary>Static description of one AI provider.</summary>
public class AiProviderInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public ProviderKind Kind { get; init; }
    public string DefaultBaseUrl { get; init; } = "";
    public string DefaultModel { get; init; } = "";
    public string[] Models { get; init; } = Array.Empty<string>();
    public bool RequiresKey { get; init; } = true;
    public bool EditableBaseUrl { get; init; }
    public override string ToString() => Name;
}

public static class AiProviders
{
    public const string OpenAI = "openai", Anthropic = "anthropic", Gemini = "gemini", Groq = "groq",
        Cerebras = "cerebras", Mistral = "mistral", OpenRouter = "openrouter", XAI = "xai",
        Ollama = "ollama", LmStudio = "lmstudio", Custom = "custom", LocalCli = "localcli";

    public static readonly AiProviderInfo[] All =
    {
        new() { Id = OpenAI, Name = "OpenAI", Kind = ProviderKind.OpenAICompat, DefaultBaseUrl = "https://api.openai.com/v1", DefaultModel = "gpt-4o-mini",
            Models = new[] { "gpt-4o-mini", "gpt-4o", "gpt-4.1", "gpt-4.1-mini", "gpt-4.1-nano", "gpt-5.4", "gpt-5.4-mini", "gpt-5.4-nano", "gpt-5.5" } },
        new() { Id = Anthropic, Name = "Anthropic", Kind = ProviderKind.Anthropic, DefaultBaseUrl = "https://api.anthropic.com/v1", DefaultModel = "claude-sonnet-5-5",
            Models = new[] { "claude-sonnet-5-5", "claude-haiku-5-5" } },
        new() { Id = Gemini, Name = "Google Gemini", Kind = ProviderKind.Gemini, DefaultBaseUrl = "https://generativelanguage.googleapis.com/v1beta", DefaultModel = "gemini-2.5-flash-lite",
            Models = new[] { "gemini-3.8-flash", "gemini-3.7-flash", "gemini-3.6-flash", "gemini-3.5-flash-lite", "gemini-3.5-flash", "gemini-3.1-pro-preview", "gemini-3.1-flash-lite", "gemini-2.5-flash-lite" } },
        new() { Id = Groq, Name = "Groq", Kind = ProviderKind.OpenAICompat, DefaultBaseUrl = "https://api.groq.com/openai/v1", DefaultModel = "openai/gpt-oss-20b",
            Models = new[] { "qwen/qwen3.8-27b", "openai/gpt-oss-120b", "openai/gpt-oss-20b" } },
        new() { Id = Cerebras, Name = "Cerebras", Kind = ProviderKind.OpenAICompat, DefaultBaseUrl = "https://api.cerebras.ai/v1", DefaultModel = "gpt-oss-120b",
            Models = new[] { "qwen-3.8-27b", "gpt-oss-120b" } },
        new() { Id = Mistral, Name = "Mistral", Kind = ProviderKind.OpenAICompat, DefaultBaseUrl = "https://api.mistral.ai/v1", DefaultModel = "mistral-small-latest",
            Models = new[] { "mistral-small-latest", "mistral-medium-latest", "mistral-large-latest" } },
        new() { Id = OpenRouter, Name = "OpenRouter", Kind = ProviderKind.OpenRouter, DefaultBaseUrl = "https://openrouter.ai/api/v1", DefaultModel = "qwen/qwen3.8-27b" },
        new() { Id = XAI, Name = "xAI (Grok)", Kind = ProviderKind.OpenAICompat, DefaultBaseUrl = "https://api.x.ai/v1", DefaultModel = "grok-4-fast",
            Models = new[] { "grok-4-fast", "grok-4", "grok-3-mini" } },
        new() { Id = Ollama, Name = "Ollama (local)", Kind = ProviderKind.Ollama, DefaultBaseUrl = "http://localhost:11434", DefaultModel = "llama3.2", RequiresKey = false, EditableBaseUrl = true },
        new() { Id = LmStudio, Name = "LM Studio (local)", Kind = ProviderKind.OpenAICompat, DefaultBaseUrl = "http://localhost:1234/v1", DefaultModel = "local-model", RequiresKey = false, EditableBaseUrl = true },
        new() { Id = Custom, Name = "Custom (OpenAI-compatible)", Kind = ProviderKind.OpenAICompat, DefaultBaseUrl = "", DefaultModel = "", EditableBaseUrl = true },
        new() { Id = LocalCli, Name = "Local CLI", Kind = ProviderKind.LocalCli, DefaultModel = "local-cli", RequiresKey = false },
    };

    public static AiProviderInfo? Find(string? id) => All.FirstOrDefault(p => p.Id == id);
}

public class ProviderSettings
{
    public string ApiKeyProtected { get; set; } = "";
    public string Model { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    /// <summary>User-added or fetched model ids.</summary>
    public List<string> ExtraModels { get; set; } = new();

    [JsonIgnore]
    public string ApiKey
    {
        get
        {
            if (string.IsNullOrEmpty(ApiKeyProtected)) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ApiKeyProtected), null, DataProtectionScope.CurrentUser)); }
            catch { return ""; }
        }
        set
        {
            ApiKeyProtected = string.IsNullOrEmpty(value) ? "" :
                Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
        }
    }
}

public class LocalCliSettings
{
    public string Template { get; set; } = "";
    public string Command { get; set; } = "";
    public double TimeoutSeconds { get; set; } = 45;
}

public class EnhancementConfig
{
    public string SelectedProviderId { get; set; } = "";
    public Dictionary<string, ProviderSettings> Providers { get; set; } = new();
    public int TimeoutSeconds { get; set; } = 15;
    public bool RetryOnTimeout { get; set; } = true;
    public LocalCliSettings LocalCli { get; set; } = new();
    public bool Migrated { get; set; }
    public bool UseClipboardContext { get; set; } = true;
    public bool UseSelectedTextContext { get; set; } = true;
    public bool UseScreenContext { get; set; }
    /// <summary>Null = defaults.</summary>
    public List<string>? FillerWords { get; set; }
    /// <summary>Prompt used by assistant mode when the mode's prompt is a cleaning prompt.</summary>
    public Guid AssistantPromptId { get; set; } = Prompts.AssistantId;

    public ProviderSettings For(string id)
    {
        if (!Providers.TryGetValue(id, out var ps)) Providers[id] = ps = new ProviderSettings();
        return ps;
    }
}

/// <summary>Own persistence (enhancement.json, API keys DPAPI-encrypted).</summary>
public static class EnhancementStore
{
    static EnhancementConfig? _cfg;
    static readonly object Lock = new();

    public static EnhancementConfig Config
    {
        get
        {
            lock (Lock)
            {
                if (_cfg != null) return _cfg;
                _cfg = JsonStore.Load<EnhancementConfig>("enhancement");
                Migrate(_cfg);
                return _cfg;
            }
        }
    }

    public static void Save() { lock (Lock) JsonStore.Save("enhancement", Config); }

    /// <summary>One-time import of legacy AppSettings.ApiBaseUrl/ApiModel/ApiKey.</summary>
    static void Migrate(EnhancementConfig c)
    {
        if (c.Migrated) return;
        c.Migrated = true;
        try
        {
            var s = App.Instance?.Settings;
            if (s != null && !string.IsNullOrEmpty(s.ApiKeyProtected))
            {
                var url = (s.ApiBaseUrl ?? "").TrimEnd('/');
                var match = AiProviders.All.FirstOrDefault(p => p.Kind == ProviderKind.OpenAICompat && p.DefaultBaseUrl != "" &&
                    string.Equals(p.DefaultBaseUrl.TrimEnd('/'), url, StringComparison.OrdinalIgnoreCase));
                if (match == null && url.Contains("openrouter.ai", StringComparison.OrdinalIgnoreCase)) match = AiProviders.Find(AiProviders.OpenRouter);
                if (match == null && url.Contains("11434")) match = AiProviders.Find(AiProviders.Ollama);
                match ??= AiProviders.Find(AiProviders.Custom)!;
                var ps = c.For(match.Id);
                ps.ApiKeyProtected = s.ApiKeyProtected;
                ps.Model = s.ApiModel;
                if (match.Id == AiProviders.Custom) ps.BaseUrl = url;
                if (match.Id == AiProviders.Ollama) ps.BaseUrl = url.Replace("/v1", "");
                if (match.Id == AiProviders.Custom && !string.IsNullOrEmpty(s.ApiModel)) ps.ExtraModels.Add(s.ApiModel);
                c.SelectedProviderId = match.Id;
            }
        }
        catch { }
        if (string.IsNullOrEmpty(c.SelectedProviderId)) c.SelectedProviderId = AiProviders.OpenAI;
        try { JsonStore.Save("enhancement", c); } catch { }
    }
}

/// <summary>Query helpers for other modules (Modes pickers etc.).</summary>
public static class EnhancementCatalog
{
    public static bool IsConfigured(string providerId)
    {
        var info = AiProviders.Find(providerId);
        if (info == null) return false;
        var c = EnhancementStore.Config;
        if (info.Kind == ProviderKind.LocalCli) return !string.IsNullOrWhiteSpace(c.LocalCli.Command);
        if (!info.RequiresKey) return true;
        return !string.IsNullOrEmpty(c.For(providerId).ApiKey);
    }

    public static IEnumerable<AiProviderInfo> ConfiguredProviders() => AiProviders.All.Where(p => IsConfigured(p.Id));

    public static IReadOnlyList<string> ModelsFor(string providerId)
    {
        var info = AiProviders.Find(providerId);
        if (info == null) return Array.Empty<string>();
        var ps = EnhancementStore.Config.For(providerId);
        return info.Models.Concat(ps.ExtraModels).Distinct().ToList();
    }

    public static string CurrentModel(string providerId)
    {
        var info = AiProviders.Find(providerId);
        var m = EnhancementStore.Config.For(providerId).Model;
        return !string.IsNullOrWhiteSpace(m) ? m : info?.DefaultModel ?? "";
    }

    /// <summary>Prompt list for pickers (built-ins + custom).</summary>
    public static IReadOnlyList<PromptEntry> PromptList(AppSettings s) => Prompts.All(s).ToList();
}
