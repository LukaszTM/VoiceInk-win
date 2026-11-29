using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

/// <summary>AI enhancement through any OpenAI-compatible chat API (OpenAI, Groq, OpenRouter, Ollama, LM Studio...).</summary>
public static class Enhancer
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    public static async Task<string> EnhanceAsync(string text, AppSettings s)
    {
        var url = s.ApiBaseUrl.TrimEnd('/') + "/chat/completions";
        var body = JsonSerializer.Serialize(new
        {
            model = s.ApiModel,
            temperature = 0.3,
            messages = new object[]
            {
                new { role = "system", content = Prompts.BuildSystemPrompt(s) },
                new { role = "user", content = $"\n<TRANSCRIPT>\n{text}\n</TRANSCRIPT>" },
            }
        });

        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        if (!string.IsNullOrEmpty(s.ApiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", s.ApiKey);

        using var resp = await Http.SendAsync(req);
        var json = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException(Loc.F("AI enhancement failed ({0}): {1}", (int)resp.StatusCode, Truncate(json)));

        using var doc = JsonDocument.Parse(json);
        var content = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
        var cleaned = TextProcessor.StripReasoning(content);
        return string.IsNullOrWhiteSpace(cleaned) ? text : cleaned;
    }

    static string Truncate(string s) => s.Length > 300 ? s[..300] + "..." : s;
}
