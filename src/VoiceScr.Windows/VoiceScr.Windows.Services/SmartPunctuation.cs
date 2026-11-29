using System;
using System.Linq;

namespace VoiceScr.Windows.Services;

public static class SmartPunctuation
{
	private static bool Typo(char c)
	{
		if (c >= '\u0080' && !char.IsWhiteSpace(c))
		{
			return char.IsPunctuation(c);
		}
		return true;
	}

	private static bool IsNewline(char c)
	{
		if (c != '\n')
		{
			return c == '\r';
		}
		return true;
	}

	private static bool LetterOrNumber(char c)
	{
		return char.IsLetterOrDigit(c);
	}

	private static bool IsOpening(char c)
	{
		return "([{“‘«「『（【".Contains(c);
	}

	private static bool IsClosing(char c)
	{
		return ".,;:!?)]}”’»、。，；：！？）」』】".Contains(c);
	}

	public static string Adjusted(string text, string before, string after)
	{
		if (!text.All(Typo) || !before.All(Typo) || !after.All(Typo))
		{
			return text;
		}
		string text2 = text.Trim(' ', '\t');
		if (text2.Length == 0 || text.Any((char c) => IsNewline(c) || c == '\t') || text2.Any((char c) => "`{}\\".Contains(c)) || text2.Contains('@') || ContainsStructuredToken(text2))
		{
			return text;
		}
		char? obj;
		if (before.Length <= 0)
		{
			obj = null;
		}
		else
		{
			obj = before[before.Length - 1];
		}
		char? c2 = obj;
		char? c3 = ((after.Length > 0) ? new char?(after[0]) : null);
		if (c2.HasValue)
		{
			char valueOrDefault = c2.GetValueOrDefault();
			if (c3.HasValue)
			{
				char valueOrDefault2 = c3.GetValueOrDefault();
				if (LetterOrNumber(valueOrDefault) && LetterOrNumber(valueOrDefault2))
				{
					return " " + text2 + " ";
				}
			}
		}
		string text3 = AdjustedCapitalization(text2, before);
		string text4 = after.TrimStart();
		if (!after.TakeWhile(char.IsWhiteSpace).Any(IsNewline) && text3.Length > 0 && text4.Length > 0)
		{
			string text5 = text3;
			char c4 = text5[text5.Length - 1];
			char c5 = text4[0];
			if (".,;:!?。！？".Contains(c4) && c4 == c5 && !text3.EndsWith(new string(c4, 2)) && !text4.StartsWith(new string(c4, 2)))
			{
				string text6 = text3;
				text3 = text6.Substring(0, text6.Length - 1);
			}
			else if (((char.IsLetter(c5) && !char.IsUpper(c5)) || ",;:!?、，；：！？".Contains(c5)) && CanRemovePeriod(text3))
			{
				string text6 = text3;
				text3 = text6.Substring(0, text6.Length - 1);
			}
		}
		if (text3.Length == 0)
		{
			return text;
		}
		string text7 = new string(text.TakeWhile(char.IsWhiteSpace).ToArray());
		string text8 = new string(text.Reverse().TakeWhile(char.IsWhiteSpace).Reverse()
			.ToArray());
		if (before.Length > 0)
		{
			if (char.IsWhiteSpace(before[before.Length - 1]))
			{
				text7 = "";
			}
		}
		if (after.Length > 0 && (char.IsWhiteSpace(after[0]) || IsClosing(after[0])))
		{
			text8 = "";
		}
		if (c2.HasValue)
		{
			char valueOrDefault3 = c2.GetValueOrDefault();
			if (IsOpening(valueOrDefault3))
			{
				text7 = "";
			}
			else if (text7.Length == 0 && NeedsSpace(valueOrDefault3, text3[0]))
			{
				text7 = " ";
			}
		}
		if (c3.HasValue)
		{
			char valueOrDefault4 = c3.GetValueOrDefault();
			if (text8.Length == 0)
			{
				string text9 = text3;
				if (NeedsSpace(text9[text9.Length - 1], valueOrDefault4))
				{
					text8 = " ";
				}
			}
		}
		return text7 + text3 + text8;
	}

	public static bool StartsSentence(string before)
	{
		string text = before.TrimEnd(' ', '\t');
		if (text.Length != 0)
		{
			if (!IsNewline(text[text.Length - 1]))
			{
				if (!"!?。！？".Contains(text[text.Length - 1]))
				{
					if (text.EndsWith('.'))
					{
						return CanRemovePeriod(text);
					}
					return false;
				}
			}
		}
		return true;
	}

	private static string AdjustedCapitalization(string text, string before)
	{
		if (text.Length == 0 || !char.IsLetter(text[0]))
		{
			return text;
		}
		string text2 = new string(text.TakeWhile((char c) => char.IsLetter(c) || c == '\'' || c == '’').ToArray());
		if (text2.Skip(1).Any(char.IsUpper) || text2 == "I" || text2.StartsWith("I'") || text2.StartsWith("I’"))
		{
			return text;
		}
		bool flag = StartsSentence(before);
		char reference;
		if (flag && char.IsLower(text[0]))
		{
			reference = char.ToUpperInvariant(text[0]);
			ReadOnlySpan<char> readOnlySpan = new ReadOnlySpan<char>(ref reference);
			string text3 = text;
			return string.Concat(readOnlySpan, text3.Substring(1, text3.Length - 1));
		}
		string text4 = before.TrimEnd(' ', '\t');
		if (!flag && char.IsUpper(text[0]) && text4.Length != 0)
		{
			if (LetterOrNumber(text4[text4.Length - 1]))
			{
				reference = char.ToLowerInvariant(text[0]);
				ReadOnlySpan<char> readOnlySpan2 = new ReadOnlySpan<char>(ref reference);
				string text3 = text;
				return string.Concat(readOnlySpan2, text3.Substring(1, text3.Length - 1));
			}
		}
		return text;
	}

	private static bool CanRemovePeriod(string text)
	{
		if (text.EndsWith("。"))
		{
			if (!text.EndsWith("。。") && text.Length > 1)
			{
				return char.IsLetter(text[text.Length - 2]);
			}
			return false;
		}
		if (!text.EndsWith('.') || text.EndsWith(".."))
		{
			return false;
		}
		string text2 = text.Substring(0, text.Length - 1).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
		if (text2.Length <= 1 || !text2.All(char.IsLetter))
		{
			return false;
		}
		return !text2.All(char.IsUpper);
	}

	private static bool NeedsSpace(char left, char right)
	{
		if (char.IsWhiteSpace(left) || char.IsWhiteSpace(right) || IsOpening(left) || IsClosing(right))
		{
			return false;
		}
		if (LetterOrNumber(left) || IsClosing(left))
		{
			return LetterOrNumber(right);
		}
		return false;
	}

	private static bool ContainsStructuredToken(string text)
	{
		return text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Any((string t) => t.Contains('/') || t.Trim(t.Where(char.IsPunctuation).Distinct().ToArray()).Contains('.'));
	}
}
