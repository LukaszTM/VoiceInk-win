using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

/// <summary>Modes: persistence, per-app/URL resolution, spoken trigger words.</summary>
public static class ModeService
{
    const string StoreName = "modes";
    static readonly object Gate = new();
    static ModeStoreData _data = Load();
    static AppSettings? _lastSettings;

    /// <summary>Raised (possibly on any thread) after the mode list or the active mode changed.</summary>
    public static event Action? Changed;

    public static IReadOnlyList<Mode> Modes { get { lock (Gate) return _data.Modes.ToList(); } }

    /// <summary>The manually selected mode (falls back to the default mode); null when no modes exist.</summary>
    public static Mode? Active
    {
        get
        {
            lock (Gate)
            {
                var m = _data.Modes.FirstOrDefault(x => x.Id == _data.ActiveId && x.Enabled);
                return m ?? _data.Modes.FirstOrDefault(x => x.IsDefault && x.Enabled) ?? _data.Modes.FirstOrDefault(x => x.Enabled);
            }
        }
    }

    static ModeStoreData Load()
    {
        var d = JsonStore.Load<ModeStoreData>(StoreName);
        if (!d.Seeded && d.Modes.Count == 0)
        {
            foreach (var k in StarterModes.Kinds) d.Modes.Add(StarterModes.Create(k.Kind));
            d.Seeded = true;
            d.ActiveId = d.Modes.First(m => m.IsDefault).Id;
            try { JsonStore.Save(StoreName, d); } catch { }
        }
        return d;
    }

    /// <summary>Persist after editing Mode objects in place, then notify listeners.</summary>
    public static void Save()
    {
        lock (Gate)
        {
            try { JsonStore.Save(StoreName, _data); } catch { }
        }
        Changed?.Invoke();
    }

    public static void Add(Mode m) { lock (Gate) _data.Modes.Add(m); Save(); }

    public static Mode Duplicate(Mode m)
    {
        var c = m.Clone();
        c.Id = Guid.NewGuid();
        c.IsDefault = false;
        c.Name = UniqueName(m.Name + " copy");
        lock (Gate) { int i = _data.Modes.IndexOf(m); _data.Modes.Insert(i < 0 ? _data.Modes.Count : i + 1, c); }
        Save();
        return c;
    }

    public static void Remove(Mode m)
    {
        lock (Gate)
        {
            _data.Modes.Remove(m);
            if (_data.ActiveId == m.Id) _data.ActiveId = null;
        }
        Save();
    }

    public static void Move(Mode m, int delta)
    {
        lock (Gate)
        {
            int i = _data.Modes.IndexOf(m), j = i + delta;
            if (i < 0 || j < 0 || j >= _data.Modes.Count) return;
            _data.Modes.RemoveAt(i);
            _data.Modes.Insert(j, m);
        }
        Save();
    }

    public static void SetDefault(Mode m)
    {
        lock (Gate) foreach (var x in _data.Modes) x.IsDefault = x.Id == m.Id;
        Save();
    }

