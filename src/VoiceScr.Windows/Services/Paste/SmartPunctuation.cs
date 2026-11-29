using System;
using System.Linq;

namespace VoiceScr.Windows.Services;

/// <summary>Port of VoiceInk's SmartPunctuation: adjusts only the inserted text (spacing, capitalization, doubled periods) given the text around the caret.</summary>
public static class SmartPunctuation
{
    static bool Typo(char c) => c < 128 || char.IsWhiteSpace(c) || char.IsPunctuation(c);
    static bool IsNewline(char c) => c == '\n' || c == '\r';
    static bool LetterOrNumber(char c) => char.IsLetterOrDigit(c);
    static bool IsOpening(char c) => "([{“‘«「『（【".Contains(c);
    static bool IsClosing(char c) => ".,;:!?)]}”’»、。，；：！？）」』】".Contains(c);

    public static string Adjusted(string text, string before, string after)
    {
        if (!text.All(Typo) || !before.All(Typo) || !after.All(Typo)) return text;
        string core = text.Trim(' ', '\t');
        if (core.Length == 0 || text.Any(c => IsNewline(c) || c == '\t')
            || core.Any(c => "`{}\\".Contains(c)) || core.Contains('@') || ContainsStructuredToken(core)) return text;

        char? left = before.Length > 0 ? before[^1] : null;
        char? right = after.Length > 0 ? after[0] : null;
        if (left is char l0 && right is char r0 && LetterOrNumber(l0) && LetterOrNumber(r0)) return " " + core + " ";

        string result = AdjustedCapitalization(core, before);
        string following = after.TrimStart();
        bool sameLine = !after.TakeWhile(char.IsWhiteSpace).Any(IsNewline);
        if (sameLine && result.Length > 0 && following.Length > 0)
        {
            char last = result[^1], next = following[0];
            if (".,;:!?。！？".Contains(last) && last == next
                && !result.EndsWith(new string(last, 2)) && !following.StartsWith(new string(last, 2)))
                result = result[..^1];
            else if (((char.IsLetter(next) && !char.IsUpper(next)) || ",;:!?、，；：！？".Contains(next)) && CanRemovePeriod(result))
                result = result[..^1];
        }
        if (result.Length == 0) return text;

        string prefix = new(text.TakeWhile(char.IsWhiteSpace).ToArray());
        string suffix = new(text.Reverse().TakeWhile(char.IsWhiteSpace).Reverse().ToArray());
        if (before.Length > 0 && char.IsWhiteSpace(before[^1])) prefix = "";
        if (after.Length > 0 && (char.IsWhiteSpace(after[0]) || IsClosing(after[0]))) suffix = "";
        if (left is char lc)
        {
            if (IsOpening(lc)) prefix = "";
            else if (prefix.Length == 0 && NeedsSpace(lc, result[0])) prefix = " ";
        }
        if (right is char rc && suffix.Length == 0 && NeedsSpace(result[^1], rc)) suffix = " ";
        return prefix + result + suffix;
    }

    /// <summary>True if the caret sits at the start of a sentence (given the text before it).</summary>
    public static bool StartsSentence(string before)
    {
        string left = before.TrimEnd(' ', '\t');
        return left.Length == 0 || IsNewline(left[^1]) || "!?。！？".Contains(left[^1]) || (left.EndsWith('.') && CanRemovePeriod(left));
    }

    static string AdjustedCapitalization(string text, string before)
    {
        if (text.Length == 0 || !char.IsLetter(text[0])) return text;
        string token = new(text.TakeWhile(c => char.IsLetter(c) || c == '\'' || c == '’').ToArray());
        if (token.Skip(1).Any(char.IsUpper) || token == "I" || token.StartsWith("I'") || token.StartsWith("I’")) return text;
        bool startsSentence = StartsSentence(before);
        if (startsSentence && char.IsLower(text[0])) return char.ToUpperInvariant(text[0]) + text[1..];
        string left = before.TrimEnd(' ', '\t');
        if (startsSentence || !char.IsUpper(text[0]) || left.Length == 0 || !LetterOrNumber(left[^1])) return text;
        return char.ToLowerInvariant(text[0]) + text[1..];
    }

    static bool CanRemovePeriod(string text)
    {
        if (text.EndsWith("。")) return !text.EndsWith("。。") && text.Length > 1 && char.IsLetter(text[^2]);
        if (!text.EndsWith('.') || text.EndsWith("..")) return false;
        string token = text[..^1].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
        if (token.Length <= 1 || !token.All(char.IsLetter)) return false;
        return !token.All(char.IsUpper);
    }

    static bool NeedsSpace(char left, char right)
    {
        if (char.IsWhiteSpace(left) || char.IsWhiteSpace(right) || IsOpening(left) || IsClosing(right)) return false;
        return (LetterOrNumber(left) || IsClosing(left)) && LetterOrNumber(right);
    }

    static bool ContainsStructuredToken(string text)
        => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
               .Any(t => t.Contains('/') || t.Trim(t.Where(char.IsPunctuation).Distinct().ToArray()).Contains('.'));
}
