using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

/// <summary>A suggested "you corrected X to Y" learning proposal awaiting the user's decision.</summary>
public class AutoLearnProposal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Source { get; set; } = "";
    public string Destination { get; set; } = "";
    public string? App { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
}

public class AutoLearnStore
{
    public List<AutoLearnProposal> Proposals { get; set; } = new();
    public List<string> Dismissed { get; set; } = new();
}

/// <summary>Port of AutoLearnLocalReviewPolicy (the local reviewer: decides whether a correction is worth learning).</summary>
public static class AutoLearnLocalReviewPolicy
{
    public const int MaximumWords = 3;
    public const int MaximumChars = 64;

    static readonly Dictionary<string, string[]> Informal = new()
    {
        ["wanna"] = new[] { "want", "to" }, ["gonna"] = new[] { "going", "to" }, ["gotta"] = new[] { "got", "to" },
        ["kinda"] = new[] { "kind", "of" }, ["sorta"] = new[] { "sort", "of" }, ["lemme"] = new[] { "let", "me" },
        ["gimme"] = new[] { "give", "me" }, ["dunno"] = new[] { "do", "not", "know" }, ["ain't"] = new[] { "am", "not" },
        ["y'all"] = new[] { "you", "all" }, ["cause"] = new[] { "because" }, ["'cause"] = new[] { "because" },
        ["shoulda"] = new[] { "should", "have" }, ["woulda"] = new[] { "would", "have" }, ["coulda"] = new[] { "could", "have" },
        ["musta"] = new[] { "must", "have" }, ["oughta"] = new[] { "ought", "to" }, ["hafta"] = new[] { "have", "to" },
        ["lotta"] = new[] { "lot", "of" }, ["outta"] = new[] { "out", "of" },
    };

    static readonly HashSet<string> FunctionWords = new((
        "a an the is was were am are be been being do does did have has had can could shall should will " +
        "would may might must and or but if of to in on at for from with by as it its this that these " +
        "those i me my we us our you your he him his she her they them their not no yes which who where " +
        "when why how there here because although unless since until while whether i'm i've i'll i'd " +
        "you're you've you'll you'd he's he'll he'd she's she'll she'd it's it'll it'd we're we've we'll " +
        "we'd they're they've they'll they'd isn't aren't wasn't weren't hasn't haven't hadn't doesn't " +
        "don't didn't can't couldn't shouldn't wouldn't won't mustn't shan't there's that's who's what's " +
        "let's too than then cannot").Split(' ', StringSplitOptions.RemoveEmptyEntries));

    static readonly string[][] Irregular =
    {
        new[]{"child","children"}, new[]{"person","people"}, new[]{"man","men"}, new[]{"woman","women"},
        new[]{"mouse","mice"}, new[]{"goose","geese"}, new[]{"tooth","teeth"}, new[]{"foot","feet"},
        new[]{"criterion","criteria"}, new[]{"analysis","analyses"}, new[]{"leaf","leaves"}, new[]{"life","lives"},
        new[]{"go","goes","went","gone"}, new[]{"run","runs","ran"}, new[]{"write","writes","wrote","written"},
        new[]{"see","sees","saw","seen"}, new[]{"take","takes","took","taken"}, new[]{"buy","buys","bought"},
        new[]{"teach","teaches","taught"}, new[]{"think","thinks","thought"}, new[]{"feel","feels","felt"},
        new[]{"do","does","did","done"}, new[]{"have","has","had"}, new[]{"be","am","is","are","was","were","been"},
        new[]{"come","comes","came"}, new[]{"eat","eats","ate","eaten"}, new[]{"drink","drinks","drank","drunk"},
        new[]{"speak","speaks","spoke","spoken"}, new[]{"good","better","best"}, new[]{"bad","worse","worst"},
    };

    static readonly Dictionary<string, HashSet<string>> IrregularByWord = BuildIrregular();
    static Dictionary<string, HashSet<string>> BuildIrregular()
    {
        var d = new Dictionary<string, HashSet<string>>();
        foreach (var fam in Irregular)
            foreach (var w in fam)
            {
                if (!d.TryGetValue(w, out var s)) d[w] = s = new();
                foreach (var x in fam) s.Add(x);
            }
        return d;
    }

