using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class Enhancer
{
	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = TimeSpan.FromSeconds(60L)
	};

	public static async Task<string> EnhanceAsync(string text, AppSettings s)
	{
		string requestUri = s.ApiBaseUrl.TrimEnd('/') + "/chat/completions";
		string content = JsonSerializer.Serialize(new
		{
			model = s.ApiModel,
			temperature = 0.3,
			messages = new object[2]
			{
				new
				{
					role = "system",
					content = Prompts.BuildSystemPrompt(s)
				},
				new
				{
					role = "user",
					content = "\n<TRANSCRIPT>\n" + text + "\n</TRANSCRIPT>"
				}
			}
		});
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, requestUri)
		{
			Content = new StringContent(content, Encoding.UTF8, "application/json")
		};
		if (!string.IsNullOrEmpty(s.ApiKey))
		{
			req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", s.ApiKey);
		}
		using HttpResponseMessage resp = await Http.SendAsync(req);
		string text2 = await resp.Content.ReadAsStringAsync();
		if (!resp.IsSuccessStatusCode)
		{
			throw new InvalidOperationException(Loc.F("AI enhancement failed ({0}): {1}", (int)resp.StatusCode, Truncate(text2)));
		}
		using JsonDocument jsonDocument = JsonDocument.Parse(text2);
		string text3 = TextProcessor.StripReasoning(jsonDocument.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "");
		return string.IsNullOrWhiteSpace(text3) ? text : text3;
	}

	private static string Truncate(string s)
	{
		if (s.Length <= 300)
		{
			return s;
		}
		return s.Substring(0, 300) + "...";
	}
}