    public static string UniqueName(string baseName)
    {
        lock (Gate)
        {
            var n = baseName; int i = 2;
            while (_data.Modes.Any(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase))) n = baseName + " " + i++;
            return n;
        }
    }

    public static void SwitchTo(int index)
    {
        lock (Gate)
        {
            if (index < 0 || index >= _data.Modes.Count) return;
            _data.ActiveId = _data.Modes[index].Id;
        }
        Save();
    }

    public static void SwitchTo(Mode m)
    {
        lock (Gate) _data.ActiveId = m.Id;
        Save();
    }

    // ---------------------------------------------------------------- resolution

    public static string CleanUrl(string url)
    {
        var u = (url ?? "").Trim().ToLowerInvariant();
        u = Regex.Replace(u, "^[a-z][a-z0-9+.-]*://", "");
        if (u.StartsWith("www.")) u = u[4..];
        return u.TrimEnd('/');
    }

    static bool UrlMatches(string pattern, string cleanedUrl)
    {
        var p = CleanUrl(pattern);
        if (p.Length == 0 || cleanedUrl.Length == 0) return false;
        if (cleanedUrl == p) return true;
        if (cleanedUrl.StartsWith(p) && "/?#:".IndexOf(cleanedUrl[p.Length]) >= 0) return true;
        if (!p.Contains('/'))
        {
            var host = cleanedUrl.Split('/', '?', '#')[0].Split(':')[0];
            if (host == p || host.EndsWith("." + p)) return true;
        }
        return false;
    }

    static bool AppMatches(AppTrigger a, WindowInfo win)
    {
        if (!string.IsNullOrEmpty(a.Process))
            return AppTrigger.NormProc(a.Process) == AppTrigger.NormProc(win.ProcessName);
        return !string.IsNullOrEmpty(a.ExePath) && string.Equals(a.ExePath, win.ExePath, StringComparison.OrdinalIgnoreCase);
    }

    public static ResolvedConfig Resolve(AppSettings s, WindowInfo win)
    {
        _lastSettings = s;
        try
        {
            Mode? chosen = null;
            List<Mode> modes;
            lock (Gate) modes = _data.Modes.Where(m => m.Enabled).ToList();

            if (!string.IsNullOrEmpty(win.Url))
            {
                var cu = CleanUrl(win.Url);
                int best = 0;
                foreach (var m in modes)
                    foreach (var p in m.Urls)
                        if (UrlMatches(p, cu) && CleanUrl(p).Length > best) { best = CleanUrl(p).Length; chosen = m; }
            }
            chosen ??= modes.FirstOrDefault(m => m.Apps.Any(a => AppMatches(a, win)));
            chosen ??= Active;
            return Build(s, chosen);
        }
        catch { return Build(s, null); }
    }

    static ResolvedConfig Build(AppSettings s, Mode? m)
    {
        var cfg = new ResolvedConfig();
        Apply(cfg, s, m);
        return cfg;
    }

    static void Apply(ResolvedConfig cfg, AppSettings s, Mode? m)
    {
        cfg.ModeId = m?.Id;
        cfg.ModeName = m?.Name ?? "Default";
        cfg.ModelId = !string.IsNullOrWhiteSpace(m?.ModelId) ? m!.ModelId : s.ModelName;
        cfg.Language = !string.IsNullOrWhiteSpace(m?.Language) ? m!.Language : s.Language;
        cfg.EnhanceEnabled = m?.EnhanceEnabled ?? s.EnhanceEnabled;
        cfg.PromptId = m?.PromptId ?? s.ActivePromptId;
        cfg.AiProviderId = m?.AiProviderId ?? "";
        cfg.AiModel = !string.IsNullOrWhiteSpace(m?.AiModel) ? m!.AiModel : s.ApiModel;
        cfg.UseClipboardContext = m?.UseClipboardContext ?? false;
        cfg.UseSelectedTextContext = m?.UseSelectedTextContext ?? false;
        cfg.UseScreenContext = m?.UseScreenContext ?? false;
        cfg.AutoSend = m?.AutoSend ?? AutoSendKey.None;
        cfg.IsAssistant = m?.IsAssistant ?? false;
        cfg.PasteMethod = m?.PasteMethod ?? "clipboard";
    }

    // ---------------------------------------------------------------- trigger words

    /// <summary>
    /// Detects a mode trigger phrase at the start or end of the transcript, strips it and re-applies the
    /// matching mode onto <paramref name="cfg"/> (transcription already happened; enhancement/paste settings switch).
    /// </summary>
    public static string ApplyTriggerWords(string text, ResolvedConfig cfg)
    {
        try
        {
            var det = DetectTrigger(text, Modes.Where(m => m.Enabled).ToList());
            if (det == null) return text;
            var s = _lastSettings ?? App.Instance.Settings;
            var keepModel = cfg.ModelId; var keepLang = cfg.Language;
            Apply(cfg, s, det.Value.Mode);
            cfg.ModelId = keepModel; cfg.Language = keepLang;
            return det.Value.Text;
        }
        catch { return text; }
    }

    public static (Mode Mode, string Text)? DetectTrigger(string text, IList<Mode> modes)
    {
        var cands = new List<(Mode m, string w, int mi, int wi)>();
        for (int mi = 0; mi < modes.Count; mi++)
            for (int wi = 0; wi < modes[mi].TriggerWords.Count; wi++)
            {
                var w = modes[mi].TriggerWords[wi].Trim();
                if (w.Length > 0) cands.Add((modes[mi], w, mi, wi));
            }
        foreach (var c in cands.OrderByDescending(c => c.w.Length).ThenBy(c => c.mi).ThenBy(c => c.wi))
        {
            var r = DetectAndStrip(text, c.w);
            if (r != null) return (c.m, r);
        }
        return null;
    }

    static string? DetectAndStrip(string text, string w)
    {
        var after = StripTrailing(text, w);
        if (after != null) return StripLeading(after, w) ?? after;
        after = StripLeading(text, w);
        if (after != null) return StripTrailing(after, w) ?? after;
        return null;
    }

    static readonly char[] Punct = { ',', '.', '!', '?', ';', ':' };

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    static string? StripLeading(string text, string w)
    {
        var t = text.Trim();
        if (!t.StartsWith(w, StringComparison.OrdinalIgnoreCase)) return null;
        if (t.Length > w.Length && char.IsLetterOrDigit(t[w.Length])) return null;
        if (t.Length == w.Length) return "";
        var rest = t[w.Length..].TrimStart(Punct.Concat(new[] { ' ', '\t', '\r', '\n' }).ToArray()).Trim();
        return Cap(rest);
    }

    static string? StripTrailing(string text, string w)
    {
        var t = text.Trim().TrimEnd(Punct);
        if (!t.EndsWith(w, StringComparison.OrdinalIgnoreCase)) return null;
        int start = t.Length - w.Length;
        if (start > 0 && char.IsLetterOrDigit(t[start - 1])) return null;
        var rest = t[..start].TrimEnd(Punct.Concat(new[] { ' ', '\t', '\r', '\n' }).ToArray()).Trim();
        return Cap(rest);
    }
}
