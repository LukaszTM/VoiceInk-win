using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace VoiceScr.Windows.Services;

public static class AutoLearnLocalReviewPolicy
{
	public const int MaximumWords = 3;

	public const int MaximumChars = 64;

	private static readonly Dictionary<string, string[]> Informal = new Dictionary<string, string[]>
	{
		["wanna"] = new string[2] { "want", "to" },
		["gonna"] = new string[2] { "going", "to" },
		["gotta"] = new string[2] { "got", "to" },
		["kinda"] = new string[2] { "kind", "of" },
		["sorta"] = new string[2] { "sort", "of" },
		["lemme"] = new string[2] { "let", "me" },
		["gimme"] = new string[2] { "give", "me" },
		["dunno"] = new string[3] { "do", "not", "know" },
		["ain't"] = new string[2] { "am", "not" },
		["y'all"] = new string[2] { "you", "all" },
		["cause"] = new string[1] { "because" },
		["'cause"] = new string[1] { "because" },
		["shoulda"] = new string[2] { "should", "have" },
		["woulda"] = new string[2] { "would", "have" },
		["coulda"] = new string[2] { "could", "have" },
		["musta"] = new string[2] { "must", "have" },
		["oughta"] = new string[2] { "ought", "to" },
		["hafta"] = new string[2] { "have", "to" },
		["lotta"] = new string[2] { "lot", "of" },
		["outta"] = new string[2] { "out", "of" }
	};

	private static readonly HashSet<string> FunctionWords = new HashSet<string>("a an the is was were am are be been being do does did have has had can could shall should will would may might must and or but if of to in on at for from with by as it its this that these those i me my we us our you your he him his she her they them their not no yes which who where when why how there here because although unless since until while whether i'm i've i'll i'd you're you've you'll you'd he's he'll he'd she's she'll she'd it's it'll it'd we're we've we'll we'd they're they've they'll they'd isn't aren't wasn't weren't hasn't haven't hadn't doesn't don't didn't can't couldn't shouldn't wouldn't won't mustn't shan't there's that's who's what's let's too than then cannot".Split(' ', StringSplitOptions.RemoveEmptyEntries));

	private static readonly string[][] Irregular = new string[30][]
	{
		new string[2] { "child", "children" },
		new string[2] { "person", "people" },
		new string[2] { "man", "men" },
		new string[2] { "woman", "women" },
		new string[2] { "mouse", "mice" },
		new string[2] { "goose", "geese" },
		new string[2] { "tooth", "teeth" },
		new string[2] { "foot", "feet" },
		new string[2] { "criterion", "criteria" },
		new string[2] { "analysis", "analyses" },
		new string[2] { "leaf", "leaves" },
		new string[2] { "life", "lives" },
		new string[4] { "go", "goes", "went", "gone" },
		new string[3] { "run", "runs", "ran" },
		new string[4] { "write", "writes", "wrote", "written" },
		new string[4] { "see", "sees", "saw", "seen" },
		new string[4] { "take", "takes", "took", "taken" },
		new string[3] { "buy", "buys", "bought" },
		new string[3] { "teach", "teaches", "taught" },
		new string[3] { "think", "thinks", "thought" },
		new string[3] { "feel", "feels", "felt" },
		new string[4] { "do", "does", "did", "done" },
		new string[3] { "have", "has", "had" },
		new string[7] { "be", "am", "is", "are", "was", "were", "been" },
		new string[3] { "come", "comes", "came" },
		new string[4] { "eat", "eats", "ate", "eaten" },
		new string[4] { "drink", "drinks", "drank", "drunk" },
		new string[4] { "speak", "speaks", "spoke", "spoken" },
		new string[3] { "good", "better", "best" },
		new string[3] { "bad", "worse", "worst" }
	};

	private static readonly Dictionary<string, HashSet<string>> IrregularByWord = BuildIrregular();

	private static readonly string[] BaseSuffixes = new string[12]
	{
		"'s", "'", "s", "es", "ed", "ing", "er", "est", "ies", "ied",
		"ier", "iest"
	};

	private static readonly HashSet<string> YSuffixes = new HashSet<string> { "ies", "ied", "ier", "iest" };

	private static readonly string[] PluralEs = new string[6] { "s", "x", "z", "ch", "sh", "o" };

	private const string Vowels = "aeiou";

	private static Dictionary<string, HashSet<string>> BuildIrregular()
	{
		Dictionary<string, HashSet<string>> dictionary = new Dictionary<string, HashSet<string>>();
		string[][] irregular = Irregular;
		foreach (string[] array in irregular)
		{
			string[] array2 = array;
			foreach (string key in array2)
			{
				if (!dictionary.TryGetValue(key, out var value))
				{
					value = (dictionary[key] = new HashSet<string>());
				}
				string[] array3 = array;
				foreach (string item in array3)
				{
					value.Add(item);
				}
			}
		}
		return dictionary;
	}

	public static bool Accepts(string? source, string destination)
	{
		if (!FitsLimits(source, destination))
		{
			return false;
		}
		List<string> list = Words(destination);
		if (list.All(FunctionWords.Contains))
		{
			return false;
		}
		if (source == null)
		{
			return true;
		}
		List<string> list2 = Words(source);
		if (list2.Count != list.Count || list2.SequenceEqual(list))
		{
			return !IsInformalExpansion(list2, list);
		}
		return !list2.Zip(list).All(((string First, string Second) p) => p.First == p.Second || IsInflection(p.First, p.Second));
	}

