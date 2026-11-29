using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public class VocabularyWord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Word { get; set; } = "";
    public DateTime DateAdded { get; set; } = DateTime.Now;
}

/// <summary>A replacement rule. <see cref="Original"/> may hold several comma-separated variants.</summary>
public class ReplacementRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Original { get; set; } = "";
    public string Replacement { get; set; } = "";
    public DateTime DateAdded { get; set; } = DateTime.Now;
}

public class DictionaryData
{
    public List<VocabularyWord> Words { get; set; } = new();
    public List<ReplacementRule> Rules { get; set; } = new();
}

public enum VocabularySortMode { WordAsc, WordDesc, Newest, Oldest }
public enum ReplacementSortMode { OriginalAsc, OriginalDesc, ReplacementAsc, ReplacementDesc, Newest, Oldest }

/// <summary>Port of WordReplacementVariants.</summary>
public static class WordReplacementVariants
{
    public static List<string> Parse(string text) => Dedup((text ?? "").Split(',').Select(s => s.Trim().Normalize(NormalizationForm.FormC)));
    public static string Serialize(IEnumerable<string> variants) => string.Join(", ", Dedup(variants));
    public static string Key(string text) => (text ?? "").Trim().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    public static string DestinationKey(string text) => (text ?? "").Trim().Normalize(NormalizationForm.FormC);

    static List<string> Dedup(IEnumerable<string> v)
    {
        var seen = new HashSet<string>(); var r = new List<string>();
        foreach (var x in v)
        {
            var t = x.Trim().Normalize(NormalizationForm.FormC);
            if (t.Length == 0) continue;
            if (seen.Add(Key(t))) r.Add(t);
        }
        return r;
    }

    /// <summary>True if adding source->destination edges creates a replacement cycle.</summary>
    public static bool WouldCreateCycle(IEnumerable<(string source, string destination)> newEdges, IEnumerable<(string original, string replacement)> records)
    {
        var graph = new Dictionary<string, HashSet<string>>();
        foreach (var (o, r) in records)
        {
            var dest = Key(r);
            if (dest.Length == 0) continue;
            foreach (var s in Parse(o))
            {
                var sk = Key(s);
                if (sk.Length == 0 || sk == dest) continue;
                if (!graph.TryGetValue(sk, out var set)) graph[sk] = set = new();
                set.Add(dest);
            }
        }
        bool Reach(string target, string start)
        {
            var pending = new Stack<string>(); pending.Push(start);
            var visited = new HashSet<string>();
            while (pending.Count > 0)
            {
                var n = pending.Pop();
                if (!visited.Add(n)) continue;
                if (n == target) return true;
                if (graph.TryGetValue(n, out var next)) foreach (var x in next) pending.Push(x);
            }
            return false;
        }
        foreach (var (s, d) in newEdges)
        {
            var sk = Key(s); var dk = Key(d);
            if (sk.Length == 0 || dk.Length == 0) return true;
            if (sk == dk) { graph.Remove(sk); continue; }
            graph.TryGetValue(sk, out var prev);
            graph[sk] = new HashSet<string> { dk };
            if (Reach(sk, dk)) { if (prev != null) graph[sk] = prev; else graph.Remove(sk); return true; }
        }
        return false;
    }
}

public class ImportPreview
{
    public List<string> Words { get; } = new();
    public List<(string original, string replacement)> Rules { get; } = new();
    public int DuplicateWords, DuplicateRules, InvalidRules;
}

/// <summary>Vocabulary + replacement rules + filler removal + phonetic matching. Persisted in dictionary.json.</summary>
public static class DictionaryService
{
    sealed record Prepared(Regex? Rx, string Original, string Replacement);

    static readonly object Gate = new();
    static DictionaryData? _data;
    static List<string> _vocabCache = new();
    static PhoneticVocabularyMatcher? _matcher;
    static List<Prepared>? _prepared;

    public static event Action? Changed;

    static DictionaryData Data
    {
        get
        {
            if (_data != null) return _data;
            lock (Gate)
            {
                if (_data != null) return _data;
                var d = new DictionaryData();
                bool exists = File.Exists(Path.Combine(AppSettings.Dir, "dictionary.json"));
                if (exists) d = JsonStore.Load<DictionaryData>("dictionary");
                else if (!DataSettings.Current.MigratedLegacyDictionary)
                {
                    try
                    {
                        var s = App.Instance?.Settings;
                        if (s != null)
                        {
                            foreach (var w in s.Vocabulary.Where(w => !string.IsNullOrWhiteSpace(w))) d.Words.Add(new VocabularyWord { Word = w.Trim() });
                            foreach (var r in s.Replacements.Where(r => !string.IsNullOrWhiteSpace(r.Original)))
                                d.Rules.Add(new ReplacementRule { Original = r.Original.Trim(), Replacement = r.Replacement_ });
                        }
                    }
                    catch { }
                    DataSettings.Current.MigratedLegacyDictionary = true;
                    DataSettings.Save();
                    try { JsonStore.Save("dictionary", d); } catch { }
                }
                _data = d;
                _vocabCache = d.Words.Select(w => w.Word).ToList();
                return d;
            }
        }
    }