    static readonly string[] BaseSuffixes = { "'s", "'", "s", "es", "ed", "ing", "er", "est", "ies", "ied", "ier", "iest" };
    static readonly HashSet<string> YSuffixes = new() { "ies", "ied", "ier", "iest" };
    static readonly string[] PluralEs = { "s", "x", "z", "ch", "sh", "o" };
    const string Vowels = "aeiou";

    public static bool Accepts(string? source, string destination)
    {
        if (!FitsLimits(source, destination)) return false;
        var target = Words(destination);
        if (target.All(FunctionWords.Contains)) return false;
        if (source == null) return true;
        var original = Words(source);
        if (original.Count != target.Count || original.SequenceEqual(target))
            return !IsInformalExpansion(original, target);
        return !original.Zip(target).All(p => p.First == p.Second || IsInflection(p.First, p.Second));
    }

    static bool IsInformalExpansion(List<string> a, List<string> b)
    {
        bool M(List<string> c, List<string> e) => c.Count == 1 && Informal.TryGetValue(c[0], out var f) && f.SequenceEqual(e);
        return M(a, b) || M(b, a);
    }

    public static bool FitsLimits(string? source, string destination)
    {
        var target = Norm(destination);
        var terms = new List<string>();
        if (source != null) terms.Add(Norm(source));
        terms.Add(target);
        bool ok = terms.All(t => t.Length > 0 && t.Length <= MaximumChars
            && t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length <= MaximumWords
            && t.Any(char.IsLetter) && !t.Any(c => char.IsControl(c)));
        return ok && !(source != null && Norm(source).Contains(',')) && (source == null || Norm(source) != target);
    }

    static bool IsInflection(string a, string b)
    {
        if (!a.Any(char.IsLetter) || !b.Any(char.IsLetter)) return false;
        var cands = PossibleBases(a); cands.UnionWith(PossibleBases(b));
        foreach (var bs in cands)
        {
            var forms = RegularForms(bs); forms.Add(bs);
            if (IrregularByWord.TryGetValue(bs, out var irr)) forms.UnionWith(irr);
            if (forms.Contains(a) && forms.Contains(b)) return true;
        }
        return false;
    }

    static HashSet<string> PossibleBases(string word)
    {
        var c = new HashSet<string> { word };
        if (IrregularByWord.TryGetValue(word, out var irr)) c.UnionWith(irr);
        foreach (var suf in BaseSuffixes)
        {
            if (!word.EndsWith(suf, StringComparison.Ordinal)) continue;
            var root = word[..^suf.Length];
            var roots = new HashSet<string> { root, root + "e" };
            if (YSuffixes.Contains(suf)) roots.Add(root + "y");
            if (root.Length >= 2 && root[^1] == root[^2]) roots.Add(root[..^1]);
            foreach (var b in roots) if (b.Length >= 3 || IrregularByWord.ContainsKey(b)) c.Add(b);
        }
        return c;
    }

    static HashSet<string> RegularForms(string b)
    {
        var f = new HashSet<string>();
        if (b.Length < 2 || !b.All(char.IsLetter)) return f;
        f.UnionWith(new[] { b + "s", b + "'s", b + "ed", b + "ing", b + "er", b + "est" });
        if (b.EndsWith("s")) f.Add(b + "'");
        if (PluralEs.Any(s => b.EndsWith(s, StringComparison.Ordinal))) f.Add(b + "es");
        if (b.EndsWith("y") && Vowels.IndexOf(b[^2]) < 0)
        {
            var r = b[..^1]; f.UnionWith(new[] { r + "ies", r + "ied", r + "ier", r + "iest" });
        }
        if (b.EndsWith("e"))
        {
            f.UnionWith(new[] { b + "d", b + "r", b + "st" });
            if (!b.EndsWith("ee")) f.Add(b[..^1] + "ing");
        }
        if (b.Length >= 3)
        {
            char last = b[^1];
            if (Vowels.IndexOf(last) < 0 && "wxy".IndexOf(last) < 0 && Vowels.IndexOf(b[^2]) >= 0 && Vowels.IndexOf(b[^3]) < 0)
            {
                var d = b + last; f.UnionWith(new[] { d + "ed", d + "ing", d + "er", d + "est" });
            }
        }
        return f;
    }

    static List<string> Words(string t) => Norm(t).ToLowerInvariant().Replace('’', '\'').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
    static string Norm(string t) => t.Trim().Normalize(NormalizationForm.FormC);
}

