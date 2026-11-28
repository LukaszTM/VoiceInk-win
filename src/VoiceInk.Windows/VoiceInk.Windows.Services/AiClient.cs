using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class AiClient
{
	private sealed class HttpStatusException : HttpRequestException
	{
		public int Status { get; }

		public string Body { get; }

		public HttpStatusException(int status, string body)
			: base($"HTTP {status}: {body}")
		{
			Status = status;
			Body = body;
		}
	}

	private static readonly HttpClient Http = new HttpClient
	{
		Timeout = Timeout.InfiniteTimeSpan
	};

	private static Dictionary<string, bool>? _orReasoning;

	public static async Task<string> CompleteAsync(string providerId, string model, IReadOnlyList<ChatMsg> messages, string? systemPrompt, CancellationToken ct)
	{
		string model2 = model;
		IReadOnlyList<ChatMsg> messages2 = messages;
		string systemPrompt2 = systemPrompt;
		AiProviderInfo info = AiProviders.Find(providerId) ?? throw EnhancementException.NotConfigured;
		EnhancementConfig config = EnhancementStore.Config;
		ProviderSettings ps = config.For(providerId);
		if (info.Kind == ProviderKind.LocalCli)
		{
			string text = messages2.LastOrDefault((ChatMsg m) => m.Role == "user")?.Content ?? "";
			string user = ((messages2.Count > 1) ? ChatPrompt(messages2) : text);
			return await LocalCliService.RunAsync(systemPrompt2 ?? "", user, ct);
		}
		if (string.IsNullOrWhiteSpace(model2))
		{
			model2 = ps.Model;
		}
		if (string.IsNullOrWhiteSpace(model2))
		{
			model2 = info.DefaultModel;
		}
		if (info.RequiresKey && string.IsNullOrEmpty(ps.ApiKey))
		{
			throw EnhancementException.NotConfigured;
		}
		string baseUrl = (string.IsNullOrWhiteSpace(ps.BaseUrl) ? info.DefaultBaseUrl : ps.BaseUrl).TrimEnd('/');
		if (baseUrl.Length == 0)
		{
			throw EnhancementException.NotConfigured;
		}
		if (info.Kind != ProviderKind.Ollama && string.IsNullOrWhiteSpace(model2))
		{
			throw EnhancementException.NotConfigured;
		}
		TimeSpan timeout = TimeSpan.FromSeconds(Math.Max(2, config.TimeoutSeconds));
		try
		{
			return await WithRetry(config.RetryOnTimeout, ct, (CancellationToken t) => info.Kind switch
			{
				ProviderKind.Anthropic => Anthropic(baseUrl, ps.ApiKey, model2, messages2, systemPrompt2, timeout, t), 
				ProviderKind.Gemini => Gemini(baseUrl, ps.ApiKey, model2, messages2, systemPrompt2, timeout, t), 
				ProviderKind.Ollama => Ollama(baseUrl, model2, messages2, systemPrompt2, timeout, t), 
				ProviderKind.OpenRouter => OpenAiCompat(info, baseUrl, ps.ApiKey, model2, messages2, systemPrompt2, timeout, t, openRouter: true), 
				_ => OpenAiCompat(info, baseUrl, ps.ApiKey, model2, messages2, systemPrompt2, timeout, t, openRouter: false), 
			});
		}
		catch (TimeoutException)
		{
			throw EnhancementException.Timeout;
		}
		catch (HttpRequestException ex2) when (!(ex2 is HttpStatusException))
		{
			throw EnhancementException.Network;
		}
	}

	public static async Task<List<string>> FetchModelsAsync(string providerId, CancellationToken ct = default(CancellationToken))
	{
		AiProviderInfo info = AiProviders.Find(providerId) ?? throw EnhancementException.NotConfigured;
		ProviderSettings providerSettings = EnhancementStore.Config.For(providerId);
		string text = (string.IsNullOrWhiteSpace(providerSettings.BaseUrl) ? info.DefaultBaseUrl : providerSettings.BaseUrl).TrimEnd('/');
		if (text.Length == 0)
		{
			throw EnhancementException.NotConfigured;
		}
		TimeSpan timeout = TimeSpan.FromSeconds(15L);
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, "");
		switch (info.Kind)
		{
		case ProviderKind.Ollama:
			req.RequestUri = new Uri(text + "/api/tags");
			break;
		case ProviderKind.Anthropic:
			req.RequestUri = new Uri(text + "/models?limit=100");
			req.Headers.Add("x-api-key", providerSettings.ApiKey);
			req.Headers.Add("anthropic-version", "2023-06-01");
			break;
		case ProviderKind.Gemini:
			req.RequestUri = new Uri(text + "/models?pageSize=200");
			req.Headers.Add("x-goog-api-key", providerSettings.ApiKey);
			break;
		case ProviderKind.LocalCli:
			return new List<string>();
		default:
			req.RequestUri = new Uri(text + "/models");
			if (!string.IsNullOrEmpty(providerSettings.ApiKey))
			{
				req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", providerSettings.ApiKey);
			}
			break;
		}
		JsonNode jsonNode = JsonNode.Parse(await SendAsync(req, timeout, ct));
		List<string> list = new List<string>();
		if (info.Kind == ProviderKind.Ollama)
		{
			foreach (JsonNode item2 in jsonNode?["models"]?.AsArray() ?? new JsonArray())
			{
				string text2 = item2?["name"]?.GetValue<string>();
				if (text2 != null)
				{
					list.Add(text2);
				}
			}
		}
		else if (info.Kind == ProviderKind.Gemini)
		{
			foreach (JsonNode item3 in jsonNode?["models"]?.AsArray() ?? new JsonArray())
			{
				string text3 = item3?["name"]?.GetValue<string>();
				List<string> list2 = (from x in item3?["supportedGenerationMethods"]?.AsArray()
					select x?.GetValue<string>()).ToList();
				if (text3 != null && (list2 == null || list2.Contains("generateContent")))
				{
					string item;
					if (!text3.StartsWith("models/"))
					{
						item = text3;
					}
					else
					{
						string text4 = text3;
						item = text4.Substring(7, text4.Length - 7);
					}
					list.Add(item);
				}
			}
		}
		else
		{
			foreach (JsonNode item4 in jsonNode?["data"]?.AsArray() ?? new JsonArray())
			{
				string text5 = item4?["id"]?.GetValue<string>();
				if (text5 != null)
				{
					list.Add(text5);
				}
			}
			if (info.Kind == ProviderKind.OpenRouter)
			{
				_orReasoning = new Dictionary<string, bool>();
				foreach (JsonNode item5 in jsonNode?["data"]?.AsArray() ?? new JsonArray())
				{
					string text6 = item5?["id"]?.GetValue<string>();
					List<string> list3 = (from x in item5?["supported_parameters"]?.AsArray()
						select x?.GetValue<string>()).ToList();
					if (text6 != null)
					{
						_orReasoning[text6] = list3?.Contains("reasoning") ?? false;
					}
				}
			}
		}
		list.Sort(StringComparer.OrdinalIgnoreCase);
		return list;
	}

	public static Task<string> TestAsync(string providerId, string model, CancellationToken ct = default(CancellationToken))
	{
		return CompleteAsync(providerId, model, new ChatMsg[1]
		{
			new ChatMsg("user", "Reply with the single word: OK")
		}, "You are a connection test.", ct);
	}

	private static async Task<string> WithRetry(bool retry, CancellationToken ct, Func<CancellationToken, Task<string>> op)
	{
		string result = default(string);
		int num;
		try
		{
			result = await op(ct);
			return result;
		}
		catch (TimeoutException) when (retry && !ct.IsCancellationRequested)
		{
			num = 1;
		}
		catch (HttpStatusException ex2)
		{
			throw Map(ex2);
		}
		if (num != 1)
		{
			return result;
		}
		return await op(ct);
	}

	private static Exception Map(HttpStatusException ex)
	{
		if (ex.Status == 429)
		{
			return EnhancementException.RateLimit;
		}
		if (ex.Status == 408)
		{
			return EnhancementException.Timeout;
		}
		if (ex.Status >= 500)
		{
			return EnhancementException.Server;
		}
		int status = ex.Status;
		if ((status == 401 || status == 403) ? true : false)
		{
			return new EnhancementException(Loc.F("Authentication failed (HTTP {0}). Check your API key. {1}", ex.Status, Short(ErrMsg(ex.Body))));
		}
		return new EnhancementException(Loc.F("HTTP {0}: {1}", ex.Status, Short(ErrMsg(ex.Body))));
	}

	private static string Short(string s)
	{
		if (s.Length <= 300)
		{
			return s;
		}
		return s.Substring(0, 300) + "...";
	}

	private static string ErrMsg(string body)
	{
		try
		{
			JsonNode jsonNode = JsonNode.Parse(body);
			JsonNode jsonNode2 = jsonNode?["error"];
			if (jsonNode2 is JsonValue jsonValue)
			{
				return jsonValue.ToString();
			}
			return jsonNode2?["message"]?.ToString() ?? jsonNode?["message"]?.ToString() ?? body;
		}
		catch
		{
			return body;
		}
	}

	private static async Task<string> SendAsync(HttpRequestMessage req, TimeSpan timeout, CancellationToken ct)
	{
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		cts.CancelAfter(timeout);
		try
		{
			using HttpResponseMessage resp = await Http.SendAsync(req, cts.Token);
			string text = await resp.Content.ReadAsStringAsync(cts.Token);
			if (!resp.IsSuccessStatusCode)
			{
				throw new HttpStatusException((int)resp.StatusCode, text);
			}
			return text;
		}
		catch (OperationCanceledException) when (!ct.IsCancellationRequested)
		{
			throw new TimeoutException();
		}
	}

	private static HttpRequestMessage Post(string url, JsonNode body)
	{
		return new HttpRequestMessage(HttpMethod.Post, url)
		{
			Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
		};
	}

	private static async Task<string> OpenAiCompat(AiProviderInfo info, string baseUrl, string key, string model, IReadOnlyList<ChatMsg> messages, string? system, TimeSpan timeout, CancellationToken ct, bool openRouter)
	{
		string system2 = system;
		IReadOnlyList<ChatMsg> messages2 = messages;
		string model2 = model;
		string baseUrl2 = baseUrl;
		string key2 = key;
		string effort = ReasoningConfig.ReasoningEffort(info.Id, model2);
		Dictionary<string, object> extra = ReasoningConfig.ExtraBody(info.Id, model2);
		try
		{
			return await Try(withTemp: true, withExtras: true);
		}
		catch (HttpStatusException ex) when (ex.Status == 400 && ex.Body.Contains("temperature", StringComparison.OrdinalIgnoreCase))
		{
			return await Try(withTemp: false, withExtras: true);
		}
		catch (HttpStatusException ex2) when (ex2.Status == 400 && openRouter)
		{
			return await Try(withTemp: true, withExtras: false);
		}
		JsonObject Build(bool withTemp, bool withExtras)
		{
			JsonArray jsonArray = new JsonArray();
			if (!string.IsNullOrEmpty(system2))
			{
				jsonArray.Add(new JsonObject
				{
					["role"] = "system",
					["content"] = system2
				});
			}
			foreach (ChatMsg item in messages2)
			{
				jsonArray.Add(new JsonObject
				{
					["role"] = item.Role,
					["content"] = item.Content
				});
			}
			JsonObject jsonObject = new JsonObject
			{
				["model"] = (openRouter ? NitroVariant(model2) : model2),
				["messages"] = jsonArray
			};
			if (withTemp)
			{
				jsonObject["temperature"] = 0.3;
			}
			if (!openRouter)
			{
				if (effort != null)
				{
					jsonObject["reasoning_effort"] = effort;
				}
				if (extra != null)
				{
					foreach (KeyValuePair<string, object> item2 in extra)
					{
						jsonObject[item2.Key] = JsonValue.Create((item2.Value is bool flag) ? ((object)flag) : item2.Value.ToString());
					}
				}
			}
			else if (withExtras)
			{
				jsonObject["provider"] = new JsonObject
				{
					["sort"] = "throughput",
					["require_parameters"] = true,
					["allow_fallbacks"] = true
				};
				bool value = default(bool);
				if (_orReasoning != null && _orReasoning.TryGetValue(model2, out value) && value)
				{
					jsonObject["reasoning"] = new JsonObject
					{
						["enabled"] = false,
						["exclude"] = true
					};
				}
			}
			return jsonObject;
		}
		async Task<string> Try(bool withTemp, bool withExtras)
		{
			using HttpRequestMessage req = Post(baseUrl2 + "/chat/completions", Build(withTemp, withExtras));
			if (!string.IsNullOrEmpty(key2))
			{
				req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key2);
			}
			if (openRouter)
			{
				req.Headers.Add("HTTP-Referer", "https://tryvoiceink.com");
				req.Headers.Add("X-Title", "VoiceInk");
			}
			JsonNode jsonNode = JsonNode.Parse(await SendAsync(req, timeout, ct))?["choices"]?[0];
			string text = jsonNode?["finish_reason"]?.ToString()?.ToLowerInvariant();
			bool flag2 = openRouter;
			if (flag2)
			{
				bool flag3;
				switch (text)
				{
				case "length":
				case "max_tokens":
				case "max_output_tokens":
					flag3 = true;
					break;
				default:
					flag3 = false;
					break;
				}
				flag2 = flag3;
			}
			if (flag2)
			{
				throw EnhancementException.Truncated;
			}
			JsonNode jsonNode2 = jsonNode?["message"]?["content"];
			return (jsonNode2 is JsonArray source) ? string.Concat(source.Select((JsonNode p) => p?["text"]?.ToString() ?? "")) : (jsonNode2?.ToString() ?? "");
		}
	}

	private static string NitroVariant(string model)
	{
		if (!model.Split('/').Last().Contains(':'))
		{
			return model + ":nitro";
		}
		return model;
	}

	private static async Task<string> Anthropic(string baseUrl, string key, string model, IReadOnlyList<ChatMsg> messages, string? system, TimeSpan timeout, CancellationToken ct)
	{
		JsonArray jsonArray = new JsonArray();
		foreach (ChatMsg message in messages)
		{
			jsonArray.Add(new JsonObject
			{
				["role"] = ((message.Role == "assistant") ? "assistant" : "user"),
				["content"] = message.Content
			});
		}
		JsonObject jsonObject = new JsonObject
		{
			["model"] = model,
			["max_tokens"] = 4096,
			["temperature"] = 0.3,
			["messages"] = jsonArray
		};
		if (!string.IsNullOrEmpty(system))
		{
			jsonObject["system"] = system;
		}
		using HttpRequestMessage req = Post(baseUrl + "/messages", jsonObject);
		req.Headers.Add("x-api-key", key);
		req.Headers.Add("anthropic-version", "2023-06-01");
		JsonNode? jsonNode = JsonNode.Parse(await SendAsync(req, timeout, ct));
		if (jsonNode?["stop_reason"]?.ToString() == "max_tokens")
		{
			throw EnhancementException.Truncated;
		}
		return string.Concat((jsonNode?["content"]?.AsArray() ?? new JsonArray()).Select((JsonNode p) => p?["text"]?.ToString() ?? ""));
	}

	private static async Task<string> Gemini(string baseUrl, string key, string model, IReadOnlyList<ChatMsg> messages, string? system, TimeSpan timeout, CancellationToken ct)
	{
		JsonArray jsonArray = new JsonArray();
		foreach (ChatMsg message in messages)
		{
			JsonObject obj = new JsonObject { ["role"] = ((message.Role == "assistant") ? "model" : "user") };
			JsonNode reference = new JsonObject { ["text"] = message.Content };
			obj["parts"] = new JsonArray(new ReadOnlySpan<JsonNode>(ref reference));
			jsonArray.Add(obj);
		}
		JsonObject jsonObject = new JsonObject { ["temperature"] = 0.3 };
		string text = ReasoningConfig.GeminiThinkingLevel(model);
		if (text != null)
		{
			jsonObject["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = text };
		}
		JsonObject jsonObject2 = new JsonObject
		{
			["contents"] = jsonArray,
			["generationConfig"] = jsonObject
		};
		if (!string.IsNullOrEmpty(system))
		{
			JsonObject jsonObject3 = new JsonObject();
			JsonNode reference2 = new JsonObject { ["text"] = system };
			jsonObject3["parts"] = new JsonArray(new ReadOnlySpan<JsonNode>(ref reference2));
			jsonObject2["systemInstruction"] = jsonObject3;
		}
		using HttpRequestMessage req = Post(baseUrl + "/models/" + Uri.EscapeDataString(model) + ":generateContent", jsonObject2);
		req.Headers.Add("x-goog-api-key", key);
		JsonNode? obj2 = JsonNode.Parse(await SendAsync(req, timeout, ct))?["candidates"]?[0];
		if (obj2?["finishReason"]?.ToString() == "MAX_TOKENS")
		{
			throw EnhancementException.Truncated;
		}
		return string.Concat(from p in obj2?["content"]?["parts"]?.AsArray() ?? new JsonArray()
			where p == null || !(p["thought"]?.GetValue<bool>()).GetValueOrDefault()
			select p?["text"]?.ToString() ?? "");
	}

	private static async Task<string> Ollama(string baseUrl, string model, IReadOnlyList<ChatMsg> messages, string? system, TimeSpan timeout, CancellationToken ct)
	{
		JsonArray jsonArray = new JsonArray();
		if (!string.IsNullOrEmpty(system))
		{
			jsonArray.Add(new JsonObject
			{
				["role"] = "system",
				["content"] = system
			});
		}
		foreach (ChatMsg message in messages)
		{
			jsonArray.Add(new JsonObject
			{
				["role"] = message.Role,
				["content"] = message.Content
			});
		}
		JsonObject body = new JsonObject
		{
			["model"] = model,
			["messages"] = jsonArray,
			["stream"] = false,
			["options"] = new JsonObject { ["temperature"] = 0.3 }
		};
		using HttpRequestMessage req = Post(baseUrl.Replace("/v1", "") + "/api/chat", body);
		return JsonNode.Parse(await SendAsync(req, timeout, ct))?["message"]?["content"]?.ToString() ?? "";
	}

	private static string ChatPrompt(IReadOnlyList<ChatMsg> messages)
	{
		StringBuilder stringBuilder = new StringBuilder("<conversation>\n");
		foreach (ChatMsg message in messages)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(31, 2, stringBuilder2);
			handler.AppendLiteral("<message role=\"");
			handler.AppendFormatted(message.Role);
			handler.AppendLiteral("\">\n");
			handler.AppendFormatted(message.Content);
			handler.AppendLiteral("\n</message>\n\n");
			stringBuilder2.Append(ref handler);
		}
		return stringBuilder.Append("</conversation>").ToString();
	}
}
