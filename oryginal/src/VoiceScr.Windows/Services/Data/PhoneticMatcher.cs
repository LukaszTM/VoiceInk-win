using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VoiceScr.Windows.Services;

/// <summary>Port of VocabularyPhonetics: small English-oriented Metaphone-style encoder.</summary>
public static class VocabularyPhonetics
{
    static bool IsAsciiLower(string s) { foreach (var c in s) if (c < 'a' || c > 'z') return false; return s.Length > 0; }

    public static string Key(string word)
    {
        var w = word.ToLowerInvariant();
        if (!IsAsciiLower(w)) return "";
        var a = w;
        char At(int i) => i >= 0 && i < a.Length ? a[i] : ' ';
        bool Vowel(char c) => "aeiouy".IndexOf(c) >= 0;
        bool Begins(string v, int i) => i + v.Length <= a.Length && string.CompareOrdinal(a, i, v, 0, v.Length) == 0;
        int idx = 0;
        var code = new StringBuilder();
        var p2 = a.Length >= 2 ? a.Substring(0, 2) : a;
        if (p2 is "kn" or "gn" or "pn" or "wr" or "ae") idx = 1;
        while (idx < a.Length)
        {
            char c = a[idx], prev = At(idx - 1), next = At(idx + 1);
            if (c == prev && c != 'c') { idx++; continue; }
            switch (c)
            {
                case 'a': case 'e': case 'i': case 'o': case 'u':
                    if (idx == 0) code.Append('A'); break;
                case 'b': code.Append('P'); break;
                case 'c':
                    if (next == 'h') { code.Append(Begins("chae", idx) ? 'K' : 'X'); idx++; }
                    else if (Begins("cia", idx) || Begins("cio", idx)) { code.Append('X'); idx += 2; }
                    else if ("eiy".IndexOf(next) >= 0) code.Append('S');
                    else { code.Append('K'); if (next == 'k' || next == 'q' || next == 'c') idx++; }
                    break;
                case 'd':
                    if (next == 'g' && "eiy".IndexOf(At(idx + 2)) >= 0) { code.Append('J'); idx += 2; }
                    else code.Append('T');
                    break;
                case 'f': code.Append('F'); break;
                case 'g':
                    if (next == 'n' && idx + 2 == a.Length) { }
                    else if (next == 'h')
                    {
                        if (idx > 0 && Vowel(prev) && idx + 2 < a.Length && At(idx + 2) == 't') code.Append('F');
                        else if (idx == 0) code.Append(At(idx + 2) == 'i' ? 'J' : 'K');
                        idx++;
                    }
                    else code.Append("eiy".IndexOf(next) >= 0 ? 'J' : 'K');
                    break;
                case 'h': if ((idx == 0 || Vowel(prev)) && Vowel(next)) code.Append('H'); break;
                case 'j': code.Append('J'); break;
                case 'k': if (prev != 'c') code.Append('K'); break;
                case 'l': code.Append('L'); break;
                case 'm': code.Append('M'); break;
                case 'n': code.Append('N'); break;
                case 'p': if (next == 'h') { code.Append('F'); idx++; } else code.Append('P'); break;
                case 'q': code.Append('K'); break;
                case 'r': code.Append('R'); break;
                case 's':
                    if (next == 'h') { code.Append('X'); idx++; }
                    else if (Begins("sio", idx) || Begins("sia", idx)) { code.Append('X'); idx += 2; }
                    else if (next == 'c') { code.Append("eiy".IndexOf(At(idx + 2)) >= 0 ? "S" : "SK"); idx++; }
                    else code.Append('S');
                    break;
                case 't':
                    if (next == 'h') { code.Append('0'); idx++; }
                    else if (Begins("tio", idx) || Begins("tia", idx)) { code.Append('X'); idx += 2; }
                    else if (!Begins("tch", idx)) code.Append('T');
                    break;
                case 'v': code.Append('F'); break;
                case 'w': case 'y': if (Vowel(next)) code.Append(char.ToUpperInvariant(c)); break;
                case 'x': code.Append(idx == 0 ? "S" : "KS"); break;
                case 'z': code.Append('S'); break;
            }
            idx++;
        }
        return Collapse(code.ToString());
    }

    public static string PhraseKeyFromCodes(IEnumerable<string> codes) => Collapse(string.Concat(codes));
    public static string PhraseKey(IEnumerable<string> words) => PhraseKeyFromCodes(words.Select(Key));

