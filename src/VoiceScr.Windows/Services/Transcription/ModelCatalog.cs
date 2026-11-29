using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public enum ModelKind { Local, Cloud, Custom }

/// <summary>One selectable transcription model (local ggml, cloud, or user-defined).</summary>
public class ModelInfo
{
    /// <summary>Selection key stored in settings / ResolvedConfig.ModelId.</summary>
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";          // provider-side model name
    public string Display { get; init; } = "";
    public string Description { get; init; } = "";
    public string ProviderId { get; init; } = "whisper";
    public string ProviderName { get; init; } = "Whisper";
    public ModelKind Kind { get; init; }
    public string Size { get; init; } = "";
    public double Speed { get; init; }
    public double Accuracy { get; init; }
    public double Ram { get; init; }
    public bool SupportsStreaming { get; init; }
    public bool Imported { get; init; }
    public IReadOnlyDictionary<string, string> Languages { get; init; } = new Dictionary<string, string>();
    public bool IsMultilingual => Languages.Count > 1;
    public bool SupportsLanguage(string code) => string.IsNullOrEmpty(code) || Languages.ContainsKey(code) || Languages.ContainsKey(BaseCode(code));
    public static string BaseCode(string c) { var i = c.IndexOfAny(new[] { '-', '_' }); return i > 0 ? c[..i] : c; }
}

public class CloudProviderInfo
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string KeyUrl { get; init; } = "";
    public bool StreamingOnly { get; init; }
}

/// <summary>User-defined OpenAI-compatible transcription endpoint.</summary>
public class CustomCloudModel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DisplayName { get; set; } = "";
    public string ApiEndpoint { get; set; } = "https://api.openai.com/v1/audio/transcriptions";
    public string ModelName { get; set; } = "whisper-1";
    public string ApiKeyProtected { get; set; } = "";
    public bool IsMultilingual { get; set; } = true;

    [JsonIgnore]
    public string ApiKey { get => CloudKeys.Unprotect(ApiKeyProtected); set => ApiKeyProtected = CloudKeys.Protect(value); }
    [JsonIgnore] public string SelectionKey => "Custom:" + Id;
}

public class CustomModelsFile { public List<CustomCloudModel> Models { get; set; } = new(); }
public class OpenRouterFile { public List<OpenRouterEntry> Models { get; set; } = new(); }
public class OpenRouterEntry { public string Id { get; set; } = ""; public string Name { get; set; } = ""; }

