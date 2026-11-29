using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VoiceScr.Windows.Services;

public sealed class PhoneticVocabularyMatcher
{
	private enum Policy
	{
		Conservative,
		Balanced
	}

	private sealed class Term
	{
		public string Text = "";

		public string[] Words = Array.Empty<string>();

		public string Key = "";

		public string Phone = "";

		public string[] WordPhones = Array.Empty<string>();
	}

	private sealed class Tok
	{
		public int Start;

		public int Length;

		public string Text = "";

		public string Key = "";

		public string Phone = "";

		public bool Literal;

		public int End => Start + Length;
	}

	private sealed class Proposal
	{
		public int End;

		public int Start;

		public int Length;

		public string Replacement = "";

		public double Gain;
	}

	private readonly List<Term> _terms = new List<Term>();

	private readonly Dictionary<string, List<int>> _phoneIndex = new Dictionary<string, List<int>>();

	private readonly Dictionary<string, List<int>> _gramIndex = new Dictionary<string, List<int>>();

	private readonly HashSet<string> _exact = new HashSet<string>();

	private readonly int _maxSpan;

	private static readonly Regex WordPattern = new Regex("[\\p{L}\\p{M}\\p{N}]+(?:['’_-][\\p{L}\\p{M}\\p{N}]+)*", RegexOptions.Compiled);

	public int TermCount => _terms.Count;

	private static double Threshold(Policy p)
	{
		if (p != 0)
		{
			return 0.24;
		}
		return 0.19;
	}

	private static double PhoneticLimit(Policy p)
	{
		if (p != 0)
		{
			return 0.3;
		}
		return 0.18;
	}

	private static bool AsciiLower(string s)
	{
		foreach (char c in s)
		{
			if (c < 'a' || c > 'z')
			{
				return false;
			}
		}
		return true;
	}

	private static string Normalize(string w)
	{
		return w.Normalize(NormalizationForm.FormC).ToLowerInvariant();
	}

