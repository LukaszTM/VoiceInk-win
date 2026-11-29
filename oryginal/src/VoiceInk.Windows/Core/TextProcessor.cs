using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.Core;

public static class TextProcessor
{
    static readonly Regex StretchedFillers = new(
        @"(?<![\p{L}\p{N}])(?:u+h+m*|u+m+|e+r+m*|h+m+|m+h+m+|eee+|yyy+|yhm+)(?![\p{L}\p{N}])[,.]?\s*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex Annotations = new(
        @"\[(?:BLANK_AUDIO|MUSIC|NOISE|SILENCE)\]|\((?:music|silence|noise)\)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string StripAnnotations(string text) => Annotations.Replace(text, " ");

    /// <summary>Removes filler words from the supplied list (boundary aware) plus stretched variants (uuuh, hmmm) when the list has the defaults.</summary>
    public static string RemoveFillers(string text, IEnumerable<string> fillers)
    {
        var list = fillers.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => Regex.Escape(f.Trim())).ToList();
        if (list.Count > 0)
        {
            var rx = new Regex(@"(?<![\p{L}\p{N}])(?:" + string.Join("|", list) + @")(?![\p{L}\p{N}])[,.]?\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            text = rx.Replace(text, "");
            if (fillers.Any(f => f.Equals("um", StringComparison.OrdinalIgnoreCase) || f.Equals("uh", StringComparison.OrdinalIgnoreCase)))
                text = StretchedFillers.Replace(text, "");
        }
        return text;
    }

    public static string NormalizeSpaces(string text) => Regex.Replace(text, @"[ \t]{2,}", " ").Trim();

    /// <summary>Legacy entry point (kept for older callers): fillers + simple replacements from AppSettings.</summary>
    public static string Clean(string text, AppSettings s)
    {
        text = StripAnnotations(text);
        if (s.RemoveFillers) text = RemoveFillers(text, FillerWordManager.Words);
        foreach (var r in s.Replacements)
        {
            if (string.IsNullOrWhiteSpace(r.Original)) continue;
            var pattern = $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(r.Original.Trim())}(?![\p{{L}}\p{{N}}])";
            var repl = r.Replacement_;
            text = Regex.Replace(text, pattern, _ => repl, RegexOptions.IgnoreCase);
        }
        return NormalizeSpaces(text);
    }

    public static string StripReasoning(string text)
    {
        foreach (var tag in new[] { "thinking", "think", "reasoning" })
            text = Regex.Replace(text, $@"<{tag}>.*?</{tag}>", "", RegexOptions.Singleline);
        return text.Trim();
    }

    public static int CountWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        return text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
    }
}

/// <summary>Port of ParagraphFormatter: groups sentences into ~50 word paragraphs (max 4 significant sentences).</summary>
public static class ParagraphFormatter
{
    const int TargetWords = 50, MaxSentences = 4, MinSignificant = 4;
    static readonly Regex SentenceSplit = new(@"(?<=[.!?…。！？])\s+", RegexOptions.Compiled);

    static int Words(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    public static string Format(string text)
    {
        var sentences = SentenceSplit.Split(text.Trim()).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        if (sentences.Count == 0) return "";
        var sb = new StringBuilder();
        int i = 0;
        while (i < sentences.Count)
        {
            var chunk = new List<string>(); int words = 0, significant = 0;
            for (int k = i; k < sentences.Count; k++)
            {
                int w = Words(sentences[k]);
                chunk.Add(sentences[k]); words += w;
                if (w >= MinSignificant) significant++;
                if (words >= TargetWords) break;
            }
            var final = chunk;
            if (significant > MaxSentences)
            {
                final = new List<string>(); int counted = 0;
                foreach (var s in chunk)
                {
                    final.Add(s);
                    if (Words(s) >= MinSignificant && ++counted >= MaxSentences) break;
                }
            }
            if (final.Count == 0) break;
            if (sb.Length > 0) sb.Append("\n\n");
            sb.Append(string.Join(" ", final));
            i += final.Count;
        }
        return sb.ToString().Trim();
    }
}