    // ----------------------------------------------------------------- public API (pipeline)

    public static IReadOnlyList<string> Vocabulary { get { _ = Data; return _vocabCache; } }

    /// <summary>Applies annotation stripping, filler removal, replacement rules, phonetic vocabulary correction, paragraph formatting.</summary>
    public static string Apply(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        try
        {
            var ds = DataSettings.Current;
            text = TextProcessor.StripAnnotations(text);
            if (App.Instance?.Settings.RemoveFillers ?? true) text = TextProcessor.RemoveFillers(text, FillerWordManager.Words);
            text = ApplyReplacements(text);
            if (ds.PhoneticMatching && Data.Words.Count > 0)
            {
                _matcher ??= new PhoneticVocabularyMatcher(_vocabCache);
                text = _matcher.Correct(text);
            }
            text = TextProcessor.NormalizeSpaces(text);
            if (ds.ParagraphFormatting) text = ParagraphFormatter.Format(text);
            return text;
        }
        catch (Exception ex) { DataLog.Write("Dictionary.Apply failed: " + ex.Message); return text; }
    }

    /// <summary>Called after text was pasted so auto-learn can watch for the user's manual corrections.</summary>
    public static void OnTextPasted(string pastedText, WindowInfo? window) => AutoLearnService.Observe(pastedText, window);

    // ----------------------------------------------------------------- replacements engine

    static string ApplyReplacements(string text)
    {
        var rules = _prepared ??= BuildPrepared();
        foreach (var r in rules)
        {
            if (r.Rx != null) text = r.Rx.Replace(text, _ => r.Replacement);
            else text = text.Replace(r.Original, r.Replacement, StringComparison.OrdinalIgnoreCase);
        }
        return text;
    }

    static bool UsesWordBoundaries(string s)
    {
        foreach (var c in s)
            if ((c >= 0x3040 && c <= 0x30FF) || (c >= 0x4E00 && c <= 0x9FFF) || (c >= 0xAC00 && c <= 0xD7AF) || (c >= 0x0E00 && c <= 0x0E7F)) return false;
        return true;
    }

    static List<Prepared> BuildPrepared()
    {
        var items = Data.Rules
            .SelectMany(r => WordReplacementVariants.Parse(r.Original).Select(v => (orig: v, repl: r.Replacement, date: r.DateAdded, id: r.Id.ToString())))
            .OrderByDescending(x => x.orig.Length).ThenBy(x => WordReplacementVariants.Key(x.orig), StringComparer.Ordinal)
            .ThenBy(x => x.date).ThenBy(x => x.id, StringComparer.Ordinal);
        var list = new List<Prepared>();
        foreach (var x in items)
        {
            if (!UsesWordBoundaries(x.orig)) { list.Add(new Prepared(null, x.orig, x.repl)); continue; }
            try
            {
                var pat = $@"(?<![\p{{L}}\p{{M}}\p{{N}}]){Regex.Escape(x.orig)}(?![\p{{L}}\p{{M}}\p{{N}}])";
                list.Add(new Prepared(new Regex(pat, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), x.orig, x.repl));
            }
            catch (Exception ex) { DataLog.Write("Bad replacement rule: " + ex.Message); }
        }
        return list;
    }

    // ----------------------------------------------------------------- mutation API

    public static IReadOnlyList<VocabularyWord> Words => Data.Words;
    public static IReadOnlyList<ReplacementRule> Rules => Data.Rules;

    static void Commit()
    {
        _vocabCache = Data.Words.Select(w => w.Word).ToList();
        _matcher = null; _prepared = null;
        try { JsonStore.Save("dictionary", Data); } catch (Exception ex) { DataLog.Write("Dictionary save: " + ex.Message); }
        // keep legacy AppSettings fields in sync for modules still reading them
        try
        {
            var s = App.Instance?.Settings;
            if (s != null)
            {
                s.Vocabulary = new List<string>(_vocabCache);
                s.Replacements = Data.Rules.Select(r => new Replacement { Original = r.Original, Replacement_ = r.Replacement }).ToList();
                s.Save();
            }
        }
        catch { }
        Changed?.Invoke();
    }