	public PhoneticVocabularyMatcher(IEnumerable<string> vocabulary)
	{
		HashSet<string> hashSet = new HashSet<string>();
		int num = 1;
		foreach (string item in vocabulary.Select((string v) => v.Trim()).OrderBy<string, string>((string v) => v, StringComparer.Ordinal))
		{
			string[] array = item.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Normalize).ToArray();
			if (array.Length == 0 || array.Length > 6 || array.Any((string w) => w.Length == 0 || !AsciiLower(w)))
			{
				continue;
			}
			_exact.Add(string.Join(" ", array));
			string text = string.Concat(array);
			if (text.Length < 3 || text.Length > 64 || !hashSet.Add(item))
			{
				continue;
			}
			string[] array2 = array.Select(VocabularyPhonetics.Key).ToArray();
			Term term = new Term
			{
				Text = item,
				Words = array,
				Key = text,
				WordPhones = array2,
				Phone = VocabularyPhonetics.PhraseKeyFromCodes(array2)
			};
			int count = _terms.Count;
			_terms.Add(term);
			if (!_phoneIndex.TryGetValue(term.Phone, out List<int> value))
			{
				value = (_phoneIndex[term.Phone] = new List<int>());
			}
			value.Add(count);
			foreach (string item2 in Grams(text, bigrams: true))
			{
				if (!_gramIndex.TryGetValue(item2, out List<int> value2))
				{
					value2 = (_gramIndex[item2] = new List<int>());
				}
				value2.Add(count);
			}
			num = Math.Max(num, array.Length);
		}
		_maxSpan = Math.Min(8, Math.Max(4, num + 1));
	}

	private static List<Tok> Tokenize(string input)
	{
		List<(int, int, bool)> list = new List<(int, int, bool)>();
		int i = 0;
		while (i < input.Length)
		{
			for (; i < input.Length && char.IsWhiteSpace(input[i]); i++)
			{
			}
			int num = i;
			for (; i < input.Length && !char.IsWhiteSpace(input[i]); i++)
			{
			}
			if (i > num)
			{
				string text = input.Substring(num, i - num);
				bool item = text.Any(char.IsDigit) || text.IndexOfAny("@/\\_=:+#<>*%|^~&".ToCharArray()) >= 0 || (text.Length > 1 && text.Substring(0, text.Length - 1).Contains('.'));
				list.Add((num, i, item));
			}
		}
		List<(int, int)> list2 = new List<(int, int)>();
		int num2 = 0;
		while (num2 < input.Length)
		{
			int num3 = input.IndexOf('`', num2);
			if (num3 < 0)
			{
				break;
			}
			int j;
			for (j = num3; j < input.Length && input[j] == '`'; j++)
			{
			}
			string text2 = new string('`', j - num3);
			int num4 = input.IndexOf(text2, j, StringComparison.Ordinal);
			if (num4 < 0)
			{
				list2.Add((num3, input.Length));
				break;
			}
			list2.Add((num3, num4 + text2.Length));
			num2 = num4 + text2.Length;
		}
		List<Tok> list3 = new List<Tok>();
		int k = 0;
		int l = 0;
		foreach (Match item2 in WordPattern.Matches(input))
		{
			for (; k + 1 < list.Count && list[k].Item2 <= item2.Index; k++)
			{
			}
			for (; l < list2.Count && list2[l].Item2 <= item2.Index; l++)
			{
			}
			bool flag = l < list2.Count && list2[l].Item1 < item2.Index + item2.Length;
			string text3 = Normalize(item2.Value);
			bool flag2 = !AsciiLower(text3);
			list3.Add(new Tok
			{
				Start = item2.Index,
				Length = item2.Length,
				Text = item2.Value,
				Key = text3,
				Phone = (flag2 ? "" : VocabularyPhonetics.Key(text3)),
				Literal = (flag || flag2 || (k < list.Count && list[k].Item3))
			});
		}
		return list3;
	}

	private static bool GapOk(string src, Tok a, Tok b)
	{
		string text = src.Substring(a.End, b.Start - a.End);
		if (text.Length > 0)
		{
			return text.All((char c) => c == ' ' || c == '\t');
		}
		return false;
	}

	public string Correct(string input)
	{
		if (_terms.Count == 0 || string.IsNullOrEmpty(input))
		{
			return input;
		}
		List<Tok> list = Tokenize(input);
		if (list.Count == 0)
		{
			return input;
		}
		List<(int, int, string[])> list2 = new List<(int, int, string[])>();
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i].Literal)
			{
				continue;
			}
			List<string> list3 = new List<string>();
			for (int j = i; j < Math.Min(list.Count, i + _maxSpan) && !list[j].Literal && (j <= i || GapOk(input, list[j - 1], list[j])); j++)
			{
				list3.Add(list[j].Key);
				if (_exact.Contains(string.Join(" ", list3)))
				{
					list2.Add((i, j + 1, list3.ToArray()));
				}
			}
		}
		List<Proposal>[] array = new List<Proposal>[list.Count];
		for (int k = 0; k < list.Count; k++)
		{
			array[k] = new List<Proposal>();
		}
		for (int l = 0; l < list.Count; l++)
		{
			if (list[l].Literal)
			{
				continue;
			}
			List<string> list4 = new List<string>();
			List<string> list5 = new List<string>();
			for (int m = l; m < Math.Min(list.Count, l + _maxSpan); m++)
			{
				Tok tok = list[m];
				if (tok.Literal || (m > l && !GapOk(input, list[m - 1], tok)))
				{
					break;
				}
				list4.Add(tok.Key);
				list5.Add(tok.Phone);
				string item = string.Join(" ", list4);
				if (_exact.Contains(item) || (list4.Count == 1 && tok.Key.Length < 4))
				{
					continue;
				}
				if (list4.Count > 1)
				{
					bool flag = false;
					for (int n = l; n <= m; n++)
					{
						if (list[n].Key.Length == 1 && list[n].Text != list[n].Text.ToUpperInvariant())
						{
							flag = true;
							break;
						}
					}
					if (flag)
					{
						continue;
					}
				}
				string key = string.Concat(list4);
				if (key.Length < 4 || key.Length > 64)
				{
					continue;
				}
				string phone = VocabularyPhonetics.PhraseKeyFromCodes(list5);
				List<int> list6 = CandidateIds(key, phone);
				List<(int, double, Policy)> list7 = new List<(int, double, Policy)>();
				foreach (int item2 in list6)
				{
					Policy policy = PolicyFor(list4, list5, _terms[item2]);
					double? num = Cost(list4, list5, key, phone, _terms[item2], policy);
					if (num.HasValue)
					{
						list7.Add((item2, num.Value, policy));
					}
				}
				list7.Sort(((int id, double cost, Policy policy) x, (int id, double cost, Policy policy) y) => (x.cost != y.cost) ? x.cost.CompareTo(y.cost) : string.CompareOrdinal(_terms[x.id].Text, _terms[y.id].Text));
				if (list7.Count == 0)
				{
					continue;
				}
				(int id, double cost, Policy policy) best = list7[0];
				if (!(best.cost < Threshold(best.policy)) || (list7.Count > 1 && list7[1].Item2 - best.cost < 0.04))
				{
					continue;
				}
				Term term = _terms[best.id];
				int num2 = l;
				int num3 = m;
				bool flag2 = false;
				foreach (var item3 in list2)
				{
					if (item3.Item1 >= num3 + 1 || item3.Item2 <= num2)
					{
						continue;
					}
					if (item3.Item1 >= num2 && item3.Item2 <= num3 + 1 && term.Words.Length >= item3.Item3.Length)
					{
						bool flag3 = false;
						for (int num4 = 0; num4 <= term.Words.Length - item3.Item3.Length; num4++)
						{
							if (term.Words.Skip(num4).Take(item3.Item3.Length).SequenceEqual(item3.Item3))
							{
								flag3 = true;
								break;
							}
						}
						if (flag3)
						{
							continue;
						}
					}
					flag2 = true;
					break;
				}
				if (flag2)
				{
					continue;
				}
				if (list4.Count == 1)
				{
					int bestEdits = EditDistance(key, term.Key);
					if (list6.Any((int id) => id != best.id && _terms[id].Words.Length == 1 && EditDistance(key, _terms[id].Key) <= bestEdits && VocabularyPhonetics.Distance(phone, _terms[id].Phone) <= 0.5))
					{
						continue;
					}
				}
				int start = list[l].Start;
				int length = tok.End - start;
				string text = input.Substring(start, length);
				string text2 = ((text == text.ToUpperInvariant()) ? term.Text.ToUpperInvariant() : term.Text);
				if (!(text == text2))
				{
					array[l].Add(new Proposal
					{
						End = m + 1,
						Start = start,
						Length = length,
						Replacement = text2,
						Gain = (1.0 - best.cost) * (double)term.Words.Length
					});
				}
			}
		}
		double[] array2 = new double[list.Count + 1];
		Proposal[] array3 = new Proposal[list.Count];
		for (int num5 = list.Count - 1; num5 >= 0; num5--)
		{
			array2[num5] = array2[num5 + 1];
			foreach (Proposal item4 in array[num5].OrderBy((Proposal p) => p.End))
			{
				double num6 = item4.Gain + array2[item4.End];
				if (num6 > array2[num5] + 1E-06)
				{
					array2[num5] = num6;
					array3[num5] = item4;
				}
			}
		}
		List<Proposal> list8 = new List<Proposal>();
		int num7 = 0;
		while (num7 < list.Count)
		{
			Proposal proposal = array3[num7];
			if (proposal != null)
			{
				list8.Add(proposal);
				num7 = proposal.End;
			}
			else
			{
				num7++;
			}
		}
		if (list8.Count == 0)
		{
			return input;
		}
		StringBuilder stringBuilder = new StringBuilder(input);
		for (int num8 = list8.Count - 1; num8 >= 0; num8--)
		{
			stringBuilder.Remove(list8[num8].Start, list8[num8].Length);
			stringBuilder.Insert(list8[num8].Start, list8[num8].Replacement);
		}
		return stringBuilder.ToString();
	}

	private List<int> CandidateIds(string key, string phone)
	{
		SortedSet<int> sortedSet = new SortedSet<int>();
		if (_phoneIndex.TryGetValue(phone, out List<int> value))
		{
			if (value.Count > 128)
			{
				return new List<int>();
			}
			foreach (int item in value)
			{
				sortedSet.Add(item);
			}
		}
		foreach (string item2 in Grams(key, bigrams: false))
		{
			if (_gramIndex.TryGetValue(item2, out List<int> value2) && value2.Count <= 256)
			{
				foreach (int item3 in value2)
				{
					sortedSet.Add(item3);
				}
			}
			if (sortedSet.Count > 256)
			{
				return new List<int>();
			}
		}
		return sortedSet.ToList();
	}

	private Policy PolicyFor(List<string> words, List<string> wordPhones, Term term)
	{
		if (words.Count != term.Words.Length || words.Count < 2 || term.Key.Length < 10)
		{
			return Policy.Conservative;
		}
		int num = 0;
		int num2 = 0;
		for (int i = 0; i < words.Count; i++)
		{
			string text = words[i];
			string text2 = term.Words[i];
			if (text == text2)
			{
				num++;
				num2++;
				continue;
			}
			double num3 = (double)EditDistance(text, text2) / (double)Math.Max(text.Length, text2.Length);
			double num4 = VocabularyPhonetics.Distance(wordPhones[i], term.WordPhones[i]);
			if (num3 <= 0.2 && num4 <= 0.35)
			{
				num2++;
			}
		}
		bool flag = num > 0 && num2 >= words.Count - 1;
		bool flag2 = num2 == words.Count && words[0][0] == term.Words[0][0];
		if (!(flag || flag2))
		{
			return Policy.Conservative;
		}
		return Policy.Balanced;
	}

	private double? Cost(List<string> words, List<string> wordPhones, string key, string phone, Term term, Policy policy)
	{
		if (term.Words.Length > 1 && words.Count > term.Words.Length)
		{
			for (int i = 0; i <= words.Count - term.Words.Length; i++)
			{
				if (words.Skip(i).Take(term.Words.Length).SequenceEqual(term.Words))
				{
					return null;
				}
			}
		}
		int num = Math.Max(key.Length, term.Key.Length);
		if ((double)Math.Min(key.Length, term.Key.Length) / (double)num < 0.65)
		{
			return null;
		}
		if (words.Count == 1 && _exact.Contains(key))
		{
			return null;
		}
		if (words.Count != term.Words.Length && words.Any(_exact.Contains))
		{
			return null;
		}
		if (policy == Policy.Conservative && key[0] != term.Key[0])
		{
			return null;
		}
		if (words.Count == 1 && term.Key.Length <= 4)
		{
			return null;
		}
		int num2 = EditDistance(key, term.Key);
		double num3 = (double)num2 / (double)num;
		if (num3 > 0.42)
		{
			return null;
		}
		double num4 = ((key == term.Key) ? 0.0 : VocabularyPhonetics.Distance(phone, term.Phone));
		if (words.Count == 1 && term.Words.Length == 1 && term.Key.Length >= 5 && key.Length >= 4 && ((num2 == 1 && term.Key.Length >= 7 && key.Length >= 6 && key.Length != term.Key.Length) || IsAdjacentTransposition(key, term.Key)) && num4 <= 0.5)
		{
			num4 = Math.Min(num4, PhoneticLimit(policy));
		}
		if (num4 > PhoneticLimit(policy))
		{
			return null;
		}
		if (policy == Policy.Conservative && words.Count == 1 && num4 == 0.0)
		{
			if (num <= 6 && num2 > 1)
			{
				return null;
			}
			if (Cons(key) == Cons(term.Key) && (num2 > 1 || (key.Length == term.Key.Length && num <= 6)))
			{
				return null;
			}
		}
		if (policy == Policy.Conservative && words.Count == 1 && key.Length <= 5 && num4 == 0.0 && (term.Key.Length <= 5 || term.Key.StartsWith(key, StringComparison.Ordinal)))
		{
			return null;
		}
		if (words.Count == term.Words.Length && words.Count > 1)
		{
			for (int j = 0; j < words.Count; j++)
			{
				string text = words[j];
				string text2 = term.Words[j];
				if (text == text2)
				{
					continue;
				}
				if (_exact.Contains(text))
				{
					return null;
				}
				double num5 = (double)Math.Min(text.Length, text2.Length) / (double)Math.Max(text.Length, text2.Length);
				double num6 = VocabularyPhonetics.Distance(wordPhones[j], term.WordPhones[j]);
				if (text2.Length <= 3)
				{
					if (!(num5 >= 0.75) || num6 != 0.0)
					{
						return null;
					}
				}
				else if (policy == Policy.Conservative && (num5 < 0.65 || num6 > 0.25))
				{
					return null;
				}
			}
		}
		return 0.55 * num3 + 0.45 * num4 + 0.012 * (double)Math.Abs(words.Count - term.Words.Length);
		static string Cons(string s)
		{
			return new string(s.Where((char c) => "aeiouy".IndexOf(c) < 0).ToArray());
		}
	}

	private static bool IsAdjacentTransposition(string a, string b)
	{
		if (a.Length != b.Length)
		{
			return false;
		}
		List<int> list = new List<int>();
		for (int i = 0; i < a.Length; i++)
		{
			if (a[i] != b[i])
			{
				list.Add(i);
			}
		}
		if (list.Count != 2 || list[1] != list[0] + 1)
		{
			return false;
		}
		if (a[list[0]] == b[list[1]])
		{
			return a[list[1]] == b[list[0]];
		}
		return false;
	}

	private static HashSet<string> Grams(string w, bool bigrams)
	{
		HashSet<string> hashSet = new HashSet<string>();
		int num = ((w.Length <= 4) ? 2 : 3);
		if (w.Length < num)
		{
			return hashSet;
		}
		for (int i = 0; i + num <= w.Length; i++)
		{
			hashSet.Add(w.Substring(i, num));
		}
		if (bigrams && w.Length > 4)
		{
			for (int j = 0; j + 2 <= w.Length; j++)
			{
				hashSet.Add(w.Substring(j, 2));
			}
		}
		return hashSet;
	}

	public static int EditDistance(string a, string b)
	{
		int[] array = new int[b.Length + 1];
		int[] array2 = new int[b.Length + 1];
		for (int i = 0; i <= b.Length; i++)
		{
			array2[i] = i;
		}
		for (int j = 0; j < a.Length; j++)
		{
			int[] array3 = new int[b.Length + 1];
			array3[0] = j + 1;
			for (int k = 0; k < b.Length; k++)
			{
				array3[k + 1] = Math.Min(Math.Min(array2[k + 1] + 1, array3[k] + 1), array2[k] + ((a[j] != b[k]) ? 1 : 0));
				if (j > 0 && k > 0 && a[j] == b[k - 1] && a[j - 1] == b[k])
				{
					array3[k + 1] = Math.Min(array3[k + 1], array[k - 1] + 1);
				}
			}
			array = array2;
			array2 = array3;
		}
		return array2[b.Length];
	}
}
