using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VoiceInk.Windows.Services;

public static class CorrectionDiff
{
	private static readonly Regex Tok = new Regex("\\S+", RegexOptions.Compiled);

	private static string Strip(string w)
	{
		return w.Trim('.', ',', ';', ':', '!', '?', '"', '“', '”', '(', ')', '[', ']', '…');
	}

	public static List<(string source, string destination)> Pairs(string original, string corrected)
	{
		string[] array = (from m in Tok.Matches(original)
			select m.Value).ToArray();
		string[] array2 = (from m in Tok.Matches(corrected)
			select m.Value).ToArray();
		List<(string, string)> result = new List<(string, string)>();
		if (array.Length == 0 || array2.Length == 0 || array.Length > 600 || array2.Length > 600)
		{
			return result;
		}
		string[] array3 = array.Select(Strip).ToArray();
		string[] array4 = array2.Select(Strip).ToArray();
		int[,] array5 = new int[array.Length + 1, array2.Length + 1];
		for (int num = array.Length - 1; num >= 0; num--)
		{
			for (int num2 = array2.Length - 1; num2 >= 0; num2--)
			{
				array5[num, num2] = ((array3[num] == array4[num2]) ? (array5[num + 1, num2 + 1] + 1) : Math.Max(array5[num + 1, num2], array5[num, num2 + 1]));
			}
		}
		int num3 = 0;
		int num4 = 0;
		List<string> src = new List<string>();
		List<string> dst = new List<string>();
		while (num3 < array.Length || num4 < array2.Length)
		{
			if (num3 < array.Length && num4 < array2.Length && array3[num3] == array4[num4])
			{
				Flush();
				num3++;
				num4++;
			}
			else if (num4 < array2.Length && (num3 >= array.Length || array5[num3, num4 + 1] >= array5[num3 + 1, num4]))
			{
				dst.Add(array2[num4]);
				num4++;
			}
			else
			{
				src.Add(array[num3]);
				num3++;
			}
		}
		Flush();
		return result;
		void Flush()
		{
			if (src.Count > 0 && dst.Count > 0)
			{
				string text = string.Join(" ", src.Select(Strip)).Trim();
				string text2 = string.Join(" ", dst.Select(Strip)).Trim();
				if (text.Length > 0 && text2.Length > 0)
				{
					result.Add((text, text2));
				}
			}
			src.Clear();
			dst.Clear();
		}
	}
}