    static string Collapse(string v)
    {
        var sb = new StringBuilder();
        foreach (var c in v) if (sb.Length == 0 || sb[^1] != c) sb.Append(c);
        return sb.ToString();
    }

    public static double Distance(string lhs, string rhs)
    {
        if (lhs.Length == 0 || rhs.Length == 0) return lhs == rhs ? 0 : 1;
        var prev = new double[rhs.Length + 1];
        for (int j = 0; j <= rhs.Length; j++) prev[j] = j;
        for (int i = 0; i < lhs.Length; i++)
        {
            var row = new double[rhs.Length + 1];
            row[0] = i + 1;
            for (int j = 0; j < rhs.Length; j++)
            {
                char x = lhs[i], y = rhs[j];
                double sub;
                if (x == y) sub = 0;
                else if ((x == 'S' && y == 'X') || (x == 'X' && y == 'S')) sub = 0.25;
                else if ((x == 'J' && y == 'X') || (x == 'X' && y == 'J') || (x == 'T' && y == '0') || (x == '0' && y == 'T')) sub = 0.5;
                else sub = 1;
                row[j + 1] = Math.Min(Math.Min(prev[j + 1] + 1, row[j] + 1), prev[j] + sub);
            }
            prev = row;
        }
        return prev[rhs.Length] / Math.Max(lhs.Length, rhs.Length);
    }
}

/// <summary>Port of PhoneticVocabularyMatcher: corrects mis-heard words toward supplied vocabulary using spelling + sound.</summary>
public sealed class PhoneticVocabularyMatcher
{
    enum Policy { Conservative, Balanced }
    static double Threshold(Policy p) => p == Policy.Conservative ? 0.19 : 0.24;
    static double PhoneticLimit(Policy p) => p == Policy.Conservative ? 0.18 : 0.30;

    sealed class Term
    {
        public string Text = ""; public string[] Words = Array.Empty<string>(); public string Key = "";
        public string Phone = ""; public string[] WordPhones = Array.Empty<string>();
    }

    sealed class Tok { public int Start, Length; public string Text = "", Key = "", Phone = ""; public bool Literal; public int End => Start + Length; }
    sealed class Proposal { public int End; public int Start, Length; public string Replacement = ""; public double Gain; }

    readonly List<Term> _terms = new();
    readonly Dictionary<string, List<int>> _phoneIndex = new();
    readonly Dictionary<string, List<int>> _gramIndex = new();
    readonly HashSet<string> _exact = new();
    readonly int _maxSpan;

    public int TermCount => _terms.Count;

    static bool AsciiLower(string s) { foreach (var c in s) if (c < 'a' || c > 'z') return false; return true; }
    static string Normalize(string w) => w.Normalize(NormalizationForm.FormC).ToLowerInvariant();