	private static bool IsInformalExpansion(List<string> a, List<string> b)
	{
		if (!M(a, b))
		{
			return M(b, a);
		}
		return true;
		static bool M(List<string> c, List<string> e)
		{
			if (c.Count == 1 && Informal.TryGetValue(c[0], out string[] value))
			{
				return value.SequenceEqual(e);
			}
			return false;
		}
	}

	public static bool FitsLimits(string? source, string destination)
	{
		string text = Norm(destination);
		List<string> list = new List<string>();
		if (source != null)
		{
			list.Add(Norm(source));
		}
		list.Add(text);
		if (list.All((string t) => t.Length > 0 && t.Length <= 64 && t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length <= 3 && t.Any(char.IsLetter) && !t.Any((char c) => char.IsControl(c))) && (source == null || !Norm(source).Contains(',')))
		{
			if (source != null)
			{
				return Norm(source) != text;
			}
			return true;
		}
		return false;
	}

	private static bool IsInflection(string a, string b)
	{
		if (!a.Any(char.IsLetter) || !b.Any(char.IsLetter))
		{
			return false;
		}
		HashSet<string> hashSet = PossibleBases(a);
		hashSet.UnionWith(PossibleBases(b));
		foreach (string item in hashSet)
		{
			HashSet<string> hashSet2 = RegularForms(item);
			hashSet2.Add(item);
			if (IrregularByWord.TryGetValue(item, out HashSet<string> value))
			{
				hashSet2.UnionWith(value);
			}
			if (hashSet2.Contains(a) && hashSet2.Contains(b))
			{
				return true;
			}
		}
		return false;
	}

	private static HashSet<string> PossibleBases(string word)
	{
		HashSet<string> hashSet = new HashSet<string> { word };
		if (IrregularByWord.TryGetValue(word, out HashSet<string> value))
		{
			hashSet.UnionWith(value);
		}
		string[] baseSuffixes = BaseSuffixes;
		foreach (string text in baseSuffixes)
		{
			if (!word.EndsWith(text, StringComparison.Ordinal))
			{
				continue;
			}
			string text2 = word;
			int length = text.Length;
			string text3 = text2.Substring(0, text2.Length - length);
			HashSet<string> hashSet2 = new HashSet<string>
			{
				text3,
				text3 + "e"
			};
			if (YSuffixes.Contains(text))
			{
				hashSet2.Add(text3 + "y");
			}
			if (text3.Length >= 2)
			{
				if (text3[text3.Length - 1] == text3[text3.Length - 2])
				{
					text2 = text3;
					hashSet2.Add(text2.Substring(0, text2.Length - 1));
				}
			}
			foreach (string item in hashSet2)
			{
				if (item.Length >= 3 || IrregularByWord.ContainsKey(item))
				{
					hashSet.Add(item);
				}
			}
		}
		return hashSet;
	}

	private static HashSet<string> RegularForms(string b)
	{
		string b2 = b;
		HashSet<string> hashSet = new HashSet<string>();
		if (b2.Length < 2 || !b2.All(char.IsLetter))
		{
			return hashSet;
		}
		hashSet.UnionWith(new string[6]
		{
			b2 + "s",
			b2 + "'s",
			b2 + "ed",
			b2 + "ing",
			b2 + "er",
			b2 + "est"
		});
		if (b2.EndsWith("s"))
		{
			hashSet.Add(b2 + "'");
		}
		if (PluralEs.Any((string s) => b2.EndsWith(s, StringComparison.Ordinal)))
		{
			hashSet.Add(b2 + "es");
		}
		if (b2.EndsWith("y"))
		{
			string text = b2;
			if ("aeiou".IndexOf(text[text.Length - 2]) < 0)
			{
				string text2 = b2;
				string text3 = text2.Substring(0, text2.Length - 1);
				hashSet.UnionWith(new string[4]
				{
					text3 + "ies",
					text3 + "ied",
					text3 + "ier",
					text3 + "iest"
				});
			}
		}
		if (b2.EndsWith("e"))
		{
			hashSet.UnionWith(new string[3]
			{
				b2 + "d",
				b2 + "r",
				b2 + "st"
			});
			if (!b2.EndsWith("ee"))
			{
				string text2 = b2;
				hashSet.Add(text2.Substring(0, text2.Length - 1) + "ing");
			}
		}
		if (b2.Length >= 3)
		{
			string text4 = b2;
			char c = text4[text4.Length - 1];
			if ("aeiou".IndexOf(c) < 0 && "wxy".IndexOf(c) < 0)
			{
				string text5 = b2;
				if ("aeiou".IndexOf(text5[text5.Length - 2]) >= 0)
				{
					string text6 = b2;
					if ("aeiou".IndexOf(text6[text6.Length - 3]) < 0)
					{
						ReadOnlySpan<char> readOnlySpan = b2;
						char reference = c;
						string text7 = string.Concat(readOnlySpan, new ReadOnlySpan<char>(ref reference));
						hashSet.UnionWith(new string[4]
						{
							text7 + "ed",
							text7 + "ing",
							text7 + "er",
							text7 + "est"
						});
					}
				}
			}
		}
		return hashSet;
	}

	private static List<string> Words(string t)
	{
		return Norm(t).ToLowerInvariant().Replace('’', '\'').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
			.ToList();
	}

	private static string Norm(string t)
	{
		return t.Trim().Normalize(NormalizationForm.FormC);
	}
}