    /// <summary>Adds one or several (comma-separated) vocabulary words. Returns number added.</summary>
    public static int AddWords(string input)
    {
        int added = 0;
        foreach (var raw in (input ?? "").Split(new[] { ',', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var w = raw.Trim().Normalize(NormalizationForm.FormC);
            if (w.Length == 0) continue;
            if (Data.Words.Any(x => string.Equals(x.Word, w, StringComparison.OrdinalIgnoreCase))) continue;
            Data.Words.Add(new VocabularyWord { Word = w });
            added++;
        }
        if (added > 0) Commit();
        return added;
    }

    public static void RemoveWord(Guid id)
    {
        if (Data.Words.RemoveAll(w => w.Id == id) > 0) Commit();
    }

    public static void UpdateWord(Guid id, string word)
    {
        var w = Data.Words.FirstOrDefault(x => x.Id == id);
        if (w == null || string.IsNullOrWhiteSpace(word)) return;
        w.Word = word.Trim(); Commit();
    }

    static string? ValidateRule(string original, string replacement, Guid? ignore)
    {
        var variants = WordReplacementVariants.Parse(original);
        if (variants.Count == 0) return Loc.T("Enter at least one word to replace.");
        if (WordReplacementVariants.DestinationKey(replacement).Length == 0) return Loc.T("Enter the replacement text.");
        foreach (var v in variants)
        {
            var k = WordReplacementVariants.Key(v);
            foreach (var r in Data.Rules)
            {
                if (r.Id == ignore) continue;
                if (WordReplacementVariants.Parse(r.Original).Any(x => WordReplacementVariants.Key(x) == k))
                    return Loc.F("\"{0}\" is already replaced by another rule.", v);
            }
        }
        var others = Data.Rules.Where(r => r.Id != ignore).Select(r => (r.Original, r.Replacement));
        if (WordReplacementVariants.WouldCreateCycle(variants.Select(v => (v, replacement)), others))
            return Loc.T("This rule would create a replacement loop.");
        return null;
    }

    public static string? AddRule(string original, string replacement)
    {
        var err = ValidateRule(original, replacement, null);
        if (err != null) return err;
        Data.Rules.Add(new ReplacementRule { Original = WordReplacementVariants.Serialize(WordReplacementVariants.Parse(original)), Replacement = WordReplacementVariants.DestinationKey(replacement) });
        Commit();
        return null;
    }

    public static string? UpdateRule(Guid id, string original, string replacement)
    {
        var r = Data.Rules.FirstOrDefault(x => x.Id == id);
        if (r == null) return Loc.T("Rule not found.");
        var err = ValidateRule(original, replacement, id);
        if (err != null) return err;
        r.Original = WordReplacementVariants.Serialize(WordReplacementVariants.Parse(original));
        r.Replacement = WordReplacementVariants.DestinationKey(replacement);
        Commit();
        return null;
    }

    public static void RemoveRule(Guid id)
    {
        if (Data.Rules.RemoveAll(r => r.Id == id) > 0) Commit();
    }

    /// <summary>Quick add from a selection: one or two words are treated as vocabulary, otherwise ignored.</summary>
    public static bool QuickAdd(string? word, string? replaceWith = null)
    {
        word = word?.Trim();
        if (string.IsNullOrEmpty(word)) return false;
        if (!string.IsNullOrWhiteSpace(replaceWith)) return AddRule(word, replaceWith) == null;
        return AddWords(word) > 0;
    }

    // ----------------------------------------------------------------- sorting

    public static IEnumerable<VocabularyWord> SortWords(IEnumerable<VocabularyWord> w, VocabularySortMode m) => m switch
    {
        VocabularySortMode.WordDesc => w.OrderByDescending(x => x.Word, StringComparer.CurrentCultureIgnoreCase),
        VocabularySortMode.Newest => w.OrderByDescending(x => x.DateAdded),
        VocabularySortMode.Oldest => w.OrderBy(x => x.DateAdded),
        _ => w.OrderBy(x => x.Word, StringComparer.CurrentCultureIgnoreCase),
    };

    public static IEnumerable<ReplacementRule> SortRules(IEnumerable<ReplacementRule> r, ReplacementSortMode m) => m switch
    {
        ReplacementSortMode.OriginalDesc => r.OrderByDescending(x => x.Original, StringComparer.CurrentCultureIgnoreCase),
        ReplacementSortMode.ReplacementAsc => r.OrderBy(x => x.Replacement, StringComparer.CurrentCultureIgnoreCase),
        ReplacementSortMode.ReplacementDesc => r.OrderByDescending(x => x.Replacement, StringComparer.CurrentCultureIgnoreCase),
        ReplacementSortMode.Newest => r.OrderByDescending(x => x.DateAdded),
        ReplacementSortMode.Oldest => r.OrderBy(x => x.DateAdded),
        _ => r.OrderBy(x => x.Original, StringComparer.CurrentCultureIgnoreCase),
    };

    // ----------------------------------------------------------------- import / export

    sealed class ArchiveRule { public string original { get; set; } = ""; public string replacement { get; set; } = ""; }
    sealed class Archive
    {
        public string format { get; set; } = "voiceink-dictionary";
        public int version { get; set; } = 1;
        public List<string> vocabulary { get; set; } = new();
        public List<ArchiveRule> replacements { get; set; } = new();
    }

    public static void Export(string path)
    {
        var a = new Archive();
        a.vocabulary = Data.Words.Select(w => w.Word).ToList();
        a.replacements = Data.Rules.Select(r => new ArchiveRule { original = r.Original, replacement = r.Replacement }).ToList();
        File.WriteAllText(path, JsonSerializer.Serialize(a, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
    }

    /// <summary>Parses .json archive, .csv (original,replacement) or .txt (one word per line) without modifying the dictionary.</summary>
    public static ImportPreview ParseImport(string path)
    {
        var p = new ImportPreview();
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var text = File.ReadAllText(path);
        var words = new List<string>(); var rules = new List<(string, string)>();
        if (ext == ".json" || text.TrimStart().StartsWith("{"))
        {
            var a = JsonSerializer.Deserialize<Archive>(text) ?? new Archive();
            words.AddRange(a.vocabulary ?? new());
            foreach (var r in a.replacements ?? new()) rules.Add((r.original, r.replacement));
        }
        else
        {
            foreach (var line in text.Split('\n').Select(l => l.Trim('\r', ' ', '\t')).Where(l => l.Length > 0))
            {
                var cells = ParseCsvLine(line);
                if (cells.Count >= 2) rules.Add((cells[0], cells[1])); else words.Add(cells[0]);
            }
            if (rules.Count > 0 && rules[0].Item1.Equals("original", StringComparison.OrdinalIgnoreCase)) rules.RemoveAt(0);
        }
        var existing = new HashSet<string>(Data.Words.Select(w => w.Word.ToLowerInvariant()));
        foreach (var w in words.Select(w => w.Trim()).Where(w => w.Length > 0))
        {
            if (existing.Add(w.ToLowerInvariant())) p.Words.Add(w); else p.DuplicateWords++;
        }
        var known = new HashSet<string>(Data.Rules.SelectMany(r => WordReplacementVariants.Parse(r.Original)).Select(WordReplacementVariants.Key));
        foreach (var (o, r) in rules)
        {
            var vs = WordReplacementVariants.Parse(o);
            if (vs.Count == 0 || string.IsNullOrWhiteSpace(r)) { p.InvalidRules++; continue; }
            if (vs.Any(v => known.Contains(WordReplacementVariants.Key(v)))) { p.DuplicateRules++; continue; }
            foreach (var v in vs) known.Add(WordReplacementVariants.Key(v));
            p.Rules.Add((o, r));
        }
        return p;
    }

    public static (int words, int rules) ApplyImport(ImportPreview p)
    {
        int w = AddWordsSilently(p.Words), r = 0;
        foreach (var (o, rep) in p.Rules)
        {
            var err = ValidateRule(o, rep, null);
            if (err != null) continue;
            Data.Rules.Add(new ReplacementRule { Original = WordReplacementVariants.Serialize(WordReplacementVariants.Parse(o)), Replacement = rep.Trim() });
            r++;
        }
        if (w + r > 0) Commit();
        return (w, r);
    }

    static int AddWordsSilently(IEnumerable<string> words)
    {
        int n = 0;
        foreach (var x in words)
        {
            if (Data.Words.Any(e => string.Equals(e.Word, x, StringComparison.OrdinalIgnoreCase))) continue;
            Data.Words.Add(new VocabularyWord { Word = x.Trim() }); n++;
        }
        return n;
    }

    static List<string> ParseCsvLine(string line)
    {
        var cells = new List<string>(); var sb = new StringBuilder(); bool q = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (q) { if (c == '"') { if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; } else q = false; } else sb.Append(c); }
            else if (c == '"') q = true;
            else if (c == ',' || c == '\t' || c == ';') { cells.Add(sb.ToString().Trim()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString().Trim());
        return cells;
    }

    public static void ReloadFromDisk() { lock (Gate) { _data = null; _matcher = null; _prepared = null; } _ = Data; Changed?.Invoke(); }
}