    public PhoneticVocabularyMatcher(IEnumerable<string> vocabulary)
    {
        var seen = new HashSet<string>();
        int longest = 1;
        foreach (var text in vocabulary.Select(v => v.Trim()).OrderBy(v => v, StringComparer.Ordinal))
        {
            var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Normalize).ToArray();
            if (words.Length == 0 || words.Length > 6 || words.Any(w => w.Length == 0 || !AsciiLower(w))) continue;
            _exact.Add(string.Join(" ", words));
            var key = string.Concat(words);
            if (key.Length < 3 || key.Length > 64 || !seen.Add(text)) continue;
            var wp = words.Select(VocabularyPhonetics.Key).ToArray();
            var term = new Term { Text = text, Words = words, Key = key, WordPhones = wp, Phone = VocabularyPhonetics.PhraseKeyFromCodes(wp) };
            int id = _terms.Count;
            _terms.Add(term);
            if (!_phoneIndex.TryGetValue(term.Phone, out var l)) _phoneIndex[term.Phone] = l = new();
            l.Add(id);
            foreach (var g in Grams(key, true))
            {
                if (!_gramIndex.TryGetValue(g, out var gl)) _gramIndex[g] = gl = new();
                gl.Add(id);
            }
            longest = Math.Max(longest, words.Length);
        }
        _maxSpan = Math.Min(8, Math.Max(4, longest + 1));
    }

    static readonly Regex WordPattern = new(@"[\p{L}\p{M}\p{N}]+(?:['’_-][\p{L}\p{M}\p{N}]+)*", RegexOptions.Compiled);

    static List<Tok> Tokenize(string input)
    {
        // chunk (whitespace-delimited) structured flags
        var chunks = new List<(int s, int e, bool structured)>();
        int i = 0;
        while (i < input.Length)
        {
            while (i < input.Length && char.IsWhiteSpace(input[i])) i++;
            int s = i;
            while (i < input.Length && !char.IsWhiteSpace(input[i])) i++;
            if (i > s)
            {
                var part = input.Substring(s, i - s);
                bool digits = part.Any(char.IsDigit);
                bool structured = digits || part.IndexOfAny("@/\\_=:+#<>*%|^~&".ToCharArray()) >= 0
                    || (part.Length > 1 && part.Substring(0, part.Length - 1).Contains('.'));
                chunks.Add((s, i, structured));
            }
        }
        // code spans
        var code = new List<(int s, int e)>();
        int cur = 0;
        while (cur < input.Length)
        {
            int open = input.IndexOf('`', cur);
            if (open < 0) break;
            int end = open;
            while (end < input.Length && input[end] == '`') end++;
            var delim = new string('`', end - open);
            int close = input.IndexOf(delim, end, StringComparison.Ordinal);
            if (close < 0) { code.Add((open, input.Length)); break; }
            code.Add((open, close + delim.Length));
            cur = close + delim.Length;
        }
        var result = new List<Tok>();
        int chunk = 0, ci = 0;
        foreach (Match m in WordPattern.Matches(input))
        {
            while (chunk + 1 < chunks.Count && chunks[chunk].e <= m.Index) chunk++;
            while (ci < code.Count && code[ci].e <= m.Index) ci++;
            bool inCode = ci < code.Count && code[ci].s < m.Index + m.Length;
            var key = Normalize(m.Value);
            bool nonAscii = !AsciiLower(key);
            result.Add(new Tok
            {
                Start = m.Index, Length = m.Length, Text = m.Value, Key = key,
                Phone = nonAscii ? "" : VocabularyPhonetics.Key(key),
                Literal = inCode || nonAscii || (chunk < chunks.Count && chunks[chunk].structured),
            });
        }
        return result;
    }

    static bool GapOk(string src, Tok a, Tok b)
    {
        var gap = src.Substring(a.End, b.Start - a.End);
        return gap.Length > 0 && gap.All(c => c == ' ' || c == '\t');
    }

    public string Correct(string input)
    {
        if (_terms.Count == 0 || string.IsNullOrEmpty(input)) return input;
        var tokens = Tokenize(input);
        if (tokens.Count == 0) return input;

        var prot = new List<(int start, int end, string[] words)>();
        for (int first = 0; first < tokens.Count; first++)
        {
            if (tokens[first].Literal) continue;
            var words = new List<string>();
            for (int last = first; last < Math.Min(tokens.Count, first + _maxSpan); last++)
            {
                if (tokens[last].Literal) break;
                if (last > first && !GapOk(input, tokens[last - 1], tokens[last])) break;
                words.Add(tokens[last].Key);
                if (_exact.Contains(string.Join(" ", words))) prot.Add((first, last + 1, words.ToArray()));
            }
        }

        var choices = new List<Proposal>[tokens.Count];
        for (int i = 0; i < tokens.Count; i++) choices[i] = new();

        for (int start = 0; start < tokens.Count; start++)
        {
            if (tokens[start].Literal) continue;
            var words = new List<string>();
            var wordPhones = new List<string>();
            for (int end = start; end < Math.Min(tokens.Count, start + _maxSpan); end++)
            {
                var token = tokens[end];
                if (token.Literal) break;
                if (end > start && !GapOk(input, tokens[end - 1], token)) break;
                words.Add(token.Key); wordPhones.Add(token.Phone);
                var phrase = string.Join(" ", words);
                if (_exact.Contains(phrase)) continue;
                if (words.Count == 1 && token.Key.Length < 4) continue;
                if (words.Count > 1)
                {
                    bool bad = false;
                    for (int k = start; k <= end; k++)
                        if (tokens[k].Key.Length == 1 && tokens[k].Text != tokens[k].Text.ToUpperInvariant()) { bad = true; break; }
                    if (bad) continue;
                }
                var key = string.Concat(words);
                if (key.Length < 4 || key.Length > 64) continue;
                var phone = VocabularyPhonetics.PhraseKeyFromCodes(wordPhones);
                var ids = CandidateIds(key, phone);
                var matches = new List<(int id, double cost, Policy policy)>();
                foreach (var id in ids)
                {
                    var pol = PolicyFor(words, wordPhones, _terms[id]);
                    var cost = Cost(words, wordPhones, key, phone, _terms[id], pol);
                    if (cost.HasValue) matches.Add((id, cost.Value, pol));
                }
                matches.Sort((x, y) => x.cost == y.cost ? string.CompareOrdinal(_terms[x.id].Text, _terms[y.id].Text) : x.cost.CompareTo(y.cost));
                if (matches.Count == 0) continue;
                var best = matches[0];
                if (!(best.cost < Threshold(best.policy))) continue;
                if (matches.Count > 1 && matches[1].cost - best.cost < 0.04) continue;
                var term = _terms[best.id];
                int s0 = start, e0 = end;
                bool blocked = false;
                foreach (var span in prot)
                {
                    if (!(span.start < e0 + 1 && span.end > s0)) continue;
                    if (span.start >= s0 && span.end <= e0 + 1 && term.Words.Length >= span.words.Length)
                    {
                        bool contained = false;
                        for (int off = 0; off <= term.Words.Length - span.words.Length; off++)
                            if (term.Words.Skip(off).Take(span.words.Length).SequenceEqual(span.words)) { contained = true; break; }
                        if (contained) continue;
                    }
                    blocked = true; break;
                }
                if (blocked) continue;
                if (words.Count == 1)
                {
                    int bestEdits = EditDistance(key, term.Key);
                    if (ids.Any(id => id != best.id && _terms[id].Words.Length == 1
                        && EditDistance(key, _terms[id].Key) <= bestEdits
                        && VocabularyPhonetics.Distance(phone, _terms[id].Phone) <= 0.5)) continue;
                }
                int rs = tokens[start].Start, rl = token.End - rs;
                var original = input.Substring(rs, rl);
                var replacement = original == original.ToUpperInvariant() ? term.Text.ToUpperInvariant() : term.Text;
                if (original == replacement) continue;
                choices[start].Add(new Proposal { End = end + 1, Start = rs, Length = rl, Replacement = replacement, Gain = (1 - best.cost) * term.Words.Length });
            }
        }

        var gains = new double[tokens.Count + 1];
        var selected = new Proposal?[tokens.Count];
        for (int i = tokens.Count - 1; i >= 0; i--)
        {
            gains[i] = gains[i + 1];
            foreach (var p in choices[i].OrderBy(p => p.End))
            {
                var g = p.Gain + gains[p.End];
                if (g > gains[i] + 0.000001) { gains[i] = g; selected[i] = p; }
            }
        }
        var edits = new List<Proposal>();
        int pos = 0;
        while (pos < tokens.Count)
        {
            if (selected[pos] is { } pr) { edits.Add(pr); pos = pr.End; } else pos++;
        }
        if (edits.Count == 0) return input;
        var sb = new StringBuilder(input);
        for (int i = edits.Count - 1; i >= 0; i--) { sb.Remove(edits[i].Start, edits[i].Length); sb.Insert(edits[i].Start, edits[i].Replacement); }
        return sb.ToString();
    }

    List<int> CandidateIds(string key, string phone)
    {
        var result = new SortedSet<int>();
        if (_phoneIndex.TryGetValue(phone, out var direct))
        {
            if (direct.Count > 128) return new();
            foreach (var d in direct) result.Add(d);
        }
        foreach (var g in Grams(key, false))
        {
            if (_gramIndex.TryGetValue(g, out var b) && b.Count <= 256) foreach (var x in b) result.Add(x);
            if (result.Count > 256) return new();
        }
        return result.ToList();
    }

    Policy PolicyFor(List<string> words, List<string> wordPhones, Term term)
    {
        if (words.Count != term.Words.Length || words.Count < 2 || term.Key.Length < 10) return Policy.Conservative;
        int exact = 0, strong = 0;
        for (int i = 0; i < words.Count; i++)
        {
            var s = words[i]; var t = term.Words[i];
            if (s == t) { exact++; strong++; }
            else
            {
                double spelling = (double)EditDistance(s, t) / Math.Max(s.Length, t.Length);
                double sound = VocabularyPhonetics.Distance(wordPhones[i], term.WordPhones[i]);
                if (spelling <= 0.2 && sound <= 0.35) strong++;
            }
        }
        bool anchored = exact > 0 && strong >= words.Count - 1;
        bool allClose = strong == words.Count && words[0][0] == term.Words[0][0];
        return anchored || allClose ? Policy.Balanced : Policy.Conservative;
    }

    double? Cost(List<string> words, List<string> wordPhones, string key, string phone, Term term, Policy policy)
    {
        if (term.Words.Length > 1 && words.Count > term.Words.Length)
            for (int s = 0; s <= words.Count - term.Words.Length; s++)
                if (words.Skip(s).Take(term.Words.Length).SequenceEqual(term.Words)) return null;
        int length = Math.Max(key.Length, term.Key.Length);
        if ((double)Math.Min(key.Length, term.Key.Length) / length < 0.65) return null;
        if (words.Count == 1 && _exact.Contains(key)) return null;
        if (words.Count != term.Words.Length && words.Any(_exact.Contains)) return null;
        if (policy == Policy.Conservative && key[0] != term.Key[0]) return null;
        if (words.Count == 1 && term.Key.Length <= 4) return null;
        int edits = EditDistance(key, term.Key);
        double spelling = (double)edits / length;
        if (spelling > 0.42) return null;
        double sound = key == term.Key ? 0 : VocabularyPhonetics.Distance(phone, term.Phone);
        if (words.Count == 1 && term.Words.Length == 1 && term.Key.Length >= 5 && key.Length >= 4
            && ((edits == 1 && term.Key.Length >= 7 && key.Length >= 6 && key.Length != term.Key.Length) || IsAdjacentTransposition(key, term.Key))
            && sound <= 0.5)
            sound = Math.Min(sound, PhoneticLimit(policy));
        if (sound > PhoneticLimit(policy)) return null;

        if (policy == Policy.Conservative && words.Count == 1 && sound == 0)
        {
            if (length <= 6 && edits > 1) return null;
            string Cons(string s) => new string(s.Where(c => "aeiouy".IndexOf(c) < 0).ToArray());
            if (Cons(key) == Cons(term.Key))
                if (edits > 1 || (key.Length == term.Key.Length && length <= 6)) return null;
        }
        if (policy == Policy.Conservative && words.Count == 1 && key.Length <= 5 && sound == 0)
            if (term.Key.Length <= 5 || term.Key.StartsWith(key, StringComparison.Ordinal)) return null;
        if (words.Count == term.Words.Length && words.Count > 1)
        {
            for (int i = 0; i < words.Count; i++)
            {
                var source = words[i]; var target = term.Words[i];
                if (source == target) continue;
                if (_exact.Contains(source)) return null;
                double ratio = (double)Math.Min(source.Length, target.Length) / Math.Max(source.Length, target.Length);
                double local = VocabularyPhonetics.Distance(wordPhones[i], term.WordPhones[i]);
                if (target.Length <= 3) { if (!(ratio >= 0.75 && local == 0)) return null; }
                else if (policy == Policy.Conservative && (ratio < 0.65 || local > 0.25)) return null;
            }
        }
        return 0.55 * spelling + 0.45 * sound + 0.012 * Math.Abs(words.Count - term.Words.Length);
    }

    static bool IsAdjacentTransposition(string a, string b)
    {
        if (a.Length != b.Length) return false;
        var ch = new List<int>();
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) ch.Add(i);
        if (ch.Count != 2 || ch[1] != ch[0] + 1) return false;
        return a[ch[0]] == b[ch[1]] && a[ch[1]] == b[ch[0]];
    }

    static HashSet<string> Grams(string w, bool bigrams)
    {
        var r = new HashSet<string>();
        int size = w.Length <= 4 ? 2 : 3;
        if (w.Length < size) return r;
        for (int i = 0; i + size <= w.Length; i++) r.Add(w.Substring(i, size));
        if (bigrams && w.Length > 4) for (int i = 0; i + 2 <= w.Length; i++) r.Add(w.Substring(i, 2));
        return r;
    }

    public static int EditDistance(string a, string b)
    {
        var before = new int[b.Length + 1];
        var prev = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;
        for (int i = 0; i < a.Length; i++)
        {
            var row = new int[b.Length + 1];
            row[0] = i + 1;
            for (int j = 0; j < b.Length; j++)
            {
                row[j + 1] = Math.Min(Math.Min(prev[j + 1] + 1, row[j] + 1), prev[j] + (a[i] == b[j] ? 0 : 1));
                if (i > 0 && j > 0 && a[i] == b[j - 1] && a[i - 1] == b[j]) row[j + 1] = Math.Min(row[j + 1], before[j - 1] + 1);
            }
            before = prev; prev = row;
        }
        return prev[b.Length];
    }
}