public static class ModelCatalog
{
    // ---------------- languages ----------------
    static readonly Dictionary<string, string> LangNames = new(StringComparer.Ordinal)
    {
        ["auto"] = "Auto-detect", ["af"] = "Afrikaans", ["sq"] = "Albanian", ["am"] = "Amharic", ["ar"] = "Arabic", ["hy"] = "Armenian",
        ["as"] = "Assamese", ["az"] = "Azerbaijani", ["ba"] = "Bashkir", ["eu"] = "Basque", ["be"] = "Belarusian", ["bn"] = "Bengali",
        ["bs"] = "Bosnian", ["br"] = "Breton", ["bg"] = "Bulgarian", ["my"] = "Burmese", ["yue"] = "Cantonese", ["ca"] = "Catalan",
        ["ceb"] = "Cebuano", ["zh"] = "Chinese", ["hr"] = "Croatian", ["cs"] = "Czech", ["da"] = "Danish", ["nl"] = "Dutch",
        ["en"] = "English", ["et"] = "Estonian", ["fo"] = "Faroese", ["fa"] = "Persian", ["fil"] = "Filipino", ["fi"] = "Finnish",
        ["fr"] = "French", ["gl"] = "Galician", ["ka"] = "Georgian", ["de"] = "German", ["el"] = "Greek", ["gu"] = "Gujarati",
        ["ht"] = "Haitian Creole", ["ha"] = "Hausa", ["haw"] = "Hawaiian", ["he"] = "Hebrew", ["hi"] = "Hindi", ["hu"] = "Hungarian",
        ["is"] = "Icelandic", ["ig"] = "Igbo", ["id"] = "Indonesian", ["ga"] = "Irish", ["it"] = "Italian", ["ja"] = "Japanese",
        ["jw"] = "Javanese", ["jv"] = "Javanese", ["kn"] = "Kannada", ["kk"] = "Kazakh", ["km"] = "Khmer", ["ko"] = "Korean", ["ku"] = "Kurdish",
        ["ky"] = "Kyrgyz", ["lo"] = "Lao", ["la"] = "Latin", ["lv"] = "Latvian", ["ln"] = "Lingala", ["lt"] = "Lithuanian",
        ["lb"] = "Luxembourgish", ["mk"] = "Macedonian", ["mg"] = "Malagasy", ["ms"] = "Malay", ["ml"] = "Malayalam", ["mt"] = "Maltese",
        ["mi"] = "Maori", ["mr"] = "Marathi", ["mn"] = "Mongolian", ["ne"] = "Nepali", ["no"] = "Norwegian", ["nb"] = "Norwegian Bokmal",
        ["nn"] = "Nynorsk", ["oc"] = "Occitan", ["or"] = "Odia", ["ps"] = "Pashto", ["pl"] = "Polish", ["pt"] = "Portuguese",
        ["pa"] = "Punjabi", ["ro"] = "Romanian", ["ru"] = "Russian", ["sa"] = "Sanskrit", ["sr"] = "Serbian", ["sn"] = "Shona",
        ["sd"] = "Sindhi", ["si"] = "Sinhala", ["sk"] = "Slovak", ["sl"] = "Slovenian", ["so"] = "Somali", ["es"] = "Spanish",
        ["su"] = "Sundanese", ["sw"] = "Swahili", ["sv"] = "Swedish", ["tl"] = "Tagalog", ["tg"] = "Tajik", ["ta"] = "Tamil",
        ["tt"] = "Tatar", ["te"] = "Telugu", ["th"] = "Thai", ["bo"] = "Tibetan", ["tr"] = "Turkish", ["tk"] = "Turkmen",
        ["uk"] = "Ukrainian", ["ur"] = "Urdu", ["uz"] = "Uzbek", ["vi"] = "Vietnamese", ["cy"] = "Welsh", ["wo"] = "Wolof",
        ["xh"] = "Xhosa", ["yi"] = "Yiddish", ["yo"] = "Yoruba", ["zu"] = "Zulu", ["rup"] = "Aromanian", ["kea"] = "Kabuverdianu",
    };

    public static string LanguageName(string code)
    {
        if (LangNames.TryGetValue(code, out var n)) return n;
        var b = ModelInfo.BaseCode(code);
        if (b.Length < code.Length && LangNames.TryGetValue(b, out var bn)) return $"{bn} ({code[(b.Length + 1)..]})";
        return code;
    }

    static Dictionary<string, string> Langs(IEnumerable<string> codes, bool auto)
    {
        var d = new Dictionary<string, string>();
        if (auto) d["auto"] = "Auto-detect";
        foreach (var c in codes) d[c] = LanguageName(c);
        return d;
    }

