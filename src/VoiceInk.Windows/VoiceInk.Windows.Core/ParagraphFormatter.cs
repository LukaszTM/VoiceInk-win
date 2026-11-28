using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VoiceInk.Windows.Core;

public static class ParagraphFormatter
{
	private const int TargetWords = 50;

	private const int MaxSentences = 4;

	private const int MinSignificant = 4;

	private static readonly Regex SentenceSplit = new Regex("(?<=[.!?…。！？])\\s+", RegexOptions.Compiled);

	private static int Words(string s)
	{
		return s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
	}

	public static string Format(string text)
	{
		List<string> list = (from s in SentenceSplit.Split(text.Trim())
			select s.Trim() into s
			where s.Length > 0
			select s).ToList();
		if (list.Count == 0)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder();
		List<string> list3;
		for (int i = 0; i < list.Count; i += list3.Count)
		{
			List<string> list2 = new List<string>();
			int num = 0;
			int num2 = 0;
			for (int j = i; j < list.Count; j++)
			{
				int num3 = Words(list[j]);
				list2.Add(list[j]);
				num += num3;
				if (num3 >= 4)
				{
					num2++;
				}
				if (num >= 50)
				{
					break;
				}
			}
			list3 = list2;
			if (num2 > 4)
			{
				list3 = new List<string>();
				int num4 = 0;
				foreach (string item in list2)
				{
					list3.Add(item);
					if (Words(item) >= 4 && ++num4 >= 4)
					{
						break;
					}
				}
			}
			if (list3.Count == 0)
			{
				break;
			}
			if (stringBuilder.Length > 0)
			{
				stringBuilder.Append("\n\n");
			}
			stringBuilder.Append(string.Join(" ", list3));
		}
		return stringBuilder.ToString().Trim();
	}
}
