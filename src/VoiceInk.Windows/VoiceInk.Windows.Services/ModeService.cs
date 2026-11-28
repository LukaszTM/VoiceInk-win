using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class ModeService
{
	private const string StoreName = "modes";

	private static readonly object Gate = new object();

	private static ModeStoreData _data = Load();

	private static AppSettings? _lastSettings;

	private static readonly char[] Punct = new char[6] { ',', '.', '!', '?', ';', ':' };

	public static IReadOnlyList<Mode> Modes
	{
		get
		{
			lock (Gate)
			{
				return _data.Modes.ToList();
			}
		}
	}

	public static Mode? Active
	{
		get
		{
			lock (Gate)
			{
				return _data.Modes.FirstOrDefault(delegate(Mode x)
				{
					Guid id = x.Id;
					Guid? activeId = _data.ActiveId;
					return id == activeId && x.Enabled;
				}) ?? _data.Modes.FirstOrDefault((Mode x) => x.IsDefault && x.Enabled) ?? _data.Modes.FirstOrDefault((Mode x) => x.Enabled);
			}
		}
	}

	public static event Action? Changed;

	private static ModeStoreData Load()
	{
		ModeStoreData modeStoreData = JsonStore.Load<ModeStoreData>("modes");
		if (!modeStoreData.Seeded && modeStoreData.Modes.Count == 0)
		{
			(string, Guid, string)[] kinds = StarterModes.Kinds;
			for (int i = 0; i < kinds.Length; i++)
			{
				(string, Guid, string) tuple = kinds[i];
				modeStoreData.Modes.Add(StarterModes.Create(tuple.Item1));
			}
			modeStoreData.Seeded = true;
			modeStoreData.ActiveId = modeStoreData.Modes.First((Mode m) => m.IsDefault).Id;
			try
			{
				JsonStore.Save("modes", modeStoreData);
			}
			catch
			{
			}
		}
		return modeStoreData;
	}

	public static void Save()
	{
		lock (Gate)
		{
			try
			{
				JsonStore.Save("modes", _data);
			}
			catch
			{
			}
		}
		ModeService.Changed?.Invoke();
	}

	public static void Add(Mode m)
	{
		lock (Gate)
		{
			_data.Modes.Add(m);
		}
		Save();
	}

	public static Mode Duplicate(Mode m)
	{
		Mode mode = m.Clone();
		mode.Id = Guid.NewGuid();
		mode.IsDefault = false;
		mode.Name = UniqueName(m.Name + " copy");
		lock (Gate)
		{
			int num = _data.Modes.IndexOf(m);
			_data.Modes.Insert((num < 0) ? _data.Modes.Count : (num + 1), mode);
		}
		Save();
		return mode;
	}

	public static void Remove(Mode m)
	{
		lock (Gate)
		{
			_data.Modes.Remove(m);
			if (_data.ActiveId == m.Id)
			{
				_data.ActiveId = null;
			}
		}
		Save();
	}

	public static void Move(Mode m, int delta)
	{
		lock (Gate)
		{
			int num = _data.Modes.IndexOf(m);
			int num2 = num + delta;
			if (num < 0 || num2 < 0 || num2 >= _data.Modes.Count)
			{
				return;
			}
			_data.Modes.RemoveAt(num);
			_data.Modes.Insert(num2, m);
		}
		Save();
	}

	public static void SetDefault(Mode m)
	{
		lock (Gate)
		{
			foreach (Mode mode in _data.Modes)
			{
				mode.IsDefault = mode.Id == m.Id;
			}
		}
		Save();
	}

	public static string UniqueName(string baseName)
	{
		lock (Gate)
		{
			string i = baseName;
			int num = 2;
			while (_data.Modes.Any((Mode x) => string.Equals(x.Name, i, StringComparison.OrdinalIgnoreCase)))
			{
				i = baseName + " " + num++;
			}
			return i;
		}
	}

	public static void SwitchTo(int index)
	{
		lock (Gate)
		{
			if (index < 0 || index >= _data.Modes.Count)
			{
				return;
			}
			_data.ActiveId = _data.Modes[index].Id;
		}
		Save();
	}

	public static void SwitchTo(Mode m)
	{
		lock (Gate)
		{
			_data.ActiveId = m.Id;
		}
		Save();
	}

	public static string CleanUrl(string url)
	{
		string input = (url ?? "").Trim().ToLowerInvariant();
		input = Regex.Replace(input, "^[a-z][a-z0-9+.-]*://", "");
		if (input.StartsWith("www."))
		{
			string text = input;
			input = text.Substring(4, text.Length - 4);
		}
		return input.TrimEnd('/');
	}

	private static bool UrlMatches(string pattern, string cleanedUrl)
	{
		string text = CleanUrl(pattern);
		if (text.Length == 0 || cleanedUrl.Length == 0)
		{
			return false;
		}
		if (cleanedUrl == text)
		{
			return true;
		}
		if (cleanedUrl.StartsWith(text) && "/?#:".IndexOf(cleanedUrl[text.Length]) >= 0)
		{
			return true;
		}
		if (!text.Contains('/'))
		{
			string text2 = cleanedUrl.Split('/', '?', '#')[0].Split(':')[0];
			if (text2 == text || text2.EndsWith("." + text))
			{
				return true;
			}
		}
		return false;
	}

	private static bool AppMatches(AppTrigger a, WindowInfo win)
	{
		if (!string.IsNullOrEmpty(a.Process))
		{
			return AppTrigger.NormProc(a.Process) == AppTrigger.NormProc(win.ProcessName);
		}
		if (!string.IsNullOrEmpty(a.ExePath))
		{
			return string.Equals(a.ExePath, win.ExePath, StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	public static ResolvedConfig Resolve(AppSettings s, WindowInfo win)
	{
		WindowInfo win2 = win;
		_lastSettings = s;
		try
		{
			Mode mode = null;
			List<Mode> list;
			lock (Gate)
			{
				list = _data.Modes.Where((Mode m) => m.Enabled).ToList();
			}
			if (!string.IsNullOrEmpty(win2.Url))
			{
				string cleanedUrl = CleanUrl(win2.Url);
				int num = 0;
				foreach (Mode item in list)
				{
					foreach (string url in item.Urls)
					{
						if (UrlMatches(url, cleanedUrl) && CleanUrl(url).Length > num)
						{
							num = CleanUrl(url).Length;
							mode = item;
						}
					}
				}
			}
			if (mode == null)
			{
				mode = list.FirstOrDefault((Mode m) => m.Apps.Any((AppTrigger a) => AppMatches(a, win2)));
			}
			if (mode == null)
			{
				mode = Active;
			}
			return Build(s, mode);
		}
		catch
		{
			return Build(s, null);
		}
	}

	private static ResolvedConfig Build(AppSettings s, Mode? m)
	{
		ResolvedConfig resolvedConfig = new ResolvedConfig();
		Apply(resolvedConfig, s, m);
		return resolvedConfig;
	}

	private static void Apply(ResolvedConfig cfg, AppSettings s, Mode? m)
	{
		cfg.ModeId = m?.Id;
		cfg.ModeName = m?.Name ?? "Default";
		cfg.ModelId = ((!string.IsNullOrWhiteSpace(m?.ModelId)) ? m.ModelId : s.ModelName);
		cfg.Language = ((!string.IsNullOrWhiteSpace(m?.Language)) ? m.Language : s.Language);
		cfg.EnhanceEnabled = m?.EnhanceEnabled ?? s.EnhanceEnabled;
		cfg.PromptId = m?.PromptId ?? s.ActivePromptId;
		cfg.AiProviderId = m?.AiProviderId ?? "";
		cfg.AiModel = ((!string.IsNullOrWhiteSpace(m?.AiModel)) ? m.AiModel : s.ApiModel);
		cfg.UseClipboardContext = m?.UseClipboardContext ?? false;
		cfg.UseSelectedTextContext = m?.UseSelectedTextContext ?? false;
		cfg.UseScreenContext = m?.UseScreenContext ?? false;
		cfg.AutoSend = m?.AutoSend ?? AutoSendKey.None;
		cfg.IsAssistant = m?.IsAssistant ?? false;
		cfg.PasteMethod = m?.PasteMethod ?? "clipboard";
	}

	public static string ApplyTriggerWords(string text, ResolvedConfig cfg)
	{
		try
		{
			(Mode, string)? tuple = DetectTrigger(text, Modes.Where((Mode m) => m.Enabled).ToList());
			if (!tuple.HasValue)
			{
				return text;
			}
			AppSettings s = _lastSettings ?? App.Instance.Settings;
			string modelId = cfg.ModelId;
			string language = cfg.Language;
			Apply(cfg, s, tuple.Value.Item1);
			cfg.ModelId = modelId;
			cfg.Language = language;
			return tuple.Value.Item2;
		}
		catch
		{
			return text;
		}
	}

	public static (Mode Mode, string Text)? DetectTrigger(string text, IList<Mode> modes)
	{
		List<(Mode, string, int, int)> list = new List<(Mode, string, int, int)>();
		for (int i = 0; i < modes.Count; i++)
		{
			for (int j = 0; j < modes[i].TriggerWords.Count; j++)
			{
				string text2 = modes[i].TriggerWords[j].Trim();
				if (text2.Length > 0)
				{
					list.Add((modes[i], text2, i, j));
				}
			}
		}
		foreach (var item in from c in list
			orderby c.Item2.Length descending, c.Item3, c.Item4
			select c)
		{
			string text3 = DetectAndStrip(text, item.Item2);
			if (text3 != null)
			{
				return (item.Item1, text3);
			}
		}
		return null;
	}

	private static string? DetectAndStrip(string text, string w)
	{
		string text2 = StripTrailing(text, w);
		if (text2 != null)
		{
			return StripLeading(text2, w) ?? text2;
		}
		text2 = StripLeading(text, w);
		if (text2 != null)
		{
			return StripTrailing(text2, w) ?? text2;
		}
		return null;
	}

	private static string Cap(string s)
	{
		if (s.Length != 0)
		{
			char reference = char.ToUpperInvariant(s[0]);
			return string.Concat(new ReadOnlySpan<char>(ref reference), s.Substring(1, s.Length - 1));
		}
		return s;
	}

	private static string? StripLeading(string text, string w)
	{
		string text2 = text.Trim();
		if (!text2.StartsWith(w, StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		if (text2.Length > w.Length && char.IsLetterOrDigit(text2[w.Length]))
		{
			return null;
		}
		if (text2.Length == w.Length)
		{
			return "";
		}
		string text3 = text2;
		int length = w.Length;
		return Cap(text3.Substring(length, text3.Length - length).TrimStart(Punct.Concat(new char[4] { ' ', '\t', '\r', '\n' }).ToArray()).Trim());
	}

	private static string? StripTrailing(string text, string w)
	{
		string text2 = text.Trim().TrimEnd(Punct);
		if (!text2.EndsWith(w, StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		int num = text2.Length - w.Length;
		if (num > 0 && char.IsLetterOrDigit(text2[num - 1]))
		{
			return null;
		}
		return Cap(text2.Substring(0, num).TrimEnd(Punct.Concat(new char[4] { ' ', '\t', '\r', '\n' }).ToArray()).Trim());
	}
}