/// <summary>Word-level correction diff (port of CorrectionDiffEngine, simplified).</summary>
public static class CorrectionDiff
{
    static readonly Regex Tok = new(@"\S+", RegexOptions.Compiled);
    static string Strip(string w) => w.Trim('.', ',', ';', ':', '!', '?', '"', '“', '”', '(', ')', '[', ']', '…');

    public static List<(string source, string destination)> Pairs(string original, string corrected)
    {
        var a = Tok.Matches(original).Select(m => m.Value).ToArray();
        var b = Tok.Matches(corrected).Select(m => m.Value).ToArray();
        var result = new List<(string, string)>();
        if (a.Length == 0 || b.Length == 0 || a.Length > 600 || b.Length > 600) return result;
        var ka = a.Select(Strip).ToArray(); var kb = b.Select(Strip).ToArray();
        var lcs = new int[a.Length + 1, b.Length + 1];
        for (int i = a.Length - 1; i >= 0; i--)
            for (int j = b.Length - 1; j >= 0; j--)
                lcs[i, j] = ka[i] == kb[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
        int x = 0, y = 0;
        var src = new List<string>(); var dst = new List<string>();
        void Flush()
        {
            if (src.Count > 0 && dst.Count > 0)
            {
                var s = string.Join(" ", src.Select(Strip)).Trim(); var d = string.Join(" ", dst.Select(Strip)).Trim();
                if (s.Length > 0 && d.Length > 0) result.Add((s, d));
            }
            src.Clear(); dst.Clear();
        }
        while (x < a.Length || y < b.Length)
        {
            if (x < a.Length && y < b.Length && ka[x] == kb[y]) { Flush(); x++; y++; }
            else if (y < b.Length && (x >= a.Length || lcs[x, y + 1] >= lcs[x + 1, y])) { dst.Add(b[y]); y++; }
            else { src.Add(a[x]); x++; }
        }
        Flush();
        return result;
    }
}

/// <summary>
/// Watches the focused text field after a paste (UI Automation). When the user edits the pasted text, extracts word
/// corrections, filters them with the local reviewer and queues proposals for the user to accept in the Dictionary page.
/// </summary>
public static class AutoLearnService
{
    static readonly object Gate = new();
    static AutoLearnStore? _store;
    static CancellationTokenSource? _cts;

    public static event Action? ProposalsChanged;

    static AutoLearnStore Store => _store ??= JsonStore.Load<AutoLearnStore>("autolearn");
    public static IReadOnlyList<AutoLearnProposal> Proposals { get { lock (Gate) return Store.Proposals.ToList(); } }

    static void Persist() { try { JsonStore.Save("autolearn", Store); } catch { } }

    public static void Observe(string pasted, WindowInfo? window)
    {
        if (!DataSettings.Current.AutoLearn || string.IsNullOrWhiteSpace(pasted) || pasted.Length > 12_000) return;
        _cts?.Cancel();
        var cts = _cts = new CancellationTokenSource();
        var app = window?.ProcessName;
        _ = Task.Run(() => RunAsync(pasted.Trim(), app, cts.Token));
    }

    static string? ReadText(AutomationElement el)
    {
        try
        {
            if (el.TryGetCurrentPattern(TextPattern.Pattern, out var tp)) return ((TextPattern)tp).DocumentRange.GetText(200_000);
            if (el.TryGetCurrentPattern(ValuePattern.Pattern, out var vp)) return ((ValuePattern)vp).Current.Value;
        }
        catch { }
        return null;
    }

    static AutomationElement? Focused() { try { return AutomationElement.FocusedElement; } catch { return null; } }

