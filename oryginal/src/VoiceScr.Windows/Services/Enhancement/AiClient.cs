using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public record ChatMsg(string Role, string Content);

/// <summary>Enhancement failure with a user-presentable description (EnhancementError).</summary>
public class EnhancementException : Exception
{
    public EnhancementException(string message, Exception? inner = null) : base(message, inner) { }
    public static EnhancementException NotConfigured => new(Loc.T("AI provider not configured. Please check your API key."));
    public static EnhancementException Failed => new(Loc.T("AI enhancement failed to process the text."));
    public static EnhancementException Timeout => new(Loc.T("Enhancement request timed out. Check your connection or increase the timeout duration."));
    public static EnhancementException Network => new(Loc.T("Network connection failed. Check your internet."));
    public static EnhancementException RateLimit => new(Loc.T("Rate limit exceeded. Please try again later."));
    public static EnhancementException Server => new(Loc.T("The AI provider's server encountered an error. Please try again later."));
    public static EnhancementException Truncated => new(Loc.T("The AI provider stopped before completing the enhancement."));
}

public static class EnhancementFailureFormatter
{
    public static string Description(Exception ex)
    {
        var d = (ex.Message ?? "").Trim();
        return d.Length > 0 ? d : Loc.T("AI enhancement failed to process the text.");
    }
    public static string Message(Exception ex) => Message(Description(ex));
    public static string Message(string description) => Loc.T("Enhancement failed: ") + description;
    public static string ReEnhancementMessage(string description) => Loc.T("Re-enhancement failed: ") + description;
    public static string TranscriptionSavedMessage(string description) => Loc.T("Transcription saved, but enhancement failed: ") + description;
}

public static class AIEnhancementOutputFilter
{
    static readonly Regex[] Patterns =
    {
        new(@"<thinking>.*?</thinking>", RegexOptions.Singleline | RegexOptions.Compiled),
        new(@"<think>.*?</think>", RegexOptions.Singleline | RegexOptions.Compiled),
        new(@"<reasoning>.*?</reasoning>", RegexOptions.Singleline | RegexOptions.Compiled),
    };

    public static string Filter(string text)
    {
        foreach (var p in Patterns) text = p.Replace(text, "");
        return text.Trim();
    }
}

/// <summary>Per-model reasoning parameters (ReasoningConfig).</summary>
public static class ReasoningConfig
{
    static readonly HashSet<string> GeminiLow = new() { "gemini-3.8-flash", "gemini-3.7-flash", "gemini-3.1-pro-preview" };
    static readonly HashSet<string> GeminiMinimal = new() { "gemini-3.6-flash", "gemini-3.5-flash-lite", "gemini-3.5-flash", "gemini-3.1-flash-lite" };
    static readonly HashSet<string> OpenAINone = new() { "gpt-6-luna", "gpt-6-sol", "gpt-5.6-luna", "gpt-5.6-terra", "gpt-5.6-sol", "gpt-5.5", "gpt-5.4", "gpt-5.4-mini", "gpt-5.4-nano" };

    public static string? GeminiThinkingLevel(string model) =>
        GeminiMinimal.Contains(model) ? "minimal" : GeminiLow.Contains(model) ? "low" : null;

    public static string? ReasoningEffort(string providerId, string model) => providerId switch
    {
        AiProviders.OpenAI => OpenAINone.Contains(model) ? "none" : null,
        AiProviders.Cerebras => model == "gpt-oss-120b" ? "low" : model == "qwen-3.8-27b" ? "none" : null,
        AiProviders.Groq => model is "openai/gpt-oss-120b" or "openai/gpt-oss-20b" ? "low" : model == "qwen/qwen3.8-27b" ? "none" : null,
        _ => null,
    };

    public static Dictionary<string, object>? ExtraBody(string providerId, string model)
    {
        if (providerId == AiProviders.Cerebras && model == "gpt-oss-120b") return new() { ["reasoning_format"] = "hidden" };
        if (providerId == AiProviders.Groq && model is "openai/gpt-oss-120b" or "openai/gpt-oss-20b") return new() { ["include_reasoning"] = false };
        return null;
    }
}

