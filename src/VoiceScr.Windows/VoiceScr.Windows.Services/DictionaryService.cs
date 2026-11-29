using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class DictionaryService
{
	private sealed record Prepared(Regex? Rx, string Original, string Replacement);

	private sealed class ArchiveRule
	{
		public string original { get; set; } = "";


		public string replacement { get; set; } = "";

	}

	private sealed class Archive
	{
		public string format { get; set; } = "voicescr-dictionary";


		public int version { get; set; } = 1;


		public List<string> vocabulary { get; set; } = new List<string>();


		public List<ArchiveRule> replacements { get; set; } = new List<ArchiveRule>();

	}

	private static readonly object Gate = new object();

	private static DictionaryData? _data;

	private static List<string> _vocabCache = new List<string>();

	private static PhoneticVocabularyMatcher? _matcher;

	private static List<Prepared>? _prepared;

	private static DictionaryData Data
	{
		get
		{
			if (_data != null)
			{
				return _data;
			}
			lock (Gate)
			{
				if (_data != null)
				{
					return _data;
				}
				DictionaryData dictionaryData = new DictionaryData();
				if (File.Exists(Path.Combine(AppSettings.Dir, "dictionary.json")))
				{
					dictionaryData = JsonStore.Load<DictionaryData>("dictionary");
				}
				else if (!DataSettings.Current.MigratedLegacyDictionary)
				{
					try
					{
						AppSettings appSettings = App.Instance?.Settings;
						if (appSettings != null)
						{
							foreach (string item in appSettings.Vocabulary.Where((string w) => !string.IsNullOrWhiteSpace(w)))
							{
								dictionaryData.Words.Add(new VocabularyWord
								{
									Word = item.Trim()
								});
							}
							foreach (Replacement item2 in appSettings.Replacements.Where((Replacement r) => !string.IsNullOrWhiteSpace(r.Original)))
							{
								dictionaryData.Rules.Add(new ReplacementRule
								{
									Original = item2.Original.Trim(),
									Replacement = item2.Replacement_
								});
							}
						}
					}
					catch
					{
					}
					DataSettings.Current.MigratedLegacyDictionary = true;
					DataSettings.Save();
					try
					{
						JsonStore.Save("dictionary", dictionaryData);
					}
					catch
					{
					}
				}
				_data = dictionaryData;
				_vocabCache = dictionaryData.Words.Select((VocabularyWord w) => w.Word).ToList();
				return dictionaryData;
			}
		}
	}

	public static IReadOnlyList<string> Vocabulary
	{
		get
		{
			_ = Data;
			return _vocabCache;
		}
	}

	public static IReadOnlyList<VocabularyWord> Words => Data.Words;

	public static IReadOnlyList<ReplacementRule> Rules => Data.Rules;

	public static event Action? Changed;

	public static string Apply(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return text;
		}
		try
		{
			DataSettings current = DataSettings.Current;
			text = TextProcessor.StripAnnotations(text);
			App instance = App.Instance;
			if (instance == null || instance.Settings.RemoveFillers)
			{
				text = TextProcessor.RemoveFillers(text, FillerWordManager.Words);
			}
			text = ApplyReplacements(text);
			if (current.PhoneticMatching && Data.Words.Count > 0)
			{
				if (_matcher == null)
				{
					_matcher = new PhoneticVocabularyMatcher(_vocabCache);
				}
				text = _matcher.Correct(text);
			}
			text = TextProcessor.NormalizeSpaces(text);
			if (current.ParagraphFormatting)
			{
				text = ParagraphFormatter.Format(text);
			}
			return text;
		}
		catch (Exception ex)
		{
			DataLog.Write("Dictionary.Apply failed: " + ex.Message);
			return text;
		}
	}

	public static void OnTextPasted(string pastedText, WindowInfo? window)
	{
		AutoLearnService.Observe(pastedText, window);
	}

	private static string ApplyReplacements(string text)
	{
		foreach (Prepared r in _prepared ?? (_prepared = BuildPrepared()))
		{
			text = ((r.Rx == null) ? text.Replace(r.Original, r.Replacement, StringComparison.OrdinalIgnoreCase) : r.Rx.Replace(text, (Match _) => r.Replacement));
		}
		return text;
	}

	private static bool UsesWordBoundaries(string s)
	{
		foreach (char c in s)
		{
			if ((c >= '\u3040' && c <= 'ヿ') || (c >= '一' && c <= '鿿') || (c >= '가' && c <= '\ud7af') || (c >= '\u0e00' && c <= '\u0e7f'))
			{
				return false;
			}
		}
		return true;
	}

	private static List<Prepared> BuildPrepared()
	{
		IOrderedEnumerable<(string, string, DateTime, string)> orderedEnumerable = (from x in Data.Rules.SelectMany((ReplacementRule r) => from v in WordReplacementVariants.Parse(r.Original)
				select (orig: v, repl: r.Replacement, date: r.DateAdded, id: r.Id.ToString()))
			orderby x.orig.Length descending
			select x).ThenBy<(string, string, DateTime, string), string>(((string orig, string repl, DateTime date, string id) x) => WordReplacementVariants.Key(x.orig), StringComparer.Ordinal).ThenBy<(string, string, DateTime, string), DateTime>(((string orig, string repl, DateTime date, string id) x) => x.date).ThenBy<(string, string, DateTime, string), string>(((string orig, string repl, DateTime date, string id) x) => x.id, StringComparer.Ordinal);
		List<Prepared> list = new List<Prepared>();
		foreach (var item in orderedEnumerable)
		{
			if (!UsesWordBoundaries(item.Item1))
			{
				list.Add(new Prepared(null, item.Item1, item.Item2));
				continue;
			}
			try
			{
				string pattern = "(?<![\\p{L}\\p{M}\\p{N}])" + Regex.Escape(item.Item1) + "(?![\\p{L}\\p{M}\\p{N}])";
				list.Add(new Prepared(new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), item.Item1, item.Item2));
			}
			catch (Exception ex)
			{
				DataLog.Write("Bad replacement rule: " + ex.Message);
			}
		}
		return list;
	}

	private static void Commit()
	{
		_vocabCache = Data.Words.Select((VocabularyWord w) => w.Word).ToList();
		_matcher = null;
		_prepared = null;
		try
		{
			JsonStore.Save("dictionary", Data);
		}
		catch (Exception ex)
		{
			DataLog.Write("Dictionary save: " + ex.Message);
		}
		try
		{
			AppSettings appSettings = App.Instance?.Settings;
			if (appSettings != null)
			{
				appSettings.Vocabulary = new List<string>(_vocabCache);
				appSettings.Replacements = Data.Rules.Select((ReplacementRule r) => new Replacement
				{
					Original = r.Original,
					Replacement_ = r.Replacement
				}).ToList();
				appSettings.Save();
			}
		}
		catch
		{
		}
		DictionaryService.Changed?.Invoke();
	}

	public static int AddWords(string input)
	{
		int num = 0;
		string[] array = (input ?? "").Split(new char[2] { ',', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			string w = text.Trim().Normalize(NormalizationForm.FormC);
			if (w.Length != 0 && !Data.Words.Any((VocabularyWord x) => string.Equals(x.Word, w, StringComparison.OrdinalIgnoreCase)))
			{
				Data.Words.Add(new VocabularyWord
				{
					Word = w
				});
				num++;
			}
		}
		if (num > 0)
		{
			Commit();
		}
		return num;
	}

	public static void RemoveWord(Guid id)
	{
		if (Data.Words.RemoveAll((VocabularyWord w) => w.Id == id) > 0)
		{
			Commit();
		}
	}

	public static void UpdateWord(Guid id, string word)
	{
		VocabularyWord vocabularyWord = Data.Words.FirstOrDefault((VocabularyWord x) => x.Id == id);
		if (vocabularyWord != null && !string.IsNullOrWhiteSpace(word))
		{
			vocabularyWord.Word = word.Trim();
			Commit();
		}
	}

	private static string? ValidateRule(string original, string replacement, Guid? ignore)
	{
		string replacement2 = replacement;
		List<string> list = WordReplacementVariants.Parse(original);
		if (list.Count == 0)
		{
			return Loc.T("Enter at least one word to replace.");
		}
		if (WordReplacementVariants.DestinationKey(replacement2).Length == 0)
		{
			return Loc.T("Enter the replacement text.");
		}
		foreach (string item in list)
		{
			string i = WordReplacementVariants.Key(item);
			foreach (ReplacementRule rule in Data.Rules)
			{
				Guid id = rule.Id;
				Guid? guid = ignore;
				if (!(id == guid) && WordReplacementVariants.Parse(rule.Original).Any((string x) => WordReplacementVariants.Key(x) == i))
				{
					return Loc.F("\"{0}\" is already replaced by another rule.", item);
				}
			}
		}
		IEnumerable<(string, string)> records = from r in Data.Rules.Where(delegate(ReplacementRule r)
			{
				Guid id2 = r.Id;
				Guid? guid2 = ignore;
				return id2 != guid2;
			})
			select (Original: r.Original, Replacement: r.Replacement);
		if (WordReplacementVariants.WouldCreateCycle(list.Select((string v) => (v: v, replacement: replacement2)), records))
		{
			return Loc.T("This rule would create a replacement loop.");
		}
		return null;
	}

	public static string? AddRule(string original, string replacement)
	{
		string text = ValidateRule(original, replacement, null);
		if (text != null)
		{
			return text;
		}
		Data.Rules.Add(new ReplacementRule
		{
			Original = WordReplacementVariants.Serialize(WordReplacementVariants.Parse(original)),
			Replacement = WordReplacementVariants.DestinationKey(replacement)
		});
		Commit();
		return null;
	}

	public static string? UpdateRule(Guid id, string original, string replacement)
	{
		ReplacementRule replacementRule = Data.Rules.FirstOrDefault((ReplacementRule x) => x.Id == id);
		if (replacementRule == null)
		{
			return Loc.T("Rule not found.");
		}
		string text = ValidateRule(original, replacement, id);
		if (text != null)
		{
			return text;
		}
		replacementRule.Original = WordReplacementVariants.Serialize(WordReplacementVariants.Parse(original));
		replacementRule.Replacement = WordReplacementVariants.DestinationKey(replacement);
		Commit();
		return null;
	}

	public static void RemoveRule(Guid id)
	{
		if (Data.Rules.RemoveAll((ReplacementRule r) => r.Id == id) > 0)
		{
			Commit();
		}
	}

	public static bool QuickAdd(string? word, string? replaceWith = null)
	{
		word = word?.Trim();
		if (string.IsNullOrEmpty(word))
		{
			return false;
		}
		if (!string.IsNullOrWhiteSpace(replaceWith))
		{
			return AddRule(word, replaceWith) == null;
		}
		return AddWords(word) > 0;
	}

	public static IEnumerable<VocabularyWord> SortWords(IEnumerable<VocabularyWord> w, VocabularySortMode m)
	{
		return m switch
		{
			VocabularySortMode.WordDesc => w.OrderByDescending<VocabularyWord, string>((VocabularyWord x) => x.Word, StringComparer.CurrentCultureIgnoreCase), 
			VocabularySortMode.Newest => w.OrderByDescending((VocabularyWord x) => x.DateAdded), 
			VocabularySortMode.Oldest => w.OrderBy((VocabularyWord x) => x.DateAdded), 
			_ => w.OrderBy<VocabularyWord, string>((VocabularyWord x) => x.Word, StringComparer.CurrentCultureIgnoreCase), 
		};
	}

	public static IEnumerable<ReplacementRule> SortRules(IEnumerable<ReplacementRule> r, ReplacementSortMode m)
	{
		return m switch
		{
			ReplacementSortMode.OriginalDesc => r.OrderByDescending<ReplacementRule, string>((ReplacementRule x) => x.Original, StringComparer.CurrentCultureIgnoreCase), 
			ReplacementSortMode.ReplacementAsc => r.OrderBy<ReplacementRule, string>((ReplacementRule x) => x.Replacement, StringComparer.CurrentCultureIgnoreCase), 
			ReplacementSortMode.ReplacementDesc => r.OrderByDescending<ReplacementRule, string>((ReplacementRule x) => x.Replacement, StringComparer.CurrentCultureIgnoreCase), 
			ReplacementSortMode.Newest => r.OrderByDescending((ReplacementRule x) => x.DateAdded), 
			ReplacementSortMode.Oldest => r.OrderBy((ReplacementRule x) => x.DateAdded), 
			_ => r.OrderBy<ReplacementRule, string>((ReplacementRule x) => x.Original, StringComparer.CurrentCultureIgnoreCase), 
		};
	}

	public static void Export(string path)
	{
		Archive archive = new Archive();
		archive.vocabulary = Data.Words.Select((VocabularyWord w) => w.Word).ToList();
		archive.replacements = Data.Rules.Select((ReplacementRule r) => new ArchiveRule
		{
			original = r.Original,
			replacement = r.Replacement
		}).ToList();
		File.WriteAllText(path, JsonSerializer.Serialize(archive, new JsonSerializerOptions
		{
			WriteIndented = true
		}), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}

	public static ImportPreview ParseImport(string path)
	{
		ImportPreview importPreview = new ImportPreview();
		string text = Path.GetExtension(path).ToLowerInvariant();
		string text2 = File.ReadAllText(path);
		List<string> list = new List<string>();
		List<(string, string)> list2 = new List<(string, string)>();
		if (text == ".json" || text2.TrimStart().StartsWith("{"))
		{
			Archive archive = JsonSerializer.Deserialize<Archive>(text2) ?? new Archive();
			list.AddRange(archive.vocabulary ?? new List<string>());
			foreach (ArchiveRule item3 in archive.replacements ?? new List<ArchiveRule>())
			{
				list2.Add((item3.original, item3.replacement));
			}
		}
		else
		{
			foreach (string item4 in from l in text2.Split('\n')
				select l.Trim('\r', ' ', '\t') into l
				where l.Length > 0
				select l)
			{
				List<string> list3 = ParseCsvLine(item4);
				if (list3.Count >= 2)
				{
					list2.Add((list3[0], list3[1]));
				}
				else
				{
					list.Add(list3[0]);
				}
			}
			if (list2.Count > 0 && list2[0].Item1.Equals("original", StringComparison.OrdinalIgnoreCase))
			{
				list2.RemoveAt(0);
			}
		}
		HashSet<string> hashSet = new HashSet<string>(Data.Words.Select((VocabularyWord w) => w.Word.ToLowerInvariant()));
		foreach (string item5 in from w in list
			select w.Trim() into w
			where w.Length > 0
			select w)
		{
			if (hashSet.Add(item5.ToLowerInvariant()))
			{
				importPreview.Words.Add(item5);
			}
			else
			{
				importPreview.DuplicateWords++;
			}
		}
		HashSet<string> known = new HashSet<string>(Data.Rules.SelectMany((ReplacementRule r) => WordReplacementVariants.Parse(r.Original)).Select(WordReplacementVariants.Key));
		foreach (var item6 in list2)
		{
			string item = item6.Item1;
			string item2 = item6.Item2;
			List<string> list4 = WordReplacementVariants.Parse(item);
			if (list4.Count == 0 || string.IsNullOrWhiteSpace(item2))
			{
				importPreview.InvalidRules++;
				continue;
			}
			if (list4.Any((string v) => known.Contains(WordReplacementVariants.Key(v))))
			{
				importPreview.DuplicateRules++;
				continue;
			}
			foreach (string item7 in list4)
			{
				known.Add(WordReplacementVariants.Key(item7));
			}
			importPreview.Rules.Add((item, item2));
		}
		return importPreview;
	}

	public static (int words, int rules) ApplyImport(ImportPreview p)
	{
		int num = AddWordsSilently(p.Words);
		int num2 = 0;
		foreach (var (text, text2) in p.Rules)
		{
			if (ValidateRule(text, text2, null) == null)
			{
				Data.Rules.Add(new ReplacementRule
				{
					Original = WordReplacementVariants.Serialize(WordReplacementVariants.Parse(text)),
					Replacement = text2.Trim()
				});
				num2++;
			}
		}
		if (num + num2 > 0)
		{
			Commit();
		}
		return (words: num, rules: num2);
	}

	private static int AddWordsSilently(IEnumerable<string> words)
	{
		int num = 0;
		foreach (string x in words)
		{
			if (!Data.Words.Any((VocabularyWord e) => string.Equals(e.Word, x, StringComparison.OrdinalIgnoreCase)))
			{
				Data.Words.Add(new VocabularyWord
				{
					Word = x.Trim()
				});
				num++;
			}
		}
		return num;
	}

	private static List<string> ParseCsvLine(string line)
	{
		List<string> list = new List<string>();
		StringBuilder stringBuilder = new StringBuilder();
		bool flag = false;
		for (int i = 0; i < line.Length; i++)
		{
			char c = line[i];
			if (flag)
			{
				if (c == '"')
				{
					if (i + 1 < line.Length && line[i + 1] == '"')
					{
						stringBuilder.Append('"');
						i++;
					}
					else
					{
						flag = false;
					}
				}
				else
				{
					stringBuilder.Append(c);
				}
				continue;
			}
			switch (c)
			{
			case '"':
				flag = true;
				break;
			case '\t':
			case ',':
			case ';':
				list.Add(stringBuilder.ToString().Trim());
				stringBuilder.Clear();
				break;
			default:
				stringBuilder.Append(c);
				break;
			}
		}
		list.Add(stringBuilder.ToString().Trim());
		return list;
	}

	public static void ReloadFromDisk()
	{
		lock (Gate)
		{
			_data = null;
			_matcher = null;
			_prepared = null;
		}
		_ = Data;
		DictionaryService.Changed?.Invoke();
	}
}
