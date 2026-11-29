using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace VoiceScr.Windows.Services;

public static class VocabularyPhonetics
{
	private static bool IsAsciiLower(string s)
	{
		foreach (char c in s)
		{
			if (c < 'a' || c > 'z')
			{
				return false;
			}
		}
		return s.Length > 0;
	}

	public static string Key(string word)
	{
		string text = word.ToLowerInvariant();
		if (!IsAsciiLower(text))
		{
			return "";
		}
		string a = text;
		int num = 0;
		StringBuilder stringBuilder = new StringBuilder();
		bool flag;
		switch ((a.Length >= 2) ? a.Substring(0, 2) : a)
		{
		case "kn":
		case "gn":
		case "pn":
		case "wr":
		case "ae":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			num = 1;
		}
		while (num < a.Length)
		{
			char c2 = a[num];
			char c3 = At(num - 1);
			char c4 = At(num + 1);
			if (c2 == c3 && c2 != 'c')
			{
				num++;
				continue;
			}
			switch (c2)
			{
			case 'a':
			case 'e':
			case 'i':
			case 'o':
			case 'u':
				if (num == 0)
				{
					stringBuilder.Append('A');
				}
				break;
			case 'b':
				stringBuilder.Append('P');
				break;
			case 'c':
				if (c4 == 'h')
				{
					stringBuilder.Append(Begins("chae", num) ? 'K' : 'X');
					num++;
					break;
				}
				if (Begins("cia", num) || Begins("cio", num))
				{
					stringBuilder.Append('X');
					num += 2;
					break;
				}
				if ("eiy".IndexOf(c4) >= 0)
				{
					stringBuilder.Append('S');
					break;
				}
				stringBuilder.Append('K');
				if (c4 == 'k' || c4 == 'q' || c4 == 'c')
				{
					num++;
				}
				break;
			case 'd':
				if (c4 == 'g' && "eiy".IndexOf(At(num + 2)) >= 0)
				{
					stringBuilder.Append('J');
					num += 2;
				}
				else
				{
					stringBuilder.Append('T');
				}
				break;
			case 'f':
				stringBuilder.Append('F');
				break;
			case 'g':
				if (c4 == 'n' && num + 2 == a.Length)
				{
					break;
				}
				if (c4 == 'h')
				{
					if (num > 0 && Vowel(c3) && num + 2 < a.Length && At(num + 2) == 't')
					{
						stringBuilder.Append('F');
					}
					else if (num == 0)
					{
						stringBuilder.Append((At(num + 2) == 'i') ? 'J' : 'K');
					}
					num++;
				}
				else
				{
					stringBuilder.Append(("eiy".IndexOf(c4) >= 0) ? 'J' : 'K');
				}
				break;
			case 'h':
				if ((num == 0 || Vowel(c3)) && Vowel(c4))
				{
					stringBuilder.Append('H');
				}
				break;
			case 'j':
				stringBuilder.Append('J');
				break;
			case 'k':
				if (c3 != 'c')
				{
					stringBuilder.Append('K');
				}
				break;
			case 'l':
				stringBuilder.Append('L');
				break;
			case 'm':
				stringBuilder.Append('M');
				break;
			case 'n':
				stringBuilder.Append('N');
				break;
			case 'p':
				if (c4 == 'h')
				{
					stringBuilder.Append('F');
					num++;
				}
				else
				{
					stringBuilder.Append('P');
				}
				break;
			case 'q':
				stringBuilder.Append('K');
				break;
			case 'r':
				stringBuilder.Append('R');
				break;
			case 's':
				if (c4 == 'h')
				{
					stringBuilder.Append('X');
					num++;
				}
				else if (Begins("sio", num) || Begins("sia", num))
				{
					stringBuilder.Append('X');
					num += 2;
				}
				else if (c4 == 'c')
				{
					stringBuilder.Append(("eiy".IndexOf(At(num + 2)) >= 0) ? "S" : "SK");
					num++;
				}
				else
				{
					stringBuilder.Append('S');
				}
				break;
			case 't':
				if (c4 == 'h')
				{
					stringBuilder.Append('0');
					num++;
				}
				else if (Begins("tio", num) || Begins("tia", num))
				{
					stringBuilder.Append('X');
					num += 2;
				}
				else if (!Begins("tch", num))
				{
					stringBuilder.Append('T');
				}
				break;
			case 'v':
				stringBuilder.Append('F');
				break;
			case 'w':
			case 'y':
				if (Vowel(c4))
				{
					stringBuilder.Append(char.ToUpperInvariant(c2));
				}
				break;
			case 'x':
				stringBuilder.Append((num == 0) ? "S" : "KS");
				break;
			case 'z':
				stringBuilder.Append('S');
				break;
			}
			num++;
		}
		return Collapse(stringBuilder.ToString());
		char At(int i)
		{
			if (i < 0 || i >= a.Length)
			{
				return ' ';
			}
			return a[i];
		}
		bool Begins(string v, int i)
		{
			if (i + v.Length <= a.Length)
			{
				return string.CompareOrdinal(a, i, v, 0, v.Length) == 0;
			}
			return false;
		}
		static bool Vowel(char c)
		{
			return "aeiouy".IndexOf(c) >= 0;
		}
	}

	public static string PhraseKeyFromCodes(IEnumerable<string> codes)
	{
		return Collapse(string.Concat(codes));
	}

	public static string PhraseKey(IEnumerable<string> words)
	{
		return PhraseKeyFromCodes(words.Select(Key));
	}

	private static string Collapse(string v)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in v)
		{
			if (stringBuilder.Length != 0)
			{
				if (stringBuilder[stringBuilder.Length - 1] == c)
				{
					continue;
				}
			}
			stringBuilder.Append(c);
		}
		return stringBuilder.ToString();
	}

	public static double Distance(string lhs, string rhs)
	{
		if (lhs.Length == 0 || rhs.Length == 0)
		{
			return (!(lhs == rhs)) ? 1 : 0;
		}
		double[] array = new double[rhs.Length + 1];
		for (int i = 0; i <= rhs.Length; i++)
		{
			array[i] = i;
		}
		for (int j = 0; j < lhs.Length; j++)
		{
			double[] array2 = new double[rhs.Length + 1];
			array2[0] = j + 1;
			for (int k = 0; k < rhs.Length; k++)
			{
				char c = lhs[j];
				char c2 = rhs[k];
				double num = ((c != c2) ? (((c != 'S' || c2 != 'X') && (c != 'X' || c2 != 'S')) ? (((c != 'J' || c2 != 'X') && (c != 'X' || c2 != 'J') && (c != 'T' || c2 != '0') && (c != '0' || c2 != 'T')) ? 1.0 : 0.5) : 0.25) : 0.0);
				array2[k + 1] = Math.Min(Math.Min(array[k + 1] + 1.0, array2[k] + 1.0), array[k] + num);
			}
			array = array2;
		}
		return array[rhs.Length] / (double)Math.Max(lhs.Length, rhs.Length);
	}
}
