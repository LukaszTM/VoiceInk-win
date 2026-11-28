using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class CloudClients
{
	private static readonly HttpClient Http = new HttpClient(new SocketsHttpHandler
	{
		PooledConnectionLifetime = TimeSpan.FromMinutes(5L)
	})
	{
		Timeout = Timeout.InfiniteTimeSpan
	};

	private const int TimeoutSec = 120;

	public static async Task<string> TranscribeAsync(ModelInfo m, string apiKey, float[] samples, string? lang, IReadOnlyList<string> vocab, CancellationToken ct)
	{
		string apiKey2 = apiKey;
		ModelInfo i = m;
		string lang2 = lang;
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		cts.CancelAfter(TimeSpan.FromSeconds(120L));
		CancellationToken t = cts.Token;
		List<string> terms = (from v in vocab
			where !string.IsNullOrWhiteSpace(v)
			select v.Trim()).Distinct().ToList();
		try
		{
			if (i.ProviderId == "cartesia")
			{
				return await Cartesia(apiKey2, samples, terms, t);
			}
			byte[] wav = AudioUtil.ToWav(samples);
			return i.ProviderId switch
			{
				"groq" => await OpenAiCompat("https://api.groq.com/openai/v1/audio/transcriptions", apiKey2, i.Name, wav, lang2, GroqPrompt(terms), t), 
				"deepgram" => await Deepgram(apiKey2, i.Name, wav, lang2, terms, t), 
				"elevenlabs" => await Retry(terms, (List<string> v) => ElevenLabs(apiKey2, i.Name, wav, lang2, v, t)), 
				"gemini" => await Gemini(apiKey2, i.Name, wav, lang2, terms, t), 
				"mistral" => await Retry(terms, (List<string> v) => Mistral(apiKey2, i.Name, wav, lang2, v, t)), 
				"assemblyai" => await Retry(terms, (List<string> v) => AssemblyAI(apiKey2, i.Name, wav, lang2, v, t)), 
				"soniox" => await Soniox(apiKey2, i.Name, wav, lang2, terms, t), 
				"speechmatics" => await Speechmatics(apiKey2, wav, lang2, terms, t), 
				"xai" => await Xai(apiKey2, wav, lang2, t), 
				"openrouter" => await OpenRouter(apiKey2, i.Name, wav, lang2, t), 
				_ => throw new CloudException(Loc.F("Unsupported provider '{0}'.", i.ProviderId)), 
			};
		}
		catch (OperationCanceledException) when (!ct.IsCancellationRequested)
		{
			throw new CloudException(Loc.F("{0}: request timed out after {1}s.", i.ProviderName, 120));
		}
		catch (HttpRequestException ex2)
		{
			throw new CloudException(Loc.F("{0}: network error - {1}", i.ProviderName, ex2.Message));
		}
	}

	public static async Task<string> TranscribeCustomAsync(CustomCloudModel m, float[] samples, string? lang, CancellationToken ct)
	{
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		cts.CancelAfter(TimeSpan.FromSeconds(120L));
		try
		{
			return await OpenAiCompat(m.ApiEndpoint, m.ApiKey, m.ModelName, AudioUtil.ToWav(samples), lang, null, cts.Token);
		}
		catch (OperationCanceledException) when (!ct.IsCancellationRequested)
		{
			throw new CloudException(Loc.T("Custom model: request timed out."));
		}
		catch (HttpRequestException ex2)
		{
			throw new CloudException(Loc.F("Custom model: network error - {0}", ex2.Message));
		}
	}

	private static async Task<string> Retry(List<string> terms, Func<List<string>, Task<string>> call)
	{
		string result = default(string);
		int num;
		try
		{
			result = await call(terms);
			return result;
		}
		catch (CloudException ex) when (((Func<bool>)delegate
		{
			// Could not convert BlockContainer to single expression
			bool flag = terms.Count > 0;
			if (flag)
			{
				int status = ex.Status;
				flag = ((status == 400 || status == 422) ? true : false);
			}
			return flag;
		}).Invoke())
		{
			num = 1;
		}
		if (num != 1)
		{
			return result;
		}
		return await call(new List<string>());
	}

	private static async Task<(int status, string body)> Send(HttpRequestMessage req, string prov, CancellationToken ct, bool throwOnError = true)
	{
		using HttpResponseMessage resp = await Http.SendAsync(req, ct);
		string text = await resp.Content.ReadAsStringAsync(ct);
		int statusCode = (int)resp.StatusCode;
		if (throwOnError && !resp.IsSuccessStatusCode)
		{
			throw new CloudException(Loc.F("{0}: HTTP {1} - {2}", prov, statusCode, Trim(text)), statusCode);
		}
		return (status: statusCode, body: text);
	}

	private static string Trim(string s)
	{
		s = s.Replace("\r", " ").Replace("\n", " ");
		if (s.Length <= 300)
		{
			return s;
		}
		return s.Substring(0, 300);
	}

	private static ByteArrayContent WavPart(byte[] wav)
	{
		ByteArrayContent byteArrayContent = new ByteArrayContent(wav);
		byteArrayContent.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
		return byteArrayContent;
	}

	private static JsonNode Parse(string body, string prov)
	{
		try
		{
			return JsonNode.Parse(body) ?? throw new Exception();
		}
		catch
		{
			throw new CloudException(Loc.F("{0}: invalid response - {1}", prov, Trim(body)));
		}
	}

	private static string Text(JsonNode j, string prov, string field = "text")
	{
		string text = j[field]?.GetValue<string>();
		if (text == null)
		{
			throw new CloudException(Loc.F("{0}: no transcription returned.", prov));
		}
		return text.Trim();
	}

	private static HttpRequestMessage Req(HttpMethod m, string url, string? bearer = null)
	{
		HttpRequestMessage httpRequestMessage = new HttpRequestMessage(m, url);
		if (bearer != null)
		{
			httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
		}
		return httpRequestMessage;
	}

	private static string? GroqPrompt(List<string> terms)
	{
		List<string> list = new List<string>();
		int num = 0;
		foreach (string term in terms)
		{
			int num2 = Encoding.UTF8.GetByteCount(term) + ((list.Count != 0) ? 2 : 0);
			if (num2 <= 896 - num)
			{
				list.Add(term);
				num += num2;
			}
		}
		if (list.Count != 0)
		{
			return string.Join(", ", list);
		}
		return null;
	}

	private static async Task<string> OpenAiCompat(string url, string key, string model, byte[] wav, string? lang, string? prompt, CancellationToken ct)
	{
		using MultipartFormDataContent form = new MultipartFormDataContent();
		form.Add(WavPart(wav), "file", "audio.wav");
		form.Add(new StringContent(model), "model");
		form.Add(new StringContent("json"), "response_format");
		form.Add(new StringContent("0"), "temperature");
		if (!string.IsNullOrEmpty(lang))
		{
			form.Add(new StringContent(lang), "language");
		}
		if (!string.IsNullOrEmpty(prompt))
		{
			form.Add(new StringContent(prompt), "prompt");
		}
		using HttpRequestMessage req = Req(HttpMethod.Post, url, string.IsNullOrEmpty(key) ? null : key);
		req.Content = form;
		return Text(Parse((await Send(req, "Transcription API", ct)).Item2, "Transcription API"), "Transcription API");
	}

	private static async Task<string> Deepgram(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
	{
		List<string> list = new List<string>
		{
			"model=" + model,
			"smart_format=true",
			"punctuate=true"
		};
		if (!string.IsNullOrEmpty(lang))
		{
			list.Add("language=" + Uri.EscapeDataString(lang));
		}
		else if (model == "nova-3")
		{
			list.Add("language=multi");
		}
		foreach (string item in terms.Take(100))
		{
			list.Add("keyterm=" + Uri.EscapeDataString(item));
		}
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, "https://api.deepgram.com/v1/listen?" + string.Join("&", list));
		req.Headers.Authorization = new AuthenticationHeaderValue("Token", key);
		req.Content = WavPart(wav);
		return (Parse((await Send(req, "Deepgram", ct)).Item2, "Deepgram")["results"]?["channels"]?[0]?["alternatives"]?[0]?["transcript"]?.GetValue<string>() ?? throw new CloudException(Loc.T("Deepgram: no transcription returned."))).Trim();
	}

	private static async Task<string> ElevenLabs(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
	{
		using MultipartFormDataContent form = new MultipartFormDataContent();
		form.Add(new StringContent(model), "model_id");
		form.Add(new StringContent("false"), "tag_audio_events");
		if (!string.IsNullOrEmpty(lang))
		{
			form.Add(new StringContent(lang), "language_code");
		}
		if (model != "scribe_v3")
		{
			foreach (string item in terms.Where((string t) => t.Length < 50).Take(100))
			{
				form.Add(new StringContent(item), "keyterms");
			}
		}
		form.Add(WavPart(wav), "file", "audio.wav");
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, "https://api.elevenlabs.io/v1/speech-to-text")
		{
			Content = form
		};
		req.Headers.Add("xi-api-key", key);
		return Text(Parse((await Send(req, "ElevenLabs", ct)).Item2, "ElevenLabs"), "ElevenLabs");
	}

	private static async Task<string> Gemini(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
	{
		string text = "Transcribe this audio verbatim. Output only the transcript text, with natural punctuation, no commentary.";
		if (!string.IsNullOrEmpty(lang))
		{
			text += $" The spoken language is {ModelCatalog.LanguageName(lang)} ({lang}).";
		}
		if (terms.Count > 0)
		{
			text = text + " Likely terms and names: " + string.Join(", ", terms.Take(100)) + ".";
		}
		JsonObject jsonObject = new JsonObject();
		JsonObject jsonObject2 = new JsonObject();
		jsonObject2["parts"] = new JsonArray(new JsonObject { ["text"] = text }, new JsonObject { ["inline_data"] = new JsonObject
		{
			["mime_type"] = "audio/wav",
			["data"] = Convert.ToBase64String(wav)
		} });
		jsonObject["contents"] = new JsonArray(jsonObject2);
		jsonObject["generationConfig"] = new JsonObject { ["temperature"] = 0 };
		JsonObject jsonObject3 = jsonObject;
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, "https://generativelanguage.googleapis.com/v1beta/models/" + model + ":generateContent")
		{
			Content = new StringContent(jsonObject3.ToJsonString(), Encoding.UTF8, "application/json")
		};
		req.Headers.Add("x-goog-api-key", key);
		JsonArray jsonArray = Parse((await Send(req, "Gemini", ct)).Item2, "Gemini")["candidates"]?[0]?["content"]?["parts"]?.AsArray();
		string obj = ((jsonArray == null) ? null : string.Concat(jsonArray.Select((JsonNode p) => p?["text"]?.GetValue<string>() ?? "")));
		if (string.IsNullOrWhiteSpace(obj))
		{
			throw new CloudException(Loc.T("Gemini: no transcription returned."));
		}
		return obj.Trim();
	}

	private static async Task<string> Mistral(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
	{
		if (model == "voxtral-mini-transcribe-realtime-3-0")
		{
			model = "voxtral-mini-transcribe-3-0";
		}
		using MultipartFormDataContent form = new MultipartFormDataContent();
		form.Add(new StringContent(model), "model");
		if (!string.IsNullOrEmpty(lang))
		{
			form.Add(new StringContent(ModelInfo.BaseCode(lang)), "language");
		}
		foreach (string item in terms.Where((string t) => !t.Contains(',')).Take(100))
		{
			form.Add(new StringContent(item), "context_bias");
		}
		form.Add(WavPart(wav), "file", "audio.wav");
		using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, "https://api.mistral.ai/v1/audio/transcriptions")
		{
			Content = form
		};
		req.Headers.Add("x-api-key", key);
		return Text(Parse((await Send(req, "Mistral", ct)).Item2, "Mistral"), "Mistral");
	}

	private static async Task<string> AssemblyAI(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
	{
		if (model == "universal-3-6-pro")
		{
			string text = ((lang == null) ? null : ModelInfo.BaseCode(lang));
			model = ((text == null || ModelCatalog.Find("universal-3-5-pro").Languages.ContainsKey(text)) ? "universal-3-5-pro" : "universal-2");
		}
		using HttpRequestMessage up = new HttpRequestMessage(HttpMethod.Post, "https://api.assemblyai.com/v2/upload")
		{
			Content = new ByteArrayContent(wav)
		};
		up.Headers.TryAddWithoutValidation("authorization", key);
		up.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
		string text2 = Parse((await Send(up, "AssemblyAI", ct)).Item2, "AssemblyAI")["upload_url"]?.GetValue<string>() ?? throw new CloudException(Loc.T("AssemblyAI: upload failed."));
		JsonObject obj = new JsonObject { ["audio_url"] = text2 };
		JsonNode reference = model;
		obj["speech_models"] = new JsonArray(new ReadOnlySpan<JsonNode>(ref reference));
		obj["punctuate"] = true;
		obj["format_text"] = true;
		JsonObject jsonObject = obj;
		if (!string.IsNullOrEmpty(lang))
		{
			jsonObject["language_code"] = lang;
		}
		else
		{
			jsonObject["language_detection"] = true;
		}
		if (terms.Count > 0)
		{
			jsonObject["keyterms_prompt"] = new JsonArray(terms.Take(100).Select((Func<string, JsonNode>)((string t) => t)).ToArray());
		}
		using HttpRequestMessage create = new HttpRequestMessage(HttpMethod.Post, "https://api.assemblyai.com/v2/transcript")
		{
			Content = new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json")
		};
		create.Headers.TryAddWithoutValidation("authorization", key);
		string id = Parse((await Send(create, "AssemblyAI", ct)).Item2, "AssemblyAI")["id"]?.GetValue<string>() ?? throw new CloudException(Loc.T("AssemblyAI: no job id."));
		while (true)
		{
			await Task.Delay(700, ct);
			using HttpRequestMessage poll = new HttpRequestMessage(HttpMethod.Get, "https://api.assemblyai.com/v2/transcript/" + id);
			poll.Headers.TryAddWithoutValidation("authorization", key);
			JsonNode jsonNode = Parse((await Send(poll, "AssemblyAI", ct)).Item2, "AssemblyAI");
			string text3 = jsonNode["status"]?.GetValue<string>();
			if (text3 == "completed")
			{
				return (jsonNode["text"]?.GetValue<string>() ?? "").Trim();
			}
			if (text3 == "error")
			{
				throw new CloudException("AssemblyAI: " + (jsonNode["error"]?.GetValue<string>() ?? Loc.T("transcription failed")));
			}
		}
	}

	private static async Task<string> Soniox(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
	{
		using MultipartFormDataContent form = new MultipartFormDataContent();
		form.Add(WavPart(wav), "file", "audio.wav");
		using HttpRequestMessage up = Req(HttpMethod.Post, "https://api.soniox.com/v1/files", key);
		up.Content = form;
		string fileId = Parse((await Send(up, "Soniox", ct)).Item2, "Soniox")["id"]?.GetValue<string>() ?? throw new CloudException(Loc.T("Soniox: upload failed."));
		string tid = null;
		string result;
		try
		{
			JsonObject jsonObject = new JsonObject
			{
				["model"] = model,
				["file_id"] = fileId
			};
			if (!string.IsNullOrEmpty(lang))
			{
				JsonNode reference = ModelInfo.BaseCode(lang);
				jsonObject["language_hints"] = new JsonArray(new ReadOnlySpan<JsonNode>(ref reference));
			}
			else
			{
				jsonObject["enable_language_identification"] = true;
			}
			if (terms.Count > 0)
			{
				jsonObject["context"] = new JsonObject { ["terms"] = new JsonArray(terms.Take(100).Select((Func<string, JsonNode>)((string t) => t)).ToArray()) };
			}
			using HttpRequestMessage httpRequestMessage = Req(HttpMethod.Post, "https://api.soniox.com/v1/transcriptions", key);
			httpRequestMessage.Content = new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json");
			tid = Parse((await Send(httpRequestMessage, "Soniox", ct)).Item2, "Soniox")["id"]?.GetValue<string>() ?? throw new CloudException(Loc.T("Soniox: no job id."));
			while (true)
			{
				await Task.Delay(600, ct);
				using HttpRequestMessage poll = Req(HttpMethod.Get, "https://api.soniox.com/v1/transcriptions/" + tid, key);
				JsonNode jsonNode = Parse((await Send(poll, "Soniox", ct)).Item2, "Soniox");
				string text = jsonNode["status"]?.GetValue<string>();
				if (text == "completed")
				{
					break;
				}
				if (text == "error")
				{
					throw new CloudException("Soniox: " + (jsonNode["error_message"]?.GetValue<string>() ?? Loc.T("transcription failed")));
				}
				continue;
			}
			using HttpRequestMessage req = Req(HttpMethod.Get, "https://api.soniox.com/v1/transcriptions/" + tid + "/transcript", key);
			JsonNode jsonNode2 = Parse((await Send(req, "Soniox", ct)).Item2, "Soniox");
			result = (jsonNode2["text"]?.GetValue<string>() ?? "").Trim();
		}
		finally
		{
			try
			{
				if (tid != null)
				{
					using HttpRequestMessage httpRequestMessage = Req(HttpMethod.Delete, "https://api.soniox.com/v1/transcriptions/" + tid, key);
					await Send(httpRequestMessage, "Soniox", CancellationToken.None, throwOnError: false);
				}
				using HttpRequestMessage req = Req(HttpMethod.Delete, "https://api.soniox.com/v1/files/" + fileId, key);
				await Send(req, "Soniox", CancellationToken.None, throwOnError: false);
			}
			catch
			{
			}
		}
		return result;
	}

	private static async Task<string> Speechmatics(string key, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
	{
		JsonObject jsonObject = new JsonObject
		{
			["language"] = (string.IsNullOrEmpty(lang) ? "auto" : ModelInfo.BaseCode(lang)),
			["operating_point"] = "enhanced"
		};
		if (terms.Count > 0)
		{
			jsonObject["additional_vocab"] = new JsonArray(terms.Take(100).Select((Func<string, JsonNode>)((string t) => new JsonObject { ["content"] = t })).ToArray());
		}
		JsonObject jsonObject2 = new JsonObject
		{
			["type"] = "transcription",
			["transcription_config"] = jsonObject
		};
		using MultipartFormDataContent form = new MultipartFormDataContent();
		form.Add(new StringContent(jsonObject2.ToJsonString(), Encoding.UTF8), "config");
		form.Add(WavPart(wav), "data_file", "audio.wav");
		using HttpRequestMessage create = Req(HttpMethod.Post, "https://asr.api.speechmatics.com/v2/jobs", key);
		create.Content = form;
		string id2 = Parse((await Send(create, "Speechmatics", ct)).Item2, "Speechmatics")["id"]?.GetValue<string>() ?? throw new CloudException(Loc.T("Speechmatics: no job id."));
		while (true)
		{
			await Task.Delay(800, ct);
			using HttpRequestMessage poll = Req(HttpMethod.Get, "https://asr.api.speechmatics.com/v2/jobs/" + id2, key);
			string text = Parse((await Send(poll, "Speechmatics", ct)).Item2, "Speechmatics")["job"]?["status"]?.GetValue<string>();
			bool flag;
			switch (text)
			{
			case "rejected":
			case "deleted":
			case "expired":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				throw new CloudException(Loc.F("Speechmatics: job {0}", text));
			}
			continue;
		}
		HttpRequestMessage get4 = Req(HttpMethod.Get, "https://asr.api.speechmatics.com/v2/jobs/" + id2 + "/transcript?format=txt", key);
		try
		{
			return (await Send(get4, "Speechmatics", ct)).Item2.Trim();
		}
		finally
		{
			if (get4 != null)
			{
				((IDisposable)get4).Dispose();
			}
		}
	}

	private static async Task<string> Xai(string key, byte[] wav, string? lang, CancellationToken ct)
	{
		using MultipartFormDataContent form = new MultipartFormDataContent();
		form.Add(new StringContent("true"), "format");
		if (!string.IsNullOrEmpty(lang))
		{
			form.Add(new StringContent(ModelInfo.BaseCode(lang)), "language");
		}
		form.Add(WavPart(wav), "file", "audio.wav");
		using HttpRequestMessage req = Req(HttpMethod.Post, "https://api.x.ai/v1/stt", key);
		req.Content = form;
		return Text(Parse((await Send(req, "xAI", ct)).Item2, "xAI"), "xAI");
	}

	private static async Task<string> OpenRouter(string key, string model, byte[] wav, string? lang, CancellationToken ct)
	{
		JsonObject jsonObject = new JsonObject
		{
			["model"] = model,
			["input_audio"] = new JsonObject
			{
				["data"] = Convert.ToBase64String(wav),
				["format"] = "wav"
			}
		};
		if (!string.IsNullOrEmpty(lang))
		{
			jsonObject["language"] = lang;
		}
		using HttpRequestMessage req = Req(HttpMethod.Post, "https://openrouter.ai/api/v1/audio/transcriptions", key);
		req.Content = new StringContent(jsonObject.ToJsonString(), Encoding.UTF8, "application/json");
		return Text(Parse((await Send(req, "OpenRouter", ct)).Item2, "OpenRouter"), "OpenRouter");
	}

	private static async Task<string> Cartesia(string key, float[] samples, List<string> terms, CancellationToken ct)
	{
		ClientWebSocket ws = new ClientWebSocket();
		try
		{
			string uriString = "wss://api.cartesia.ai/stt/websocket?model=ink-2&language=en&encoding=pcm_s16le&sample_rate=16000&cartesia_version=2025-04-16&api_key=" + Uri.EscapeDataString(key);
			try
			{
				await ws.ConnectAsync(new Uri(uriString), ct);
			}
			catch (WebSocketException ex)
			{
				throw new CloudException(Loc.F("Cartesia: connection failed - {0}", ex.Message));
			}
			StringBuilder sb = new StringBuilder();
			Task recv = Task.Run(async delegate
			{
				byte[] buf = new byte[16384];
				while (ws.State == WebSocketState.Open)
				{
					MemoryStream ms = new MemoryStream();
					WebSocketReceiveResult webSocketReceiveResult;
					do
					{
						webSocketReceiveResult = await ws.ReceiveAsync(buf, ct);
						ms.Write(buf, 0, webSocketReceiveResult.Count);
					}
					while (!webSocketReceiveResult.EndOfMessage);
					if (webSocketReceiveResult.MessageType == WebSocketMessageType.Close)
					{
						break;
					}
					JsonNode jsonNode = JsonNode.Parse(Encoding.UTF8.GetString(ms.ToArray()));
					string text = jsonNode?["type"]?.GetValue<string>();
					if (text == "transcript" && (jsonNode?["is_final"]?.GetValue<bool>()).GetValueOrDefault())
					{
						sb.Append(jsonNode["text"]?.GetValue<string>()).Append(' ');
					}
					else
					{
						bool flag;
						switch (text)
						{
						case "error":
							throw new CloudException("Cartesia: " + (jsonNode?["message"]?.GetValue<string>() ?? "error"));
						case "done":
						case "flush_done":
							flag = true;
							break;
						default:
							flag = false;
							break;
						}
						if (flag)
						{
							break;
						}
					}
				}
			}, ct);
			byte[] pcm = AudioUtil.ToPcm16(samples);
			for (int o = 0; o < pcm.Length; o += 32000)
			{
				await ws.SendAsync(new ArraySegment<byte>(pcm, o, Math.Min(32000, pcm.Length - o)), WebSocketMessageType.Binary, endOfMessage: true, ct);
			}
			await ws.SendAsync(Encoding.UTF8.GetBytes("done"), WebSocketMessageType.Text, endOfMessage: true, ct);
			await recv;
			try
			{
				await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
			}
			catch
			{
			}
			return sb.ToString().Trim();
		}
		finally
		{
			if (ws != null)
			{
				((IDisposable)ws).Dispose();
			}
		}
	}

	public static async Task<(bool ok, string message)> VerifyKeyAsync(string providerId, string key, CancellationToken ct = default(CancellationToken))
	{
		if (string.IsNullOrWhiteSpace(key))
		{
			return (ok: false, message: Loc.T("No API key entered"));
		}
		try
		{
			using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
			cts.CancelAfter(TimeSpan.FromSeconds(15L));
			HttpRequestMessage httpRequestMessage;
			switch (providerId)
			{
			case "groq":
				httpRequestMessage = Req(HttpMethod.Get, "https://api.groq.com/openai/v1/models", key);
				break;
			case "deepgram":
				httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://api.deepgram.com/v1/projects");
				httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Token", key);
				break;
			case "elevenlabs":
				httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://api.elevenlabs.io/v1/models");
				httpRequestMessage.Headers.Add("xi-api-key", key);
				break;
			case "gemini":
				httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1");
				httpRequestMessage.Headers.Add("x-goog-api-key", key);
				break;
			case "mistral":
				httpRequestMessage = Req(HttpMethod.Get, "https://api.mistral.ai/v1/models", key);
				break;
			case "soniox":
				httpRequestMessage = Req(HttpMethod.Get, "https://api.soniox.com/v1/files?limit=1", key);
				break;
			case "speechmatics":
				httpRequestMessage = Req(HttpMethod.Get, "https://asr.api.speechmatics.com/v2/jobs?limit=1", key);
				break;
			case "assemblyai":
				httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://api.assemblyai.com/v2/transcript?limit=1");
				httpRequestMessage.Headers.TryAddWithoutValidation("authorization", key);
				break;
			case "xai":
				httpRequestMessage = Req(HttpMethod.Get, "https://api.x.ai/v1/api-key", key);
				break;
			case "openrouter":
				httpRequestMessage = Req(HttpMethod.Get, "https://openrouter.ai/api/v1/auth/key", key);
				break;
			case "cartesia":
				httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://api.cartesia.ai/voices?limit=1");
				httpRequestMessage.Headers.Add("X-API-Key", key);
				httpRequestMessage.Headers.Add("Cartesia-Version", "2025-04-16");
				break;
			default:
				return (ok: false, message: Loc.T("Unknown provider"));
			}
			using (httpRequestMessage)
			{
				var (num, s) = await Send(httpRequestMessage, providerId, cts.Token, throwOnError: false);
				if (num >= 200 && num < 300)
				{
					return (ok: true, message: Loc.T("API key is valid"));
				}
				if ((num == 401 || num == 403) ? true : false)
				{
					return (ok: false, message: Loc.T("Invalid API key"));
				}
				return (ok: false, message: $"HTTP {num}: {Trim(s)}");
			}
		}
		catch (OperationCanceledException)
		{
			return (ok: false, message: Loc.T("Timed out"));
		}
		catch (Exception ex2)
		{
			return (ok: false, message: ex2.Message);
		}
	}

	public static async Task<(bool ok, string message)> TestCustomEndpointAsync(string endpoint, string apiKey, string modelName, CancellationToken ct = default(CancellationToken))
	{
		if (!Uri.TryCreate(endpoint, UriKind.Absolute, out Uri result) || (!(result.Scheme == "https") && (!(result.Scheme == "http") || (!result.IsLoopback && !(result.Host == "localhost")))))
		{
			return (ok: false, message: Loc.T("Endpoint must use HTTPS (plain HTTP is allowed only for localhost)"));
		}
		try
		{
			using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
			cts.CancelAfter(TimeSpan.FromSeconds(15L));
			using MultipartFormDataContent form = new MultipartFormDataContent();
			form.Add(WavPart(new byte[1024]), "file", "probe.wav");
			form.Add(new StringContent(modelName), "model");
			using HttpRequestMessage req = Req(HttpMethod.Post, endpoint, string.IsNullOrEmpty(apiKey) ? null : apiKey);
			req.Content = form;
			var (num, s) = await Send(req, "Custom", cts.Token, throwOnError: false);
			bool flag;
			switch (num)
			{
			case 200:
			case 400:
			case 415:
			case 422:
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				return (ok: true, message: Loc.T("Connection OK (endpoint reachable and authenticated)"));
			}
			if ((num == 401 || num == 403) ? true : false)
			{
				return (ok: false, message: Loc.T("Invalid API key"));
			}
			if (num == 404)
			{
				return (ok: false, message: Loc.T("Endpoint not found (HTTP 404) - check the API endpoint URL"));
			}
			return (ok: false, message: $"HTTP {num}: {Trim(s)}");
		}
		catch (OperationCanceledException)
		{
			return (ok: false, message: Loc.T("Timed out"));
		}
		catch (Exception ex2)
		{
			return (ok: false, message: ex2.Message);
		}
	}

	public static async Task<int> RefreshOpenRouterAsync(CancellationToken ct = default(CancellationToken))
	{
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		cts.CancelAfter(TimeSpan.FromSeconds(20L));
		List<OpenRouterEntry> list = new List<OpenRouterEntry>();
		string[] array = new string[2] { "https://openrouter.ai/api/v1/models?output_modalities=transcription", "https://openrouter.ai/api/v1/models" };
		foreach (string url in array)
		{
			using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url);
			var (num, body) = await Send(req, "OpenRouter", cts.Token, throwOnError: false);
			if (num != 200)
			{
				continue;
			}
			JsonArray jsonArray = Parse(body, "OpenRouter")["data"]?.AsArray();
			if (jsonArray == null)
			{
				continue;
			}
			foreach (JsonNode item in jsonArray)
			{
				string text = item?["id"]?.GetValue<string>();
				if (text != null)
				{
					List<string> list2 = (from x in item?["architecture"]?["output_modalities"]?.AsArray()
						select x?.GetValue<string>()).ToList() ?? new List<string>();
					List<string> list3 = (from x in item?["architecture"]?["input_modalities"]?.AsArray()
						select x?.GetValue<string>()).ToList() ?? new List<string>();
					if (list2.Contains("transcription") || (url.EndsWith("models") && list3.Contains("audio") && list2.Count == 1 && list2[0] == "text" && (text.Contains("whisper") || text.Contains("transcribe") || text.Contains("voxtral") || text.Contains("stt"))))
					{
						list.Add(new OpenRouterEntry
						{
							Id = text,
							Name = (item?["name"]?.GetValue<string>() ?? text)
						});
					}
				}
			}
			if (list.Count <= 0)
			{
				continue;
			}
			break;
		}
		if (list.Count == 0)
		{
			throw new CloudException(Loc.T("OpenRouter: no speech-to-text models found."));
		}
		ModelCatalog.SaveOpenRouterCatalog(list);
		return list.Count;
	}
}