    static async Task RunAsync(string pasted, string? app, CancellationToken ct)
    {
        try
        {
            await Task.Delay(600, ct);
            var el = Focused();
            if (el == null) return;
            var baseline = ReadText(el);
            if (baseline == null) return;
            int idx = baseline.LastIndexOf(pasted, StringComparison.Ordinal);
            if (idx < 0) return;
            var prefixTail = baseline[Math.Max(0, idx - 24)..idx];
            var suffixHead = baseline[(idx + pasted.Length)..];
            if (suffixHead.Length > 24) suffixHead = suffixHead[..24];

            var last = baseline; var lastChange = DateTime.UtcNow; var deadline = DateTime.UtcNow.AddSeconds(60);
            DateTime? lostFocus = null;
            while (DateTime.UtcNow < deadline)
            {
                await Task.Delay(1000, ct);
                var f = Focused();
                bool same = f != null && Automation.Compare(f, el);
                if (!same) { lostFocus ??= DateTime.UtcNow; if ((DateTime.UtcNow - lostFocus.Value).TotalMilliseconds > 250) { if (!same && f == null) { } break; } }
                else lostFocus = null;
                var cur = ReadText(el);
                if (cur == null) break;
                if (cur != last) { last = cur; lastChange = DateTime.UtcNow; }
                else if (cur != baseline && (DateTime.UtcNow - lastChange).TotalSeconds >= 4) break;
            }
            ct.ThrowIfCancellationRequested();
            // text may be unreadable once focus left; the last successful read is analysed
            Analyze(pasted, prefixTail, suffixHead, last, app);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { DataLog.Write("AutoLearn: " + ex.Message); }
    }

    static void Analyze(string pasted, string prefixTail, string suffixHead, string current, string? app)
    {
        int start = 0;
        if (prefixTail.Length > 0)
        {
            int a = current.LastIndexOf(prefixTail, StringComparison.Ordinal);
            if (a < 0) return;
            start = a + prefixTail.Length;
        }
        int end = current.Length;
        if (suffixHead.Length > 0)
        {
            int b = current.IndexOf(suffixHead, start, StringComparison.Ordinal);
            if (b < 0) return;
            end = b;
        }
        if (end < start) return;
        var region = current[start..end];
        if (region == pasted || region.Length > pasted.Length * 3 + 200) return;

        var added = new List<AutoLearnProposal>();
        lock (Gate)
        {
            foreach (var (s, d) in CorrectionDiff.Pairs(pasted, region).Take(3))
            {
                if (!AutoLearnLocalReviewPolicy.Accepts(s, d)) continue;
                var key = (s + "=>" + d).ToLowerInvariant();
                if (Store.Dismissed.Contains(key)) continue;
                if (Store.Proposals.Any(p => p.Source.Equals(s, StringComparison.OrdinalIgnoreCase) && p.Destination.Equals(d, StringComparison.OrdinalIgnoreCase))) continue;
                if (DictionaryService.Rules.Any(r => WordReplacementVariants.Parse(r.Original).Any(v => WordReplacementVariants.Key(v) == WordReplacementVariants.Key(s)))) continue;
                var p = new AutoLearnProposal { Source = s, Destination = d, App = app };
                Store.Proposals.Add(p); added.Add(p);
            }
            if (added.Count > 0) { if (Store.Proposals.Count > 50) Store.Proposals.RemoveRange(0, Store.Proposals.Count - 50); Persist(); }
        }
        if (added.Count == 0) return;
        System.Windows.Application.Current?.Dispatcher.BeginInvoke((Action)(() =>
        {
            ProposalsChanged?.Invoke();
            try { App.Instance.Notify("VoiceScr", Loc.F("Learned a possible correction: \"{0}\" -> \"{1}\". Review it in Dictionary.", added[0].Source, added[0].Destination)); } catch { }
        }));
    }

    /// <summary>Accept: adds a replacement rule (source to destination) and the destination as vocabulary.</summary>
    public static string? Accept(Guid id, bool addVocabulary = true)
    {
        AutoLearnProposal? p;
        lock (Gate) p = Store.Proposals.FirstOrDefault(x => x.Id == id);
        if (p == null) return Loc.T("Suggestion no longer exists.");
        var err = DictionaryService.AddRule(p.Source, p.Destination);
        if (err != null) return err;
        if (addVocabulary) DictionaryService.AddWords(p.Destination);
        Remove(p, dismiss: false);
        return null;
    }

    public static void Dismiss(Guid id)
    {
        AutoLearnProposal? p;
        lock (Gate) p = Store.Proposals.FirstOrDefault(x => x.Id == id);
        if (p != null) Remove(p, dismiss: true);
    }

    public static void Clear()
    {
        lock (Gate) { Store.Proposals.Clear(); Persist(); }
        ProposalsChanged?.Invoke();
    }

    static void Remove(AutoLearnProposal p, bool dismiss)
    {
        lock (Gate)
        {
            Store.Proposals.Remove(p);
            if (dismiss) { Store.Dismissed.Add((p.Source + "=>" + p.Destination).ToLowerInvariant()); if (Store.Dismissed.Count > 500) Store.Dismissed.RemoveAt(0); }
            Persist();
        }
        ProposalsChanged?.Invoke();
    }
}
