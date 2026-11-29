using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class ModelCatalog
{
	private static readonly Dictionary<string, string> LangNames = new Dictionary<string, string>(StringComparer.Ordinal)
	{
		["auto"] = "Auto-detect",
		["af"] = "Afrikaans",
		["sq"] = "Albanian",
		["am"] = "Amharic",
		["ar"] = "Arabic",
		["hy"] = "Armenian",
		["as"] = "Assamese",
		["az"] = "Azerbaijani",
		["ba"] = "Bashkir",
		["eu"] = "Basque",
		["be"] = "Belarusian",
		["bn"] = "Bengali",
		["bs"] = "Bosnian",
		["br"] = "Breton",
		["bg"] = "Bulgarian",
		["my"] = "Burmese",
		["yue"] = "Cantonese",
		["ca"] = "Catalan",
		["ceb"] = "Cebuano",
		["zh"] = "Chinese",
		["hr"] = "Croatian",
		["cs"] = "Czech",
		["da"] = "Danish",
		["nl"] = "Dutch",
		["en"] = "English",
		["et"] = "Estonian",
		["fo"] = "Faroese",
		["fa"] = "Persian",
		["fil"] = "Filipino",
		["fi"] = "Finnish",
		["fr"] = "French",
		["gl"] = "Galician",
		["ka"] = "Georgian",
		["de"] = "German",
		["el"] = "Greek",
		["gu"] = "Gujarati",
		["ht"] = "Haitian Creole",
		["ha"] = "Hausa",
		["haw"] = "Hawaiian",
		["he"] = "Hebrew",
		["hi"] = "Hindi",
		["hu"] = "Hungarian",
		["is"] = "Icelandic",
		["ig"] = "Igbo",
		["id"] = "Indonesian",
		["ga"] = "Irish",
		["it"] = "Italian",
		["ja"] = "Japanese",
		["jw"] = "Javanese",
		["jv"] = "Javanese",
		["kn"] = "Kannada",
		["kk"] = "Kazakh",
		["km"] = "Khmer",
		["ko"] = "Korean",
		["ku"] = "Kurdish",
		["ky"] = "Kyrgyz",
		["lo"] = "Lao",
		["la"] = "Latin",
		["lv"] = "Latvian",
		["ln"] = "Lingala",
		["lt"] = "Lithuanian",
		["lb"] = "Luxembourgish",
		["mk"] = "Macedonian",
		["mg"] = "Malagasy",
		["ms"] = "Malay",
		["ml"] = "Malayalam",
		["mt"] = "Maltese",
		["mi"] = "Maori",
		["mr"] = "Marathi",
		["mn"] = "Mongolian",
		["ne"] = "Nepali",
		["no"] = "Norwegian",
		["nb"] = "Norwegian Bokmal",
		["nn"] = "Nynorsk",
		["oc"] = "Occitan",
		["or"] = "Odia",
		["ps"] = "Pashto",
		["pl"] = "Polish",
		["pt"] = "Portuguese",
		["pa"] = "Punjabi",
		["ro"] = "Romanian",
		["ru"] = "Russian",
		["sa"] = "Sanskrit",
		["sr"] = "Serbian",
		["sn"] = "Shona",
		["sd"] = "Sindhi",
		["si"] = "Sinhala",
		["sk"] = "Slovak",
		["sl"] = "Slovenian",
		["so"] = "Somali",
		["es"] = "Spanish",
		["su"] = "Sundanese",
		["sw"] = "Swahili",
		["sv"] = "Swedish",
		["tl"] = "Tagalog",
		["tg"] = "Tajik",
		["ta"] = "Tamil",
		["tt"] = "Tatar",
		["te"] = "Telugu",
		["th"] = "Thai",
		["bo"] = "Tibetan",
		["tr"] = "Turkish",
		["tk"] = "Turkmen",
		["uk"] = "Ukrainian",
		["ur"] = "Urdu",
		["uz"] = "Uzbek",
		["vi"] = "Vietnamese",
		["cy"] = "Welsh",
		["wo"] = "Wolof",
		["xh"] = "Xhosa",
		["yi"] = "Yiddish",
		["yo"] = "Yoruba",
		["zu"] = "Zulu",
		["rup"] = "Aromanian",
		["kea"] = "Kabuverdianu"
	};

	private static readonly string[] WhisperCodes = S("af am ar as az ba be bg bn bo br bs ca cs cy da de el en es et eu fa fi fo fr gl gu ha haw he hi hr ht hu hy id is it ja jw ka kk km kn ko la lb ln lo lt lv mg mi mk ml mn mr ms mt my ne nl nn no oc pa pl ps pt ro ru sa sd si sk sl sn so sq sr su sv sw ta te tg th tk tl tr tt uk ur uz vi yi yo yue zh");

	private static readonly string[] AaiU36 = S("af ar yue ca da nl en et fi fr gl de he hi it ja ko zh mr no nn fa pt ro ru es sv tr ur vi xh zu");

	private static readonly string[] AaiU35 = S("en es fr de it pt ar da nl he hi ja zh vi fi no sv tr ca");

	private static readonly string[] AaiU2 = S("en es fr de it pt nl hi ja zh fi ko pl ru tr uk vi af sq am ar hy as az ba eu be bn bs br bg my ca hr cs da et fo gl ka el gu ht ha haw he hu is id jw kn kk km lo la lv ln lt lb mk mg ms ml mt mi mr mn ne no nn oc pa ps fa ro sa sr sn sd si sk sl so su sw sv tl tg ta tt te th bo tk ur uz cy yi yo");

	private static readonly string[] Nova3 = S("af af-ZA ar ar-AE ar-SA ar-QA ar-KW ar-SY ar-LB ar-PS ar-JO ar-EG ar-SD ar-TD ar-MA ar-DZ ar-TN ar-IQ ar-IR hy be bn bs bg ca zh-HK zh zh-CN zh-Hans zh-TW zh-Hant hr cs da da-DK nl en en-US en-AU en-GB en-IN en-NZ et fi nl-BE fr fr-CA ka ka-GE de de-CH el gu gu-IN he hi hu id it ja kn ko ko-KR lv lt mk ms mr ne no fa pl pt pt-BR pt-PT pa pa-IN ro ru sr sk sl es es-419 sv sv-SE tl ta te th th-TH tr uk ur vi");

	private static readonly string[] Nova3Med = S("en en-US en-AU en-CA en-GB en-IE en-IN en-NZ");

	private static readonly string[] Eleven = S("af am ar as az be bg bn bs ca cs cy da de el en es et eu fa fi fil fr ga gl gu ha he hi hr hu hy id ig is it ja jw ka kk km kn ko ku ky lb ln lo lt lv mi mk ml mn mr ms mt my ne nl no or pa pl ps pt ro ru sd sk sl sn so sr sv sw ta tg te th tr uk ur uz vi wo xh yo yue zh zu");

	private static readonly string[] GeminiCodes = S("af-ZA am-ET ar-EG as-IN az-AZ be-BY bg-BG bn-BD bn-IN bs-BA ca-ES ceb cs-CZ da-DK de-DE el-GR en-GB en-IN en-US es-419 es-US et-EE fa-IR fil-PH fi-FI fr-FR gl-ES gu-IN ha-NG he-IL hi-IN hr-HR hu-HU hy-AM id-ID is-IS it-IT ja-JP jv-ID ka-GE kea-CV kk-KZ km-KH kn-IN ko-KR ky-KG ln-CD lt-LT lv-LV mk-MK ml-IN mn-MN mr-IN ms-MY mt-MT my-MM nb-NO ne-NP nl-NL or-IN pa-IN pl-PL pt-BR pt-PT ro-RO ru-RU sk-SK sl-SI sr-RS sv-SE sw-KE te-IN tg-TJ th-TH tr-TR uk-UA uz-UZ vi-VN");

	private static readonly string[] MistralFile = S("ar bn bg ca zh hr cs da nl en et fi fr de el gu hi hu is id ga it ja kn ko lv lt mk ms ml mt mr no fa pl pt ro ru sk sl es sv tl te th tr uk vi");

	private static readonly string[] MistralRt = S("ar bn bg ca zh cs nl en et fi fr de el gu hi id it ja kn ko lv mk ms ml mr no fa pl pt ro ru sk es tl te tr");

	private static readonly string[] SonioxCodes = S("af sq ar az eu be bn bs bg ca zh hr cs da nl en et fi fr gl de el gu he hi hu id it ja kn kk ko lv lt mk ms ml mr no fa pl pt pa ro ru sr sk sl es sw sv tl ta te th tr uk ur vi cy");

	private static readonly string[] SpeechmaticsCodes = S("ar ba eu be bn bg yue ca hr cs da nl en et fi fr gl de el he hi hu id it ja ko lv lt ms mt mr mn no fa pl pt ro ru sk sl es sw sv tl ta th tr uk ur vi cy zh");

	private static readonly string[] XaiCodes = S("ar cs da nl en fil fr de hi id it ja ko mk ms fa pl pt ro ru es sv th tr vi");

	public static readonly CloudProviderInfo[] Providers = new CloudProviderInfo[11]
	{
		new CloudProviderInfo
		{
			Id = "groq",
			Name = "Groq",
			KeyUrl = "https://console.groq.com/keys"
		},
		new CloudProviderInfo
		{
			Id = "elevenlabs",
			Name = "ElevenLabs",
			KeyUrl = "https://elevenlabs.io/app/settings/api-keys"
		},
		new CloudProviderInfo
		{
			Id = "deepgram",
			Name = "Deepgram",
			KeyUrl = "https://console.deepgram.com/"
		},
		new CloudProviderInfo
		{
			Id = "mistral",
			Name = "Mistral",
			KeyUrl = "https://console.mistral.ai/api-keys"
		},
		new CloudProviderInfo
		{
			Id = "gemini",
			Name = "Gemini",
			KeyUrl = "https://aistudio.google.com/apikey"
		},
		new CloudProviderInfo
		{
			Id = "soniox",
			Name = "Soniox",
			KeyUrl = "https://console.soniox.com/"
		},
		new CloudProviderInfo
		{
			Id = "speechmatics",
			Name = "Speechmatics",
			KeyUrl = "https://portal.speechmatics.com/"
		},
		new CloudProviderInfo
		{
			Id = "assemblyai",
			Name = "AssemblyAI",
			KeyUrl = "https://www.assemblyai.com/dashboard"
		},
		new CloudProviderInfo
		{
			Id = "xai",
			Name = "xAI",
			KeyUrl = "https://console.x.ai/"
		},
		new CloudProviderInfo
		{
			Id = "cartesia",
			Name = "Cartesia",
			KeyUrl = "https://play.cartesia.ai/keys",
			StreamingOnly = true
		},
		new CloudProviderInfo
		{
			Id = "openrouter",
			Name = "OpenRouter",
			KeyUrl = "https://openrouter.ai/keys"
		}
	};

	private static readonly ModelInfo[] BuiltInLocal = new ModelInfo[11]
	{
		W("ggml-tiny", "Tiny", "75 MB", multi: true, "Tiny model, fastest, least accurate", 0.95, 0.6, 0.3),
		W("ggml-tiny.en", "Tiny (English)", "75 MB", multi: false, "Tiny model optimized for English, fastest, least accurate", 0.95, 0.65, 0.3),
		W("ggml-base", "Base", "142 MB", multi: true, "Base model, good balance between speed and accuracy, supports multiple languages", 0.85, 0.72, 0.5),
		W("ggml-base.en", "Base (English)", "142 MB", multi: false, "Base model optimized for English, good balance between speed and accuracy", 0.85, 0.75, 0.5),
		W("ggml-base-q5_1", "Base (Quantized)", "60 MB", multi: true, "Quantized Base model, lightest on memory, good for older laptops", 0.88, 0.7, 0.35),
		W("ggml-small", "Small", "488 MB", multi: true, "Small model, clearly more accurate than Base and still usable without a GPU", 0.78, 0.84, 1.0),
		W("ggml-small-q5_1", "Small (Quantized)", "190 MB", multi: true, "Quantized Small model, best accuracy for low-end computers", 0.8, 0.82, 0.6),
		W("ggml-large-v2", "Large v2", "2.9 GB", multi: true, "Large model v2, slower than Medium but more accurate", 0.3, 0.95, 3.8),
		W("ggml-large-v3", "Large v3", "2.9 GB", multi: true, "Large model v3, very slow but most accurate", 0.3, 0.95, 3.9),
		W("ggml-large-v3-turbo", "Large v3 Turbo", "1.5 GB", multi: true, "Large model v3 Turbo, faster than v3 with similar accuracy", 0.75, 0.94, 1.8),
		W("ggml-large-v3-turbo-q5_0", "Large v3 Turbo (Quantized)", "547 MB", multi: true, "Quantized version of Large v3 Turbo, faster with slightly lower accuracy", 0.75, 0.94, 1.0)
	};

	public static IReadOnlyList<ModelInfo> BuiltInLocalModels => BuiltInLocal;

	public static string LanguageName(string code)
	{
		if (LangNames.TryGetValue(code, out string value))
		{
			return value;
		}
		string text = ModelInfo.BaseCode(code);
		if (text.Length < code.Length && LangNames.TryGetValue(text, out string value2))
		{
			string text2 = value2;
			int num = text.Length + 1;
			return text2 + " (" + code.Substring(num, code.Length - num) + ")";
		}
		return code;
	}

	private static Dictionary<string, string> Langs(IEnumerable<string> codes, bool auto)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		if (auto)
		{
			dictionary["auto"] = "Auto-detect";
		}
		foreach (string code in codes)
		{
			dictionary[code] = LanguageName(code);
		}
		return dictionary;
	}

	private static string[] S(string s)
	{
		return s.Split(new char[4] { ' ', ',', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
	}

	public static CloudProviderInfo? Provider(string id)
	{
		string id2 = id;
		return Providers.FirstOrDefault((CloudProviderInfo p) => p.Id == id2);
	}

	private static ModelInfo W(string name, string disp, string size, bool multi, string desc, double speed, double acc, double ram)
	{
		return new ModelInfo
		{
			Id = name,
			Name = name,
			Display = disp,
			Description = desc,
			Size = size,
			Speed = speed,
			Accuracy = acc,
			Ram = ram,
			Kind = ModelKind.Local,
			ProviderId = "whisper",
			ProviderName = "Whisper (local)",
			Languages = (multi ? ((IReadOnlyDictionary<string, string>)Langs(WhisperCodes, auto: true)) : ((IReadOnlyDictionary<string, string>)new Dictionary<string, string> { ["en"] = "English" }))
		};
	}

	public static List<ModelInfo> LocalModels()
	{
		List<ModelInfo> list = BuiltInLocal.ToList();
		try
		{
			if (Directory.Exists(ModelManager.Dir))
			{
				string[] files = Directory.GetFiles(ModelManager.Dir, "*.bin");
				foreach (string text in files)
				{
					string i = Path.GetFileNameWithoutExtension(text);
					if (!BuiltInLocal.Any((ModelInfo m) => m.Id == i))
					{
						double num = (double)new FileInfo(text).Length / 1048576.0;
						list.Add(new ModelInfo
						{
							Id = i,
							Name = i,
							Display = i,
							Description = "Imported custom ggml model",
							Imported = true,
							Size = ((num >= 1024.0) ? $"{num / 1024.0:0.0} GB" : $"{num:0} MB"),
							Kind = ModelKind.Local,
							ProviderId = "whisper",
							ProviderName = "Whisper (local)",
							Languages = (i.EndsWith(".en") ? ((IReadOnlyDictionary<string, string>)new Dictionary<string, string> { ["en"] = "English" }) : ((IReadOnlyDictionary<string, string>)Langs(WhisperCodes, auto: true)))
						});
					}
				}
			}
		}
		catch
		{
		}
		return list;
	}

	private static ModelInfo C(string prov, string name, string disp, string desc, bool stream, IEnumerable<string> codes, bool auto)
	{
		return new ModelInfo
		{
			Id = name,
			Name = name,
			Display = disp,
			Description = desc,
			Kind = ModelKind.Cloud,
			ProviderId = prov,
			ProviderName = (Provider(prov)?.Name ?? prov),
			SupportsStreaming = stream,
			Languages = Langs(codes, auto)
		};
	}

	private static List<ModelInfo> BuiltInCloud()
	{
		List<ModelInfo> list = new List<ModelInfo>();
		list.Add(C("groq", "whisper-large-v3-turbo", "Whisper Large v3 Turbo", "Whisper Large v3 Turbo model with Groq's lightning-speed inference", stream: false, WhisperCodes, auto: true));
		list.Add(C("elevenlabs", "scribe_v3", "Scribe V3", "ElevenLabs' Scribe V3 for recorded audio and Scribe V3 Live for real-time dictation", stream: true, Eleven, auto: true));
		list.Add(C("elevenlabs", "scribe_v2", "Scribe V2", "ElevenLabs' Scribe V2 for recorded audio and real-time dictation", stream: true, Eleven, auto: true));
		list.Add(C("elevenlabs", "scribe_v2_medical", "Scribe V2 Medical", "Optimized for clinical audio and medical terminology in 90+ languages. Transcribes after recording stops.", stream: false, Eleven, auto: true));
		list.Add(C("deepgram", "nova-3", "Nova 3", "Deepgram's latest Nova 3 model for fast, accurate transcription", stream: true, Nova3, auto: true));
		list.Add(C("deepgram", "nova-3-medical", "Nova 3 Medical", "Specialized medical transcription model optimized for clinical environments", stream: true, Nova3Med, auto: false));
		list.Add(C("mistral", "voxtral-small-transcribe-3-0", "Voxtral Small Transcribe 3", "Mistral's highest-accuracy Voxtral 3 file transcription model. Public preview.", stream: false, MistralFile, auto: true));
		list.Add(C("mistral", "voxtral-mini-transcribe-3-0", "Voxtral Mini Transcribe 3", "Efficient Voxtral 3 file transcription at a lower cost. Public preview.", stream: false, MistralFile, auto: true));
		list.Add(C("mistral", "voxtral-mini-transcribe-realtime-3-0", "Voxtral Mini Transcribe Realtime 3", "Live Voxtral 3 transcription. Uses Mini Transcribe 3 for files. Public preview.", stream: true, MistralRt, auto: true));
		list.Add(C("gemini", "gemini-3.5-transcribe", "Gemini 3.5 Transcribe", "Google's dedicated Verbatim transcription model with real-time support", stream: true, GeminiCodes, auto: true));
		list.Add(C("soniox", "stt-async-v6", "Soniox V6", "Soniox transcription model v6 with improved dictation accuracy, multilingual recognition, and context handling", stream: true, SonioxCodes, auto: true));
		list.Add(C("speechmatics", "speechmatics-enhanced", "Speechmatics", "Speechmatics enhanced accuracy transcription with real-time streaming and 50+ language support", stream: true, SpeechmaticsCodes, auto: true));
		list.Add(C("assemblyai", "universal-3-6-pro", "Universal-3.6 Pro", "Flagship realtime transcription across 32 languages. Uses Universal-3.5 Pro or Universal-2 for file transcription.", stream: true, AaiU36, auto: true));
		list.Add(C("assemblyai", "universal-3-5-pro", "Universal-3.5 Pro", "Highest-accuracy multilingual transcription with realtime support.", stream: true, AaiU35, auto: true));
		list.Add(C("assemblyai", "universal-2", "Universal-2", "Balanced multilingual transcription with 90+ language support.", stream: false, AaiU2, auto: true));
		list.Add(C("xai", "grok-voice-transcribe-2.0", "Grok Voice Transcribe 2.0", "xAI's Grok Voice Transcribe 2.0 model with real-time streaming and batch transcription", stream: true, XaiCodes, auto: true));
		list.Add(C("cartesia", "ink-2", "Ink 2", "Cartesia's fastest streaming speech to text model. English only (streams over WebSocket).", stream: true, new string[1] { "en" }, auto: false));
		return list;
	}

	public static List<OpenRouterEntry> OpenRouterCatalog()
	{
		return JsonStore.Load<OpenRouterFile>("openrouter_stt_models").Models;
	}

	public static void SaveOpenRouterCatalog(List<OpenRouterEntry> l)
	{
		JsonStore.Save("openrouter_stt_models", new OpenRouterFile
		{
			Models = l
		});
	}

	private static IEnumerable<ModelInfo> OpenRouterModels()
	{
		return from m in OpenRouterCatalog()
			select new ModelInfo
			{
				Id = "OpenRouter:" + m.Id,
				Name = m.Id,
				Display = (string.IsNullOrEmpty(m.Name) ? m.Id : m.Name),
				Description = "OpenRouter speech-to-text model",
				Kind = ModelKind.Cloud,
				ProviderId = "openrouter",
				ProviderName = "OpenRouter",
				Languages = new Dictionary<string, string> { ["auto"] = "Auto-detect" }
			};
	}

	public static List<CustomCloudModel> CustomModels()
	{
		return JsonStore.Load<CustomModelsFile>("custom_stt_models").Models;
	}

	public static void SaveCustomModels(List<CustomCloudModel> l)
	{
		JsonStore.Save("custom_stt_models", new CustomModelsFile
		{
			Models = l
		});
	}

	public static void UpsertCustom(CustomCloudModel m)
	{
		CustomCloudModel i = m;
		List<CustomCloudModel> list = CustomModels();
		int num = list.FindIndex((CustomCloudModel x) => x.Id == i.Id);
		if (num >= 0)
		{
			list[num] = i;
		}
		else
		{
			list.Add(i);
		}
		SaveCustomModels(list);
	}

	public static void RemoveCustom(Guid id)
	{
		SaveCustomModels((from x in CustomModels()
			where x.Id != id
			select x).ToList());
	}

	private static ModelInfo ToInfo(CustomCloudModel m)
	{
		return new ModelInfo
		{
			Id = m.SelectionKey,
			Name = m.ModelName,
			Display = m.DisplayName,
			Description = m.ApiEndpoint,
			Kind = ModelKind.Custom,
			ProviderId = "custom",
			ProviderName = "Custom",
			Languages = (m.IsMultilingual ? ((IReadOnlyDictionary<string, string>)Langs(WhisperCodes, auto: true)) : ((IReadOnlyDictionary<string, string>)new Dictionary<string, string> { ["en"] = "English" }))
		};
	}

	public static CustomCloudModel? FindCustom(string id)
	{
		string id2 = id;
		return CustomModels().FirstOrDefault((CustomCloudModel x) => x.SelectionKey == id2);
	}

	public static List<ModelInfo> CloudModels()
	{
		return BuiltInCloud().Concat(OpenRouterModels()).ToList();
	}

	public static List<ModelInfo> All()
	{
		return LocalModels().Concat(CloudModels()).Concat(CustomModels().Select(ToInfo)).ToList();
	}

	public static ModelInfo? Find(string id)
	{
		string id2 = id;
		List<ModelInfo> source = All();
		return source.FirstOrDefault((ModelInfo m) => m.Id == id2) ?? source.FirstOrDefault((ModelInfo m) => m.Name == id2 && m.ProviderId != "openrouter");
	}

	public static string? ResolveLanguage(ModelInfo m, string? requested)
	{
		if (string.IsNullOrEmpty(requested) || requested == "auto")
		{
			return null;
		}
		if (m.Languages.ContainsKey(requested))
		{
			return requested;
		}
		string b = ModelInfo.BaseCode(requested);
		if (m.Languages.ContainsKey(b))
		{
			return b;
		}
		return m.Languages.Keys.FirstOrDefault((string k) => ModelInfo.BaseCode(k) == b);
	}
}