public static class AiClient
{
    static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };
    static Dictionary<string, bool>? _orReasoning;

    // ---------- public API ----------

    public static async Task<string> CompleteAsync(string providerId, string model, IReadOnlyList<ChatMsg> messages,
        string? systemPrompt, CancellationToken ct)
    {
        var info = AiProviders.Find(providerId) ?? throw EnhancementException.NotConfigured;
        var cfg = EnhancementStore.Config;
        var ps = cfg.For(providerId);

        if (info.Kind == ProviderKind.LocalCli)
        {
            var user = messages.LastOrDefault(m => m.Role == "user")?.Content ?? "";
            var userPrompt = messages.Count > 1 ? ChatPrompt(messages) : user;
            return await LocalCliService.RunAsync(systemPrompt ?? "", userPrompt, ct);
        }

        if (string.IsNullOrWhiteSpace(model)) model = ps.Model;
        if (string.IsNullOrWhiteSpace(model)) model = info.DefaultModel;
        if (info.RequiresKey && string.IsNullOrEmpty(ps.ApiKey)) throw EnhancementException.NotConfigured;
        var baseUrl = (string.IsNullOrWhiteSpace(ps.BaseUrl) ? info.DefaultBaseUrl : ps.BaseUrl).TrimEnd('/');
        if (baseUrl.Length == 0) throw EnhancementException.NotConfigured;
        if (info.Kind != ProviderKind.Ollama && string.IsNullOrWhiteSpace(model)) throw EnhancementException.NotConfigured;

        var timeout = TimeSpan.FromSeconds(Math.Max(2, cfg.TimeoutSeconds));
        try
        {
            return await WithRetry(cfg.RetryOnTimeout, ct, t => info.Kind switch
            {
                ProviderKind.Anthropic => Anthropic(baseUrl, ps.ApiKey, model, messages, systemPrompt, timeout, t),
                ProviderKind.Gemini => Gemini(baseUrl, ps.ApiKey, model, messages, systemPrompt, timeout, t),
                ProviderKind.Ollama => Ollama(baseUrl, model, messages, systemPrompt, timeout, t),
                ProviderKind.OpenRouter => OpenAiCompat(info, baseUrl, ps.ApiKey, model, messages, systemPrompt, timeout, t, true),
                _ => OpenAiCompat(info, baseUrl, ps.ApiKey, model, messages, systemPrompt, timeout, t, false),
            });
        }
        catch (TimeoutException) { throw EnhancementException.Timeout; }
        catch (HttpRequestException ex) when (ex is not HttpStatusException) { throw EnhancementException.Network; }
    }

    public static async Task<List<string>> FetchModelsAsync(string providerId, CancellationToken ct = default)
    {
        var info = AiProviders.Find(providerId) ?? throw EnhancementException.NotConfigured;
        var ps = EnhancementStore.Config.For(providerId);
        var baseUrl = (string.IsNullOrWhiteSpace(ps.BaseUrl) ? info.DefaultBaseUrl : ps.BaseUrl).TrimEnd('/');
        if (baseUrl.Length == 0) throw EnhancementException.NotConfigured;
        var timeout = TimeSpan.FromSeconds(15);

        using var req = new HttpRequestMessage(HttpMethod.Get, "");
        switch (info.Kind)
        {
            case ProviderKind.Ollama:
                req.RequestUri = new Uri(baseUrl + "/api/tags");
                break;
            case ProviderKind.Anthropic:
                req.RequestUri = new Uri(baseUrl + "/models?limit=100");
                req.Headers.Add("x-api-key", ps.ApiKey);
                req.Headers.Add("anthropic-version", "2023-06-01");
                break;
            case ProviderKind.Gemini:
                req.RequestUri = new Uri(baseUrl + "/models?pageSize=200");
                req.Headers.Add("x-goog-api-key", ps.ApiKey);
                break;
            case ProviderKind.LocalCli:
                return new();
            default:
                req.RequestUri = new Uri(baseUrl + "/models");
                if (!string.IsNullOrEmpty(ps.ApiKey)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ps.ApiKey);
                break;
        }
        var json = await SendAsync(req, timeout, ct);
        var root = JsonNode.Parse(json);
        var list = new List<string>();
        if (info.Kind == ProviderKind.Ollama)
        {
            foreach (var m in root?["models"]?.AsArray() ?? new JsonArray()) { var n = m?["name"]?.GetValue<string>(); if (n != null) list.Add(n); }
        }
        else if (info.Kind == ProviderKind.Gemini)
        {
            foreach (var m in root?["models"]?.AsArray() ?? new JsonArray())
            {
                var n = m?["name"]?.GetValue<string>();
                var methods = m?["supportedGenerationMethods"]?.AsArray().Select(x => x?.GetValue<string>()).ToList();
                if (n != null && (methods == null || methods.Contains("generateContent"))) list.Add(n.StartsWith("models/") ? n[7..] : n);
            }
        }
        else
        {
            foreach (var m in root?["data"]?.AsArray() ?? new JsonArray())
            {
                var n = m?["id"]?.GetValue<string>(); if (n != null) list.Add(n);
            }
            if (info.Kind == ProviderKind.OpenRouter)
            {
                _orReasoning = new();
                foreach (var m in root?["data"]?.AsArray() ?? new JsonArray())
                {
                    var n = m?["id"]?.GetValue<string>();
                    var sp = m?["supported_parameters"]?.AsArray().Select(x => x?.GetValue<string>()).ToList();
                    if (n != null) _orReasoning[n] = sp?.Contains("reasoning") == true;
                }
            }
        }
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    /// <summary>Connection test: tiny completion. Returns the reply text.</summary>
    public static Task<string> TestAsync(string providerId, string model, CancellationToken ct = default) =>
        CompleteAsync(providerId, model, new[] { new ChatMsg("user", "Reply with the single word: OK") }, "You are a connection test.", ct);

    // ---------- retry/timeouts ----------

    sealed class HttpStatusException : HttpRequestException
    {
        public int Status { get; }
        public string Body { get; }
        public HttpStatusException(int status, string body) : base($"HTTP {status}: {body}") { Status = status; Body = body; }
    }

    static async Task<string> WithRetry(bool retry, CancellationToken ct, Func<CancellationToken, Task<string>> op)
    {
        try { return await op(ct); }
        catch (TimeoutException) when (retry && !ct.IsCancellationRequested) { return await op(ct); }
        catch (HttpStatusException ex) { throw Map(ex); }
    }

    static Exception Map(HttpStatusException ex)
    {
        if (ex.Status == 429) return EnhancementException.RateLimit;
        if (ex.Status == 408) return EnhancementException.Timeout;
        if (ex.Status >= 500) return EnhancementException.Server;
        if (ex.Status is 401 or 403) return new EnhancementException(Loc.F("Authentication failed (HTTP {0}). Check your API key. {1}", ex.Status, Short(ErrMsg(ex.Body))));
        return new EnhancementException(Loc.F("HTTP {0}: {1}", ex.Status, Short(ErrMsg(ex.Body))));
    }

    static string Short(string s) => s.Length > 300 ? s[..300] + "..." : s;

    static string ErrMsg(string body)
    {
        try
        {
            var n = JsonNode.Parse(body);
            var e = n?["error"];
            if (e is JsonValue v) return v.ToString();
            return e?["message"]?.ToString() ?? n?["message"]?.ToString() ?? body;
        }
        catch { return body; }
    }

    static async Task<string> SendAsync(HttpRequestMessage req, TimeSpan timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            using var resp = await Http.SendAsync(req, cts.Token);
            var body = await resp.Content.ReadAsStringAsync(cts.Token);
            if (!resp.IsSuccessStatusCode) throw new HttpStatusException((int)resp.StatusCode, body);
            return body;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException(); }
    }

    static HttpRequestMessage Post(string url, JsonNode body) =>
        new(HttpMethod.Post, url) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };

    // ---------- providers ----------

    static async Task<string> OpenAiCompat(AiProviderInfo info, string baseUrl, string key, string model,
        IReadOnlyList<ChatMsg> messages, string? system, TimeSpan timeout, CancellationToken ct, bool openRouter)
    {
        var effort = ReasoningConfig.ReasoningEffort(info.Id, model);
        var extra = ReasoningConfig.ExtraBody(info.Id, model);

        JsonObject Build(bool withTemp, bool withExtras)
        {
            var msgs = new JsonArray();
            if (!string.IsNullOrEmpty(system)) msgs.Add(new JsonObject { ["role"] = "system", ["content"] = system });
            foreach (var m in messages) msgs.Add(new JsonObject { ["role"] = m.Role, ["content"] = m.Content });
            var body = new JsonObject { ["model"] = openRouter ? NitroVariant(model) : model, ["messages"] = msgs };
            if (withTemp) body["temperature"] = 0.3;
            if (!openRouter)
            {
                if (effort != null) body["reasoning_effort"] = effort;
                if (extra != null) foreach (var kv in extra) body[kv.Key] = JsonValue.Create(kv.Value is bool b ? b : (object)kv.Value.ToString());
            }
            else if (withExtras)
            {
                body["provider"] = new JsonObject { ["sort"] = "throughput", ["require_parameters"] = true, ["allow_fallbacks"] = true };
                if (_orReasoning != null && _orReasoning.TryGetValue(model, out var r) && r)
                    body["reasoning"] = new JsonObject { ["enabled"] = false, ["exclude"] = true };
            }
            return body;
        }

        async Task<string> Try(bool withTemp, bool withExtras)
        {
            using var req = Post(baseUrl + "/chat/completions", Build(withTemp, withExtras));
            if (!string.IsNullOrEmpty(key)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            if (openRouter)
            {
                req.Headers.Add("X-Title", "VoiceScr");
            }
            var json = await SendAsync(req, timeout, ct);
            var root = JsonNode.Parse(json);
            var choice = root?["choices"]?[0];
            var fin = choice?["finish_reason"]?.ToString()?.ToLowerInvariant();
            if (openRouter && fin is "length" or "max_tokens" or "max_output_tokens") throw EnhancementException.Truncated;
            var content = choice?["message"]?["content"];
            string text = content is JsonArray arr
                ? string.Concat(arr.Select(p => p?["text"]?.ToString() ?? ""))
                : content?.ToString() ?? "";
            return text;
        }

        try { return await Try(true, true); }
        catch (HttpStatusException ex) when (ex.Status == 400 && ex.Body.Contains("temperature", StringComparison.OrdinalIgnoreCase))
        { return await Try(false, true); }
        catch (HttpStatusException ex) when (ex.Status == 400 && openRouter)
        { return await Try(true, false); }
    }

    static string NitroVariant(string model)
    {
        var last = model.Split('/').Last();
        return last.Contains(':') ? model : model + ":nitro";
    }

    static async Task<string> Anthropic(string baseUrl, string key, string model, IReadOnlyList<ChatMsg> messages,
        string? system, TimeSpan timeout, CancellationToken ct)
    {
        var msgs = new JsonArray();
        foreach (var m in messages) msgs.Add(new JsonObject { ["role"] = m.Role == "assistant" ? "assistant" : "user", ["content"] = m.Content });
        var body = new JsonObject { ["model"] = model, ["max_tokens"] = 4096, ["temperature"] = 0.3, ["messages"] = msgs };
        if (!string.IsNullOrEmpty(system)) body["system"] = system;
        using var req = Post(baseUrl + "/messages", body);
        req.Headers.Add("x-api-key", key);
        req.Headers.Add("anthropic-version", "2023-06-01");
        var json = await SendAsync(req, timeout, ct);
        var root = JsonNode.Parse(json);
        if (root?["stop_reason"]?.ToString() == "max_tokens") throw EnhancementException.Truncated;
        return string.Concat((root?["content"]?.AsArray() ?? new JsonArray()).Select(p => p?["text"]?.ToString() ?? ""));
    }

    static async Task<string> Gemini(string baseUrl, string key, string model, IReadOnlyList<ChatMsg> messages,
        string? system, TimeSpan timeout, CancellationToken ct)
    {
        var contents = new JsonArray();
        foreach (var m in messages)
            contents.Add(new JsonObject
            {
                ["role"] = m.Role == "assistant" ? "model" : "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = m.Content }),
            });
        var gen = new JsonObject { ["temperature"] = 0.3 };
        var level = ReasoningConfig.GeminiThinkingLevel(model);
        if (level != null) gen["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = level };
        var body = new JsonObject { ["contents"] = contents, ["generationConfig"] = gen };
        if (!string.IsNullOrEmpty(system))
            body["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = system }) };
        using var req = Post($"{baseUrl}/models/{Uri.EscapeDataString(model)}:generateContent", body);
        req.Headers.Add("x-goog-api-key", key);
        var json = await SendAsync(req, timeout, ct);
        var root = JsonNode.Parse(json);
        var cand = root?["candidates"]?[0];
        if (cand?["finishReason"]?.ToString() == "MAX_TOKENS") throw EnhancementException.Truncated;
        return string.Concat((cand?["content"]?["parts"]?.AsArray() ?? new JsonArray())
            .Where(p => p?["thought"]?.GetValue<bool>() != true).Select(p => p?["text"]?.ToString() ?? ""));
    }

    static async Task<string> Ollama(string baseUrl, string model, IReadOnlyList<ChatMsg> messages,
        string? system, TimeSpan timeout, CancellationToken ct)
    {
        var msgs = new JsonArray();
        if (!string.IsNullOrEmpty(system)) msgs.Add(new JsonObject { ["role"] = "system", ["content"] = system });
        foreach (var m in messages) msgs.Add(new JsonObject { ["role"] = m.Role, ["content"] = m.Content });
        var body = new JsonObject
        {
            ["model"] = model, ["messages"] = msgs, ["stream"] = false,
            ["options"] = new JsonObject { ["temperature"] = 0.3 },
        };
        using var req = Post(baseUrl.Replace("/v1", "") + "/api/chat", body);
        var json = await SendAsync(req, timeout, ct);
        return JsonNode.Parse(json)?["message"]?["content"]?.ToString() ?? "";
    }

    static string ChatPrompt(IReadOnlyList<ChatMsg> messages)
    {
        var sb = new StringBuilder("<conversation>\n");
        foreach (var m in messages) sb.Append($"<message role=\"{m.Role}\">\n{m.Content}\n</message>\n\n");
        return sb.Append("</conversation>").ToString();
    }
}

/// <summary>Runs a user command: prompt via stdin, or via VOICESCR_* environment variables.</summary>
public static class LocalCliService
{
    public static readonly (string Name, string Command)[] Templates =
    {
        ("Pi", "pi -ne -ns -p --no-tools --system-prompt \"$VOICESCR_SYSTEM_PROMPT\" \"$VOICESCR_USER_PROMPT\""),
        ("Claude", "claude -p --model claude-sonnet-5 --effort low \"$VOICESCR_FULL_PROMPT\""),
        ("Codex", "codex exec -m gpt-5.6-luna -c model_reasoning_effort=low --skip-git-repo-check --ephemeral \"$VOICESCR_FULL_PROMPT\""),
        ("Copilot", "copilot -p \"$VOICESCR_FULL_PROMPT\" -s --no-ask-user --available-tools=__none__"),
    };

    public static string MakeFullPrompt(string system, string user) =>
        $"# System Message\n<SYSTEM_MESSAGE>\n{system}\n</SYSTEM_MESSAGE>\n\n# User Message Payload\n<USER_MESSAGE_PAYLOAD>\n{user}\n</USER_MESSAGE_PAYLOAD>";

    public static async Task<string> RunAsync(string system, string user, CancellationToken ct)
    {
        var cli = EnhancementStore.Config.LocalCli;
        var command = (cli.Command ?? "").Trim();
        if (command.Length == 0)
            throw new EnhancementException(Loc.T("Local CLI command is not configured. Load a template or enter a command first."));
        var full = MakeFullPrompt(system, user);
        var timeout = TimeSpan.FromSeconds(Math.Max(5, cli.TimeoutSeconds));

        // Allow POSIX-style $VAR in templates: translate to PowerShell $env:VAR.
        // The VOICEINK_* names of earlier versions keep working in saved commands.
        var ps = Regex.Replace(command, @"\$\{?(VOICE(?:SCR|INK)_[A-Z_]+)\}?", "$$env:$1");
        bool usesArgs = Regex.IsMatch(command, "VOICE(SCR|INK)_(FULL|USER|SYSTEM)_PROMPT");

        var psi = new ProcessStartInfo("powershell.exe")
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        psi.ArgumentList.Add("-NoProfile"); psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-Command"); psi.ArgumentList.Add(ps);
        psi.Environment["VOICESCR_SYSTEM_PROMPT"] = system;
        psi.Environment["VOICESCR_USER_PROMPT"] = user;
        psi.Environment["VOICESCR_FULL_PROMPT"] = full;
        psi.Environment["VOICEINK_SYSTEM_PROMPT"] = system;
        psi.Environment["VOICEINK_USER_PROMPT"] = user;
        psi.Environment["VOICEINK_FULL_PROMPT"] = full;

        using var p = new Process { StartInfo = psi };
        try { p.Start(); }
        catch (Exception ex) { throw new EnhancementException(Loc.T("Failed to execute Local CLI command: ") + ex.Message); }

        var outTask = p.StandardOutput.ReadToEndAsync();
        var errTask = p.StandardError.ReadToEndAsync();
        try
        {
            if (!usesArgs) await p.StandardInput.WriteAsync(full);
            p.StandardInput.Close();
        }
        catch { }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try { await p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch { }
            if (ct.IsCancellationRequested) throw;
            throw new EnhancementException(Loc.F("Local CLI command timed out after {0} seconds.", (int)timeout.TotalSeconds));
        }
        var stdout = (await outTask).Trim();
        var stderr = (await errTask).Trim();
        if (p.ExitCode != 0)
        {
            if (stderr.Contains("is not recognized", StringComparison.OrdinalIgnoreCase) || stderr.Contains("CommandNotFound", StringComparison.OrdinalIgnoreCase))
                throw new EnhancementException(Loc.T("Local CLI command was not found. Use an absolute path or fix your PATH. Details: ") + stderr);
            throw new EnhancementException(stderr.Length == 0
                ? $"Local CLI command failed with exit code {p.ExitCode}."
                : $"Local CLI command failed with exit code {p.ExitCode}: {stderr}");
        }
        if (stdout.Length == 0) throw new EnhancementException(Loc.T("Local CLI command returned empty output."));
        return stdout;
    }
}
