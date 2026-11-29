using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public class CloudException : Exception
{
    public int Status { get; }
    public CloudException(string msg, int status = 0) : base(msg) { Status = status; }
}

/// <summary>Batch transcription clients for every cloud provider (REST, plus Cartesia WebSocket).</summary>
public static class CloudClients
{
    static readonly HttpClient Http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    { Timeout = Timeout.InfiniteTimeSpan };

    const int TimeoutSec = 120;

    // ---------- entry ----------
    public static async Task<string> TranscribeAsync(ModelInfo m, string apiKey, float[] samples, string? lang, IReadOnlyList<string> vocab, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(TimeoutSec));
        var t = cts.Token;
        var terms = vocab.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v.Trim()).Distinct().ToList();
        try
        {
            if (m.ProviderId == "cartesia") return await Cartesia(apiKey, samples, terms, t);
            var wav = AudioUtil.ToWav(samples);
            return m.ProviderId switch
            {
                "groq" => await OpenAiCompat("https://api.groq.com/openai/v1/audio/transcriptions", apiKey, m.Name, wav, lang, GroqPrompt(terms), t),
                "deepgram" => await Deepgram(apiKey, m.Name, wav, lang, terms, t),
                "elevenlabs" => await Retry(terms, v => ElevenLabs(apiKey, m.Name, wav, lang, v, t)),
                "gemini" => await Gemini(apiKey, m.Name, wav, lang, terms, t),
                "mistral" => await Retry(terms, v => Mistral(apiKey, m.Name, wav, lang, v, t)),
                "assemblyai" => await Retry(terms, v => AssemblyAI(apiKey, m.Name, wav, lang, v, t)),
                "soniox" => await Soniox(apiKey, m.Name, wav, lang, terms, t),
                "speechmatics" => await Speechmatics(apiKey, wav, lang, terms, t),
                "xai" => await Xai(apiKey, wav, lang, t),
                "openrouter" => await OpenRouter(apiKey, m.Name, wav, lang, t),
                _ => throw new CloudException(Loc.F("Unsupported provider '{0}'.", m.ProviderId)),
            };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new CloudException(Loc.F("{0}: request timed out after {1}s.", m.ProviderName, TimeoutSec));
        }
        catch (HttpRequestException ex)
        {
            throw new CloudException(Loc.F("{0}: network error - {1}", m.ProviderName, ex.Message));
        }
    }

    public static async Task<string> TranscribeCustomAsync(CustomCloudModel m, float[] samples, string? lang, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(TimeoutSec));
        try { return await OpenAiCompat(m.ApiEndpoint, m.ApiKey, m.ModelName, AudioUtil.ToWav(samples), lang, null, cts.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new CloudException(Loc.T("Custom model: request timed out.")); }
        catch (HttpRequestException ex) { throw new CloudException(Loc.F("Custom model: network error - {0}", ex.Message)); }
    }

    /// <summary>Retry once without vocabulary if the provider rejects the biasing field.</summary>
    static async Task<string> Retry(List<string> terms, Func<List<string>, Task<string>> call)
    {
        try { return await call(terms); }
        catch (CloudException ex) when (terms.Count > 0 && ex.Status is 400 or 422) { return await call(new List<string>()); }
    }

    // ---------- helpers ----------
    static async Task<(int status, string body)> Send(HttpRequestMessage req, string prov, CancellationToken ct, bool throwOnError = true)
    {
        using var resp = await Http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        int code = (int)resp.StatusCode;
        if (throwOnError && !resp.IsSuccessStatusCode)
            throw new CloudException(Loc.F("{0}: HTTP {1} - {2}", prov, code, Trim(body)), code);
        return (code, body);
    }

    static string Trim(string s) { s = s.Replace("\r", " ").Replace("\n", " "); return s.Length > 300 ? s[..300] : s; }

    static ByteArrayContent WavPart(byte[] wav) { var c = new ByteArrayContent(wav); c.Headers.ContentType = new MediaTypeHeaderValue("audio/wav"); return c; }

    static JsonNode Parse(string body, string prov)
    {
        try { return JsonNode.Parse(body) ?? throw new Exception(); }
        catch { throw new CloudException(Loc.F("{0}: invalid response - {1}", prov, Trim(body))); }
    }

    static string Text(JsonNode j, string prov, string field = "text")
    {
        var t = j[field]?.GetValue<string>();
        if (t == null) throw new CloudException(Loc.F("{0}: no transcription returned.", prov));
        return t.Trim();
    }

    static HttpRequestMessage Req(HttpMethod m, string url, string? bearer = null)
    {
        var r = new HttpRequestMessage(m, url);
        if (bearer != null) r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return r;
    }

    // ---------- OpenAI-compatible (Groq, custom) ----------
    static string? GroqPrompt(List<string> terms)
    {
        // Groq rejects prompts over 896 UTF-8 bytes.
        var sel = new List<string>(); int bytes = 0;
        foreach (var t in terms)
        {
            int need = Encoding.UTF8.GetByteCount(t) + (sel.Count == 0 ? 0 : 2);
            if (need > 896 - bytes) continue;
            sel.Add(t); bytes += need;
        }
        return sel.Count == 0 ? null : string.Join(", ", sel);
    }

    static async Task<string> OpenAiCompat(string url, string key, string model, byte[] wav, string? lang, string? prompt, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        form.Add(WavPart(wav), "file", "audio.wav");
        form.Add(new StringContent(model), "model");
        form.Add(new StringContent("json"), "response_format");
        form.Add(new StringContent("0"), "temperature");
        if (!string.IsNullOrEmpty(lang)) form.Add(new StringContent(lang), "language");
        if (!string.IsNullOrEmpty(prompt)) form.Add(new StringContent(prompt), "prompt");
        using var req = Req(HttpMethod.Post, url, string.IsNullOrEmpty(key) ? null : key);
        req.Content = form;
        var (_, body) = await Send(req, "Transcription API", ct);
        return Text(Parse(body, "Transcription API"), "Transcription API");
    }

    // ---------- Deepgram ----------
    static async Task<string> Deepgram(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
    {
        var q = new List<string> { "model=" + model, "smart_format=true", "punctuate=true" };
        if (!string.IsNullOrEmpty(lang)) q.Add("language=" + Uri.EscapeDataString(lang));
        else if (model == "nova-3") q.Add("language=multi");
        foreach (var t in terms.Take(100)) q.Add("keyterm=" + Uri.EscapeDataString(t));
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.deepgram.com/v1/listen?" + string.Join("&", q));
        req.Headers.Authorization = new AuthenticationHeaderValue("Token", key);
        req.Content = WavPart(wav);
        var (_, body) = await Send(req, "Deepgram", ct);
        var j = Parse(body, "Deepgram");
        var t0 = j["results"]?["channels"]?[0]?["alternatives"]?[0]?["transcript"]?.GetValue<string>();
        return (t0 ?? throw new CloudException(Loc.T("Deepgram: no transcription returned."))).Trim();
    }

    // ---------- ElevenLabs ----------
    static async Task<string> ElevenLabs(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(model), "model_id");
        form.Add(new StringContent("false"), "tag_audio_events");
        if (!string.IsNullOrEmpty(lang)) form.Add(new StringContent(lang), "language_code");
        if (model != "scribe_v3") foreach (var t in terms.Where(t => t.Length < 50).Take(100)) form.Add(new StringContent(t), "keyterms");
        form.Add(WavPart(wav), "file", "audio.wav");
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.elevenlabs.io/v1/speech-to-text") { Content = form };
        req.Headers.Add("xi-api-key", key);
        var (_, body) = await Send(req, "ElevenLabs", ct);
        return Text(Parse(body, "ElevenLabs"), "ElevenLabs");
    }

    // ---------- Gemini ----------
    static async Task<string> Gemini(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
    {
        var prompt = "Transcribe this audio verbatim. Output only the transcript text, with natural punctuation, no commentary.";
        if (!string.IsNullOrEmpty(lang)) prompt += $" The spoken language is {ModelCatalog.LanguageName(lang)} ({lang}).";
        if (terms.Count > 0) prompt += " Likely terms and names: " + string.Join(", ", terms.Take(100)) + ".";
        var body = new JsonObject
        {
            ["contents"] = new JsonArray(new JsonObject
            {
                ["parts"] = new JsonArray(
                    new JsonObject { ["text"] = prompt },
                    new JsonObject { ["inline_data"] = new JsonObject { ["mime_type"] = "audio/wav", ["data"] = Convert.ToBase64String(wav) } })
            }),
            ["generationConfig"] = new JsonObject { ["temperature"] = 0 },
        };
        using var req = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent")
        { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
        req.Headers.Add("x-goog-api-key", key);
        var (_, resp) = await Send(req, "Gemini", ct);
        var parts = Parse(resp, "Gemini")["candidates"]?[0]?["content"]?["parts"]?.AsArray();
        var text = parts == null ? null : string.Concat(parts.Select(p => p?["text"]?.GetValue<string>() ?? ""));
        if (string.IsNullOrWhiteSpace(text)) throw new CloudException(Loc.T("Gemini: no transcription returned."));
        return text.Trim();
    }

    // ---------- Mistral ----------
    static async Task<string> Mistral(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
    {
        if (model == "voxtral-mini-transcribe-realtime-3-0") model = "voxtral-mini-transcribe-3-0";
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(model), "model");
        if (!string.IsNullOrEmpty(lang)) form.Add(new StringContent(ModelInfo.BaseCode(lang)), "language");
        foreach (var t in terms.Where(t => !t.Contains(',')).Take(100)) form.Add(new StringContent(t), "context_bias");
        form.Add(WavPart(wav), "file", "audio.wav");
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.mistral.ai/v1/audio/transcriptions") { Content = form };
        req.Headers.Add("x-api-key", key);
        var (_, body) = await Send(req, "Mistral", ct);
        return Text(Parse(body, "Mistral"), "Mistral");
    }

    // ---------- AssemblyAI ----------
    static async Task<string> AssemblyAI(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
    {
        const string P = "AssemblyAI";
        // The 3.6 Pro model is streaming-only: use a prerecorded model for files.
        if (model == "universal-3-6-pro")
        {
            var l = lang == null ? null : ModelInfo.BaseCode(lang);
            model = l == null || ModelCatalog.Find("universal-3-5-pro")!.Languages.ContainsKey(l) ? "universal-3-5-pro" : "universal-2";
        }
        using var up = new HttpRequestMessage(HttpMethod.Post, "https://api.assemblyai.com/v2/upload") { Content = new ByteArrayContent(wav) };
        up.Headers.TryAddWithoutValidation("authorization", key);
        up.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var uploadUrl = Parse((await Send(up, P, ct)).body, P)["upload_url"]?.GetValue<string>() ?? throw new CloudException(Loc.T("AssemblyAI: upload failed."));

        var cfg = new JsonObject { ["audio_url"] = uploadUrl, ["speech_models"] = new JsonArray(model), ["punctuate"] = true, ["format_text"] = true };
        if (!string.IsNullOrEmpty(lang)) { cfg["language_code"] = lang; } else cfg["language_detection"] = true;
        if (terms.Count > 0) cfg["keyterms_prompt"] = new JsonArray(terms.Take(100).Select(t => (JsonNode)t).ToArray());
        using var create = new HttpRequestMessage(HttpMethod.Post, "https://api.assemblyai.com/v2/transcript") { Content = new StringContent(cfg.ToJsonString(), Encoding.UTF8, "application/json") };
        create.Headers.TryAddWithoutValidation("authorization", key);
        var id = Parse((await Send(create, P, ct)).body, P)["id"]?.GetValue<string>() ?? throw new CloudException(Loc.T("AssemblyAI: no job id."));

        while (true)
        {
            await Task.Delay(700, ct);
            using var poll = new HttpRequestMessage(HttpMethod.Get, "https://api.assemblyai.com/v2/transcript/" + id);
            poll.Headers.TryAddWithoutValidation("authorization", key);
            var j = Parse((await Send(poll, P, ct)).body, P);
            var st = j["status"]?.GetValue<string>();
            if (st == "completed") return (j["text"]?.GetValue<string>() ?? "").Trim();
            if (st == "error") throw new CloudException("AssemblyAI: " + (j["error"]?.GetValue<string>() ?? Loc.T("transcription failed")));
        }
    }

    // ---------- Soniox ----------
    static async Task<string> Soniox(string key, string model, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
    {
        const string P = "Soniox";
        using var form = new MultipartFormDataContent();
        form.Add(WavPart(wav), "file", "audio.wav");
        using var up = Req(HttpMethod.Post, "https://api.soniox.com/v1/files", key);
        up.Content = form;
        var fileId = Parse((await Send(up, P, ct)).body, P)["id"]?.GetValue<string>() ?? throw new CloudException(Loc.T("Soniox: upload failed."));
        string? tid = null;
        try
        {
            var cfg = new JsonObject { ["model"] = model, ["file_id"] = fileId };
            if (!string.IsNullOrEmpty(lang)) { cfg["language_hints"] = new JsonArray(ModelInfo.BaseCode(lang)); }
            else cfg["enable_language_identification"] = true;
            if (terms.Count > 0) cfg["context"] = new JsonObject { ["terms"] = new JsonArray(terms.Take(100).Select(t => (JsonNode)t).ToArray()) };
            using var create = Req(HttpMethod.Post, "https://api.soniox.com/v1/transcriptions", key);
            create.Content = new StringContent(cfg.ToJsonString(), Encoding.UTF8, "application/json");
            tid = Parse((await Send(create, P, ct)).body, P)["id"]?.GetValue<string>() ?? throw new CloudException(Loc.T("Soniox: no job id."));
            while (true)
            {
                await Task.Delay(600, ct);
                using var poll = Req(HttpMethod.Get, "https://api.soniox.com/v1/transcriptions/" + tid, key);
                var j = Parse((await Send(poll, P, ct)).body, P);
                var st = j["status"]?.GetValue<string>();
                if (st == "completed") break;
                if (st == "error") throw new CloudException("Soniox: " + (j["error_message"]?.GetValue<string>() ?? Loc.T("transcription failed")));
            }
            using var get = Req(HttpMethod.Get, $"https://api.soniox.com/v1/transcriptions/{tid}/transcript", key);
            var tr = Parse((await Send(get, P, ct)).body, P);
            return (tr["text"]?.GetValue<string>() ?? "").Trim();
        }
        finally
        {
            // best-effort cleanup
            try
            {
                if (tid != null) { using var d = Req(HttpMethod.Delete, "https://api.soniox.com/v1/transcriptions/" + tid, key); await Send(d, P, CancellationToken.None, false); }
                using var d2 = Req(HttpMethod.Delete, "https://api.soniox.com/v1/files/" + fileId, key); await Send(d2, P, CancellationToken.None, false);
            }
            catch { }
        }
    }

    // ---------- Speechmatics ----------
    static async Task<string> Speechmatics(string key, byte[] wav, string? lang, List<string> terms, CancellationToken ct)
    {
        const string P = "Speechmatics";
        var tc = new JsonObject { ["language"] = string.IsNullOrEmpty(lang) ? "auto" : ModelInfo.BaseCode(lang), ["operating_point"] = "enhanced" };
        if (terms.Count > 0) tc["additional_vocab"] = new JsonArray(terms.Take(100).Select(t => (JsonNode)new JsonObject { ["content"] = t }).ToArray());
        var cfg = new JsonObject { ["type"] = "transcription", ["transcription_config"] = tc };
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(cfg.ToJsonString(), Encoding.UTF8), "config");
        form.Add(WavPart(wav), "data_file", "audio.wav");
        using var create = Req(HttpMethod.Post, "https://asr.api.speechmatics.com/v2/jobs", key);
        create.Content = form;
        var id = Parse((await Send(create, P, ct)).body, P)["id"]?.GetValue<string>() ?? throw new CloudException(Loc.T("Speechmatics: no job id."));
        while (true)
        {
            await Task.Delay(800, ct);
            using var poll = Req(HttpMethod.Get, "https://asr.api.speechmatics.com/v2/jobs/" + id, key);
            var st = Parse((await Send(poll, P, ct)).body, P)["job"]?["status"]?.GetValue<string>();
            if (st == "done") break;
            if (st is "rejected" or "deleted" or "expired") throw new CloudException(Loc.F("Speechmatics: job {0}", st));
        }
        using var get = Req(HttpMethod.Get, $"https://asr.api.speechmatics.com/v2/jobs/{id}/transcript?format=txt", key);
        return (await Send(get, P, ct)).body.Trim();
    }

    // ---------- xAI ----------
    static async Task<string> Xai(string key, byte[] wav, string? lang, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("true"), "format");
        if (!string.IsNullOrEmpty(lang)) form.Add(new StringContent(ModelInfo.BaseCode(lang)), "language");
        form.Add(WavPart(wav), "file", "audio.wav");   // xAI expects the file last
        using var req = Req(HttpMethod.Post, "https://api.x.ai/v1/stt", key);
        req.Content = form;
        var (_, body) = await Send(req, "xAI", ct);
        return Text(Parse(body, "xAI"), "xAI");
    }

    // ---------- OpenRouter ----------
    static async Task<string> OpenRouter(string key, string model, byte[] wav, string? lang, CancellationToken ct)
    {
        var o = new JsonObject
        {
            ["model"] = model,
            ["input_audio"] = new JsonObject { ["data"] = Convert.ToBase64String(wav), ["format"] = "wav" },
        };
        if (!string.IsNullOrEmpty(lang)) o["language"] = lang;
        using var req = Req(HttpMethod.Post, "https://openrouter.ai/api/v1/audio/transcriptions", key);
        req.Content = new StringContent(o.ToJsonString(), Encoding.UTF8, "application/json");
        var (_, body) = await Send(req, "OpenRouter", ct);
        return Text(Parse(body, "OpenRouter"), "OpenRouter");
    }

    // ---------- Cartesia (streaming only) ----------
    static async Task<string> Cartesia(string key, float[] samples, List<string> terms, CancellationToken ct)
    {
        using var ws = new ClientWebSocket();
        var url = "wss://api.cartesia.ai/stt/websocket?model=ink-2&language=en&encoding=pcm_s16le&sample_rate=16000&cartesia_version=2025-04-16&api_key=" + Uri.EscapeDataString(key);
        try { await ws.ConnectAsync(new Uri(url), ct); }
        catch (WebSocketException ex) { throw new CloudException(Loc.F("Cartesia: connection failed - {0}", ex.Message)); }

        var sb = new StringBuilder();
        var recv = Task.Run(async () =>
        {
            var buf = new byte[16384];
            while (ws.State == WebSocketState.Open)
            {
                var ms = new System.IO.MemoryStream();
                WebSocketReceiveResult r;
                do { r = await ws.ReceiveAsync(buf, ct); ms.Write(buf, 0, r.Count); } while (!r.EndOfMessage);
                if (r.MessageType == WebSocketMessageType.Close) break;
                var j = JsonNode.Parse(Encoding.UTF8.GetString(ms.ToArray()));
                var type = j?["type"]?.GetValue<string>();
                if (type == "transcript" && (j?["is_final"]?.GetValue<bool>() ?? false))
                    sb.Append(j!["text"]?.GetValue<string>()).Append(' ');
                else if (type == "error") throw new CloudException("Cartesia: " + (j?["message"]?.GetValue<string>() ?? "error"));
                else if (type is "done" or "flush_done") break;
            }
        }, ct);

        var pcm = AudioUtil.ToPcm16(samples);
        for (int o = 0; o < pcm.Length; o += 32000)
            await ws.SendAsync(new ArraySegment<byte>(pcm, o, Math.Min(32000, pcm.Length - o)), WebSocketMessageType.Binary, true, ct);
        await ws.SendAsync(Encoding.UTF8.GetBytes("done"), WebSocketMessageType.Text, true, ct);
        await recv;
        try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); } catch { }
        return sb.ToString().Trim();
    }

    // ---------- key verification ----------
    public static async Task<(bool ok, string message)> VerifyKeyAsync(string providerId, string key, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key)) return (false, Loc.T("No API key entered"));
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(15));
            HttpRequestMessage req;
            switch (providerId)
            {
                case "groq": req = Req(HttpMethod.Get, "https://api.groq.com/openai/v1/models", key); break;
                case "deepgram": req = new HttpRequestMessage(HttpMethod.Get, "https://api.deepgram.com/v1/projects"); req.Headers.Authorization = new AuthenticationHeaderValue("Token", key); break;
                case "elevenlabs": req = new HttpRequestMessage(HttpMethod.Get, "https://api.elevenlabs.io/v1/models"); req.Headers.Add("xi-api-key", key); break;
                case "gemini": req = new HttpRequestMessage(HttpMethod.Get, "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1"); req.Headers.Add("x-goog-api-key", key); break;
                case "mistral": req = Req(HttpMethod.Get, "https://api.mistral.ai/v1/models", key); break;
                case "soniox": req = Req(HttpMethod.Get, "https://api.soniox.com/v1/files?limit=1", key); break;
                case "speechmatics": req = Req(HttpMethod.Get, "https://asr.api.speechmatics.com/v2/jobs?limit=1", key); break;
                case "assemblyai": req = new HttpRequestMessage(HttpMethod.Get, "https://api.assemblyai.com/v2/transcript?limit=1"); req.Headers.TryAddWithoutValidation("authorization", key); break;
                case "xai": req = Req(HttpMethod.Get, "https://api.x.ai/v1/api-key", key); break;
                case "openrouter": req = Req(HttpMethod.Get, "https://openrouter.ai/api/v1/auth/key", key); break;
                case "cartesia": req = new HttpRequestMessage(HttpMethod.Get, "https://api.cartesia.ai/voices?limit=1"); req.Headers.Add("X-API-Key", key); req.Headers.Add("Cartesia-Version", "2025-04-16"); break;
                default: return (false, Loc.T("Unknown provider"));
            }
            using (req)
            {
                var (code, body) = await Send(req, providerId, cts.Token, false);
                if (code is >= 200 and < 300) return (true, Loc.T("API key is valid"));
                if (code is 401 or 403) return (false, Loc.T("Invalid API key"));
                return (false, $"HTTP {code}: {Trim(body)}");
            }
        }
        catch (OperationCanceledException) { return (false, Loc.T("Timed out")); }
        catch (Exception ex) { return (false, ex.Message); }
    }

    /// <summary>Probes an OpenAI-compatible endpoint with a tiny junk upload; auth is checked before the audio.</summary>
    public static async Task<(bool ok, string message)> TestCustomEndpointAsync(string endpoint, string apiKey, string modelName, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var u) ||
            !(u.Scheme == "https" || (u.Scheme == "http" && (u.IsLoopback || u.Host == "localhost"))))
            return (false, Loc.T("Endpoint must use HTTPS (plain HTTP is allowed only for localhost)"));
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(15));
            using var form = new MultipartFormDataContent();
            form.Add(WavPart(new byte[1024]), "file", "probe.wav");
            form.Add(new StringContent(modelName), "model");
            using var req = Req(HttpMethod.Post, endpoint, string.IsNullOrEmpty(apiKey) ? null : apiKey);
            req.Content = form;
            var (code, body) = await Send(req, "Custom", cts.Token, false);
            if (code is 200 or 400 or 415 or 422) return (true, Loc.T("Connection OK (endpoint reachable and authenticated)"));
            if (code is 401 or 403) return (false, Loc.T("Invalid API key"));
            if (code == 404) return (false, Loc.T("Endpoint not found (HTTP 404) - check the API endpoint URL"));
            return (false, $"HTTP {code}: {Trim(body)}");
        }
        catch (OperationCanceledException) { return (false, Loc.T("Timed out")); }
        catch (Exception ex) { return (false, ex.Message); }
    }

    /// <summary>Refreshes the OpenRouter speech-to-text catalog (best effort) and persists it.</summary>
    public static async Task<int> RefreshOpenRouterAsync(CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(20));
        var list = new List<OpenRouterEntry>();
        foreach (var url in new[] { "https://openrouter.ai/api/v1/models?output_modalities=transcription", "https://openrouter.ai/api/v1/models" })
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            var (code, body) = await Send(req, "OpenRouter", cts.Token, false);
            if (code != 200) continue;
            var data = Parse(body, "OpenRouter")["data"]?.AsArray();
            if (data == null) continue;
            foreach (var d in data)
            {
                var id = d?["id"]?.GetValue<string>();
                if (id == null) continue;
                var outs = d?["architecture"]?["output_modalities"]?.AsArray().Select(x => x?.GetValue<string>()).ToList() ?? new();
                var ins = d?["architecture"]?["input_modalities"]?.AsArray().Select(x => x?.GetValue<string>()).ToList() ?? new();
                bool stt = outs.Contains("transcription") ||
                           (url.EndsWith("models") && ins.Contains("audio") && outs.Count == 1 && outs[0] == "text" &&
                            (id.Contains("whisper") || id.Contains("transcribe") || id.Contains("voxtral") || id.Contains("stt")));
                if (stt) list.Add(new OpenRouterEntry { Id = id, Name = d?["name"]?.GetValue<string>() ?? id });
            }
            if (list.Count > 0) break;
        }
        if (list.Count == 0) throw new CloudException(Loc.T("OpenRouter: no speech-to-text models found."));
        ModelCatalog.SaveOpenRouterCatalog(list);
        return list.Count;
    }
}
