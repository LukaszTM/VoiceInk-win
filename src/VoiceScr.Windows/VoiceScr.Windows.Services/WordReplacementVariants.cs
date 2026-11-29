using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace VoiceScr.Windows.Services;

public static class WordReplacementVariants
{
	public static List<string> Parse(string text)
	{
		return Dedup(from s in (text ?? "").Split(',')
			select s.Trim().Normalize(NormalizationForm.FormC));
	}

	public static string Serialize(IEnumerable<string> variants)
	{
		return string.Join(", ", Dedup(variants));
	}

	public static string Key(string text)
	{
		return (text ?? "").Trim().Normalize(NormalizationForm.FormC).ToLowerInvariant();
	}

	public static string DestinationKey(string text)
	{
		return (text ?? "").Trim().Normalize(NormalizationForm.FormC);
	}

	private static List<string> Dedup(IEnumerable<string> v)
	{
		HashSet<string> hashSet = new HashSet<string>();
		List<string> list = new List<string>();
		foreach (string item in v)
		{
			string text = item.Trim().Normalize(NormalizationForm.FormC);
			if (text.Length != 0 && hashSet.Add(Key(text)))
			{
				list.Add(text);
			}
		}
		return list;
	}

	public static bool WouldCreateCycle(IEnumerable<(string source, string destination)> newEdges, IEnumerable<(string original, string replacement)> records)
	{
		Dictionary<string, HashSet<string>> graph = new Dictionary<string, HashSet<string>>();
		foreach (var record in records)
		{
			string item = record.original;
			string text = Key(record.replacement);
			if (text.Length == 0)
			{
				continue;
			}
			foreach (string item4 in Parse(item))
			{
				string text2 = Key(item4);
				if (text2.Length != 0 && !(text2 == text))
				{
					if (!graph.TryGetValue(text2, out HashSet<string> value))
					{
						value = (graph[text2] = new HashSet<string>());
					}
					value.Add(text);
				}
			}
		}
		foreach (var newEdge in newEdges)
		{
			string item2 = newEdge.source;
			string item3 = newEdge.destination;
			string text3 = Key(item2);
			string text4 = Key(item3);
			if (text3.Length == 0 || text4.Length == 0)
			{
				return true;
			}
			if (text3 == text4)
			{
				graph.Remove(text3);
				continue;
			}
			graph.TryGetValue(text3, out HashSet<string> value2);
			graph[text3] = new HashSet<string> { text4 };
			if (!Reach(text3, text4))
			{
				continue;
			}
			if (value2 != null)
			{
				graph[text3] = value2;
			}
			else
			{
				graph.Remove(text3);
			}
			return true;
		}
		return false;
		bool Reach(string target, string start)
		{
			Stack<string> stack = new Stack<string>();
			stack.Push(start);
			HashSet<string> hashSet2 = new HashSet<string>();
			while (stack.Count > 0)
			{
				string text5 = stack.Pop();
				if (hashSet2.Add(text5))
				{
					if (text5 == target)
					{
						return true;
					}
					if (graph.TryGetValue(text5, out HashSet<string> value3))
					{
						foreach (string item5 in value3)
						{
							stack.Push(item5);
						}
					}
				}
			}
			return false;
		}
	}
}