    static string[] S(string s) => s.Split(new[] { ' ', ',', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);

    static readonly string[] WhisperCodes = S("af am ar as az ba be bg bn bo br bs ca cs cy da de el en es et eu fa fi fo fr gl gu ha haw he hi hr ht hu hy id is it ja jw ka kk km kn ko la lb ln lo lt lv mg mi mk ml mn mr ms mt my ne nl nn no oc pa pl ps pt ro ru sa sd si sk sl sn so sq sr su sv sw ta te tg th tk tl tr tt uk ur uz vi yi yo yue zh");
    static readonly string[] AaiU36 = S("af ar yue ca da nl en et fi fr gl de he hi it ja ko zh mr no nn fa pt ro ru es sv tr ur vi xh zu");
    static readonly string[] AaiU35 = S("en es fr de it pt ar da nl he hi ja zh vi fi no sv tr ca");
    static readonly string[] AaiU2 = S("en es fr de it pt nl hi ja zh fi ko pl ru tr uk vi af sq am ar hy as az ba eu be bn bs br bg my ca hr cs da et fo gl ka el gu ht ha haw he hu is id jw kn kk km lo la lv ln lt lb mk mg ms ml mt mi mr mn ne no nn oc pa ps fa ro sa sr sn sd si sk sl so su sw sv tl tg ta tt te th bo tk ur uz cy yi yo");
    static readonly string[] Nova3 = S("af af-ZA ar ar-AE ar-SA ar-QA ar-KW ar-SY ar-LB ar-PS ar-JO ar-EG ar-SD ar-TD ar-MA ar-DZ ar-TN ar-IQ ar-IR hy be bn bs bg ca zh-HK zh zh-CN zh-Hans zh-TW zh-Hant hr cs da da-DK nl en en-US en-AU en-GB en-IN en-NZ et fi nl-BE fr fr-CA ka ka-GE de de-CH el gu gu-IN he hi hu id it ja kn ko ko-KR lv lt mk ms mr ne no fa pl pt pt-BR pt-PT pa pa-IN ro ru sr sk sl es es-419 sv sv-SE tl ta te th th-TH tr uk ur vi");
    static readonly string[] Nova3Med = S("en en-US en-AU en-CA en-GB en-IE en-IN en-NZ");
    static readonly string[] Eleven = S("af am ar as az be bg bn bs ca cs cy da de el en es et eu fa fi fil fr ga gl gu ha he hi hr hu hy id ig is it ja jw ka kk km kn ko ku ky lb ln lo lt lv mi mk ml mn mr ms mt my ne nl no or pa pl ps pt ro ru sd sk sl sn so sr sv sw ta tg te th tr uk ur uz vi wo xh yo yue zh zu");
    static readonly string[] GeminiCodes = S("af-ZA am-ET ar-EG as-IN az-AZ be-BY bg-BG bn-BD bn-IN bs-BA ca-ES ceb cs-CZ da-DK de-DE el-GR en-GB en-IN en-US es-419 es-US et-EE fa-IR fil-PH fi-FI fr-FR gl-ES gu-IN ha-NG he-IL hi-IN hr-HR hu-HU hy-AM id-ID is-IS it-IT ja-JP jv-ID ka-GE kea-CV kk-KZ km-KH kn-IN ko-KR ky-KG ln-CD lt-LT lv-LV mk-MK ml-IN mn-MN mr-IN ms-MY mt-MT my-MM nb-NO ne-NP nl-NL or-IN pa-IN pl-PL pt-BR pt-PT ro-RO ru-RU sk-SK sl-SI sr-RS sv-SE sw-KE te-IN tg-TJ th-TH tr-TR uk-UA uz-UZ vi-VN");
    static readonly string[] MistralFile = S("ar bn bg ca zh hr cs da nl en et fi fr de el gu hi hu is id ga it ja kn ko lv lt mk ms ml mt mr no fa pl pt ro ru sk sl es sv tl te th tr uk vi");
    static readonly string[] MistralRt = S("ar bn bg ca zh cs nl en et fi fr de el gu hi id it ja kn ko lv mk ms ml mr no fa pl pt ro ru sk es tl te tr");
    static readonly string[] SonioxCodes = S("af sq ar az eu be bn bs bg ca zh hr cs da nl en et fi fr gl de el gu he hi hu id it ja kn kk ko lv lt mk ms ml mr no fa pl pt pa ro ru sr sk sl es sw sv tl ta te th tr uk ur vi cy");
    static readonly string[] SpeechmaticsCodes = S("ar ba eu be bn bg yue ca hr cs da nl en et fi fr gl de el he hi hu id it ja ko lv lt ms mt mr mn no fa pl pt ro ru sk sl es sw sv tl ta th tr uk ur vi cy zh");
    static readonly string[] XaiCodes = S("ar cs da nl en fil fr de hi id it ja ko mk ms fa pl pt ro ru es sv th tr vi");

    // ---------------- providers ----------------
    public static readonly CloudProviderInfo[] Providers =
    {
        new() { Id = "groq", Name = "Groq", KeyUrl = "https://console.groq.com/keys" },
        new() { Id = "elevenlabs", Name = "ElevenLabs", KeyUrl = "https://elevenlabs.io/app/settings/api-keys" },
        new() { Id = "deepgram", Name = "Deepgram", KeyUrl = "https://console.deepgram.com/" },
        new() { Id = "mistral", Name = "Mistral", KeyUrl = "https://console.mistral.ai/api-keys" },
        new() { Id = "gemini", Name = "Gemini", KeyUrl = "https://aistudio.google.com/apikey" },
        new() { Id = "soniox", Name = "Soniox", KeyUrl = "https://console.soniox.com/" },
        new() { Id = "speechmatics", Name = "Speechmatics", KeyUrl = "https://portal.speechmatics.com/" },
        new() { Id = "assemblyai", Name = "AssemblyAI", KeyUrl = "https://www.assemblyai.com/dashboard" },
        new() { Id = "xai", Name = "xAI", KeyUrl = "https://console.x.ai/" },
        new() { Id = "cartesia", Name = "Cartesia", KeyUrl = "https://play.cartesia.ai/keys", StreamingOnly = true },
        new() { Id = "openrouter", Name = "OpenRouter", KeyUrl = "https://openrouter.ai/keys" },
    };

    public static CloudProviderInfo? Provider(string id) => Providers.FirstOrDefault(p => p.Id == id);

    // ---------------- local ----------------
    static ModelInfo W(string name, string disp, string size, bool multi, string desc, double speed, double acc, double ram) => new()
    {
        Id = name, Name = name, Display = disp, Description = desc, Size = size, Speed = speed, Accuracy = acc, Ram = ram,
        Kind = ModelKind.Local, ProviderId = "whisper", ProviderName = "Whisper (local)",
        Languages = multi ? Langs(WhisperCodes, true) : new Dictionary<string, string> { ["en"] = "English" },
    };

    static readonly ModelInfo[] BuiltInLocal =
    {
        W("ggml-tiny", "Tiny", "75 MB", true, "Tiny model, fastest, least accurate", 0.95, 0.6, 0.3),
        W("ggml-tiny.en", "Tiny (English)", "75 MB", false, "Tiny model optimized for English, fastest, least accurate", 0.95, 0.65, 0.3),
        W("ggml-base", "Base", "142 MB", true, "Base model, good balance between speed and accuracy, supports multiple languages", 0.85, 0.72, 0.5),
        W("ggml-base.en", "Base (English)", "142 MB", false, "Base model optimized for English, good balance between speed and accuracy", 0.85, 0.75, 0.5),
        W("ggml-base-q5_1", "Base (Quantized)", "60 MB", true, "Quantized Base model, lightest on memory, good for older laptops", 0.88, 0.7, 0.35),
        W("ggml-small", "Small", "488 MB", true, "Small model, clearly more accurate than Base and still usable without a GPU", 0.78, 0.84, 1.0),
        W("ggml-small-q5_1", "Small (Quantized)", "190 MB", true, "Quantized Small model, best accuracy for low-end computers", 0.8, 0.82, 0.6),
        W("ggml-large-v2", "Large v2", "2.9 GB", true, "Large model v2, slower than Medium but more accurate", 0.3, 0.95, 3.8),
        W("ggml-large-v3", "Large v3", "2.9 GB", true, "Large model v3, very slow but most accurate", 0.3, 0.95, 3.9),
        W("ggml-large-v3-turbo", "Large v3 Turbo", "1.5 GB", true, "Large model v3 Turbo, faster than v3 with similar accuracy", 0.75, 0.94, 1.8),
        W("ggml-large-v3-turbo-q5_0", "Large v3 Turbo (Quantized)", "547 MB", true, "Quantized version of Large v3 Turbo, faster with slightly lower accuracy", 0.75, 0.94, 1.0),
    };

    public static IReadOnlyList<ModelInfo> BuiltInLocalModels => BuiltInLocal;

    /// <summary>Built-in ggml models plus any imported *.bin files found in the models folder.</summary>
    public static List<ModelInfo> LocalModels()
    {
        var list = BuiltInLocal.ToList();
        try
        {
            if (Directory.Exists(ModelManager.Dir))
                foreach (var f in Directory.GetFiles(ModelManager.Dir, "*.bin"))
                {
                    var n = Path.GetFileNameWithoutExtension(f);
                    if (BuiltInLocal.Any(m => m.Id == n)) continue;
                    var mb = new FileInfo(f).Length / 1048576.0;
                    list.Add(new ModelInfo
                    {
                        Id = n, Name = n, Display = n, Description = "Imported custom ggml model", Imported = true,
                        Size = mb >= 1024 ? $"{mb / 1024:0.0} GB" : $"{mb:0} MB",
                        Kind = ModelKind.Local, ProviderId = "whisper", ProviderName = "Whisper (local)",
                        Languages = n.EndsWith(".en") ? new Dictionary<string, string> { ["en"] = "English" } : Langs(WhisperCodes, true),
                    });
                }
        }
        catch { }
        return list;
    }

    // ---------------- cloud ----------------
    static ModelInfo C(string prov, string name, string disp, string desc, bool stream, IEnumerable<string> codes, bool auto) => new()
    {
        Id = name, Name = name, Display = disp, Description = desc, Kind = ModelKind.Cloud, ProviderId = prov,
        ProviderName = Provider(prov)?.Name ?? prov, SupportsStreaming = stream, Languages = Langs(codes, auto),
    };

    static List<ModelInfo> BuiltInCloud() => new()
    {
        C("groq", "whisper-large-v3-turbo", "Whisper Large v3 Turbo", "Whisper Large v3 Turbo model with Groq's lightning-speed inference", false, WhisperCodes, true),
        C("elevenlabs", "scribe_v3", "Scribe V3", "ElevenLabs' Scribe V3 for recorded audio and Scribe V3 Live for real-time dictation", true, Eleven, true),
        C("elevenlabs", "scribe_v2", "Scribe V2", "ElevenLabs' Scribe V2 for recorded audio and real-time dictation", true, Eleven, true),
        C("elevenlabs", "scribe_v2_medical", "Scribe V2 Medical", "Optimized for clinical audio and medical terminology in 90+ languages. Transcribes after recording stops.", false, Eleven, true),
        C("deepgram", "nova-3", "Nova 3", "Deepgram's latest Nova 3 model for fast, accurate transcription", true, Nova3, true),
        C("deepgram", "nova-3-medical", "Nova 3 Medical", "Specialized medical transcription model optimized for clinical environments", true, Nova3Med, false),
        C("mistral", "voxtral-small-transcribe-3-0", "Voxtral Small Transcribe 3", "Mistral's highest-accuracy Voxtral 3 file transcription model. Public preview.", false, MistralFile, true),
        C("mistral", "voxtral-mini-transcribe-3-0", "Voxtral Mini Transcribe 3", "Efficient Voxtral 3 file transcription at a lower cost. Public preview.", false, MistralFile, true),
        C("mistral", "voxtral-mini-transcribe-realtime-3-0", "Voxtral Mini Transcribe Realtime 3", "Live Voxtral 3 transcription. Uses Mini Transcribe 3 for files. Public preview.", true, MistralRt, true),
        C("gemini", "gemini-3.5-transcribe", "Gemini 3.5 Transcribe", "Google's dedicated Verbatim transcription model with real-time support", true, GeminiCodes, true),
        C("soniox", "stt-async-v6", "Soniox V6", "Soniox transcription model v6 with improved dictation accuracy, multilingual recognition, and context handling", true, SonioxCodes, true),
        C("speechmatics", "speechmatics-enhanced", "Speechmatics", "Speechmatics enhanced accuracy transcription with real-time streaming and 50+ language support", true, SpeechmaticsCodes, true),
        C("assemblyai", "universal-3-6-pro", "Universal-3.6 Pro", "Flagship realtime transcription across 32 languages. Uses Universal-3.5 Pro or Universal-2 for file transcription.", true, AaiU36, true),
        C("assemblyai", "universal-3-5-pro", "Universal-3.5 Pro", "Highest-accuracy multilingual transcription with realtime support.", true, AaiU35, true),
        C("assemblyai", "universal-2", "Universal-2", "Balanced multilingual transcription with 90+ language support.", false, AaiU2, true),
        C("xai", "grok-voice-transcribe-2.0", "Grok Voice Transcribe 2.0", "xAI's Grok Voice Transcribe 2.0 model with real-time streaming and batch transcription", true, XaiCodes, true),
        C("cartesia", "ink-2", "Ink 2", "Cartesia's fastest streaming speech to text model. English only (streams over WebSocket).", true, new[] { "en" }, false),
    };

    // ---------------- OpenRouter (dynamic) ----------------
    public static List<OpenRouterEntry> OpenRouterCatalog() => JsonStore.Load<OpenRouterFile>("openrouter_stt_models").Models;
    public static void SaveOpenRouterCatalog(List<OpenRouterEntry> l) => JsonStore.Save("openrouter_stt_models", new OpenRouterFile { Models = l });

    static IEnumerable<ModelInfo> OpenRouterModels() => OpenRouterCatalog().Select(m => new ModelInfo
    {
        Id = "OpenRouter:" + m.Id, Name = m.Id, Display = string.IsNullOrEmpty(m.Name) ? m.Id : m.Name,
        Description = "OpenRouter speech-to-text model", Kind = ModelKind.Cloud, ProviderId = "openrouter", ProviderName = "OpenRouter",
        Languages = new Dictionary<string, string> { ["auto"] = "Auto-detect" },
    });

    // ---------------- custom ----------------
    public static List<CustomCloudModel> CustomModels() => JsonStore.Load<CustomModelsFile>("custom_stt_models").Models;
    public static void SaveCustomModels(List<CustomCloudModel> l) => JsonStore.Save("custom_stt_models", new CustomModelsFile { Models = l });

    public static void UpsertCustom(CustomCloudModel m)
    {
        var l = CustomModels();
        var i = l.FindIndex(x => x.Id == m.Id);
        if (i >= 0) l[i] = m; else l.Add(m);
        SaveCustomModels(l);
    }

    public static void RemoveCustom(Guid id) => SaveCustomModels(CustomModels().Where(x => x.Id != id).ToList());

    static ModelInfo ToInfo(CustomCloudModel m) => new()
    {
        Id = m.SelectionKey, Name = m.ModelName, Display = m.DisplayName, Description = m.ApiEndpoint, Kind = ModelKind.Custom,
        ProviderId = "custom", ProviderName = "Custom",
        Languages = m.IsMultilingual ? Langs(WhisperCodes, true) : new Dictionary<string, string> { ["en"] = "English" },
    };

    public static CustomCloudModel? FindCustom(string id) => CustomModels().FirstOrDefault(x => x.SelectionKey == id);

    // ---------------- queries ----------------
    public static List<ModelInfo> CloudModels() => BuiltInCloud().Concat(OpenRouterModels()).ToList();

    public static List<ModelInfo> All() => LocalModels().Concat(CloudModels()).Concat(CustomModels().Select(ToInfo)).ToList();

    public static ModelInfo? Find(string id)
    {
        var all = All();
        return all.FirstOrDefault(m => m.Id == id) ?? all.FirstOrDefault(m => m.Name == id && m.ProviderId != "openrouter");
    }

    /// <summary>Picks a language valid for the model: requested, its base code, a regional variant, or null (= provider auto).</summary>
    public static string? ResolveLanguage(ModelInfo m, string? requested)
    {
        if (string.IsNullOrEmpty(requested) || requested == "auto") return null;
        if (m.Languages.ContainsKey(requested)) return requested;
        var b = ModelInfo.BaseCode(requested);
        if (m.Languages.ContainsKey(b)) return b;
        return m.Languages.Keys.FirstOrDefault(k => ModelInfo.BaseCode(k) == b);
    }
}
