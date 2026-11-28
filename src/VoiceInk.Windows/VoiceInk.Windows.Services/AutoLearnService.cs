using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class AutoLearnService
{
	private static readonly object Gate = new object();

	private static AutoLearnStore? _store;

	private static CancellationTokenSource? _cts;

	private static AutoLearnStore Store => _store ?? (_store = JsonStore.Load<AutoLearnStore>("autolearn"));

	public static IReadOnlyList<AutoLearnProposal> Proposals
	{
		get
		{
			lock (Gate)
			{
				return Store.Proposals.ToList();
			}
		}
	}

	public static event Action? ProposalsChanged;

	private static void Persist()
	{
		try
		{
			JsonStore.Save("autolearn", Store);
		}
		catch
		{
		}
	}

	public static void Observe(string pasted, WindowInfo? window)
	{
		string pasted2 = pasted;
		if (DataSettings.Current.AutoLearn && !string.IsNullOrWhiteSpace(pasted2) && pasted2.Length <= 12000)
		{
			_cts?.Cancel();
			CancellationTokenSource cts = (_cts = new CancellationTokenSource());
			string app = window?.ProcessName;
			Task.Run(() => RunAsync(pasted2.Trim(), app, cts.Token));
		}
	}

	private static string? ReadText(AutomationElement el)
	{
		try
		{
			if (el.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject))
			{
				return ((TextPattern)patternObject).DocumentRange.GetText(200000);
			}
			if (el.TryGetCurrentPattern(ValuePattern.Pattern, out var patternObject2))
			{
				return ((ValuePattern)patternObject2).Current.Value;
			}
		}
		catch
		{
		}
		return null;
	}

	private static AutomationElement? Focused()
	{
		try
		{
			return AutomationElement.FocusedElement;
		}
		catch
		{
			return null;
		}
	}

	private static async Task RunAsync(string pasted, string? app, CancellationToken ct)
	{
		_ = 1;
		try
		{
			await Task.Delay(600, ct);
			AutomationElement el = Focused();
			if (el == null)
			{
				return;
			}
			string baseline = ReadText(el);
			if (baseline == null)
			{
				return;
			}
			int num = baseline.LastIndexOf(pasted, StringComparison.Ordinal);
			if (num < 0)
			{
				return;
			}
			int num2 = Math.Max(0, num - 24);
			string prefixTail = baseline.Substring(num2, num - num2);
			string text = baseline;
			num2 = num + pasted.Length;
			string suffixHead = text.Substring(num2, text.Length - num2);
			if (suffixHead.Length > 24)
			{
				suffixHead = suffixHead.Substring(0, 24);
			}
			string last = baseline;
			DateTime lastChange = DateTime.UtcNow;
			DateTime deadline = DateTime.UtcNow.AddSeconds(60.0);
			DateTime? lostFocus = null;
			while (DateTime.UtcNow < deadline)
			{
				await Task.Delay(1000, ct);
				AutomationElement automationElement = Focused();
				bool flag = automationElement != null && Automation.Compare(automationElement, el);
				if (!flag)
				{
					lostFocus.GetValueOrDefault();
					if (!lostFocus.HasValue)
					{
						DateTime utcNow = DateTime.UtcNow;
						lostFocus = utcNow;
					}
					if ((DateTime.UtcNow - lostFocus.Value).TotalMilliseconds > 250.0)
					{
						if (!flag && !(automationElement == null))
						{
						}
						break;
					}
				}
				else
				{
					lostFocus = null;
				}
				string text2 = ReadText(el);
				if (text2 == null)
				{
					break;
				}
				if (text2 != last)
				{
					last = text2;
					lastChange = DateTime.UtcNow;
				}
				else if (text2 != baseline && (DateTime.UtcNow - lastChange).TotalSeconds >= 4.0)
				{
					break;
				}
			}
			ct.ThrowIfCancellationRequested();
			Analyze(pasted, prefixTail, suffixHead, last, app);
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex2)
		{
			DataLog.Write("AutoLearn: " + ex2.Message);
		}
	}

	private static void Analyze(string pasted, string prefixTail, string suffixHead, string current, string? app)
	{
		int num = 0;
		if (prefixTail.Length > 0)
		{
			int num2 = current.LastIndexOf(prefixTail, StringComparison.Ordinal);
			if (num2 < 0)
			{
				return;
			}
			num = num2 + prefixTail.Length;
		}
		int num3 = current.Length;
		if (suffixHead.Length > 0)
		{
			int num4 = current.IndexOf(suffixHead, num, StringComparison.Ordinal);
			if (num4 < 0)
			{
				return;
			}
			num3 = num4;
		}
		if (num3 < num)
		{
			return;
		}
		int num5 = num;
		string text = current.Substring(num5, num3 - num5);
		if (text == pasted || text.Length > pasted.Length * 3 + 200)
		{
			return;
		}
		List<AutoLearnProposal> added = new List<AutoLearnProposal>();
		lock (Gate)
		{
			foreach (var item3 in CorrectionDiff.Pairs(pasted, text).Take(3))
			{
				var (s, d) = item3;
				if (AutoLearnLocalReviewPolicy.Accepts(s, d))
				{
					string item = (s + "=>" + d).ToLowerInvariant();
					if (!Store.Dismissed.Contains(item) && !Store.Proposals.Any((AutoLearnProposal p) => p.Source.Equals(s, StringComparison.OrdinalIgnoreCase) && p.Destination.Equals(d, StringComparison.OrdinalIgnoreCase)) && !DictionaryService.Rules.Any((ReplacementRule r) => WordReplacementVariants.Parse(r.Original).Any((string v) => WordReplacementVariants.Key(v) == WordReplacementVariants.Key(s))))
					{
						AutoLearnProposal item2 = new AutoLearnProposal
						{
							Source = s,
							Destination = d,
							App = app
						};
						Store.Proposals.Add(item2);
						added.Add(item2);
					}
				}
			}
			if (added.Count > 0)
			{
				if (Store.Proposals.Count > 50)
				{
					Store.Proposals.RemoveRange(0, Store.Proposals.Count - 50);
				}
				Persist();
			}
		}
		if (added.Count == 0)
		{
			return;
		}
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			AutoLearnService.ProposalsChanged?.Invoke();
			try
			{
				App.Instance.Notify("VoiceInk", Loc.F("Learned a possible correction: \"{0}\" -> \"{1}\". Review it in Dictionary.", added[0].Source, added[0].Destination));
			}
			catch
			{
			}
		});
	}

	public static string? Accept(Guid id, bool addVocabulary = true)
	{
		AutoLearnProposal autoLearnProposal;
		lock (Gate)
		{
			autoLearnProposal = Store.Proposals.FirstOrDefault((AutoLearnProposal x) => x.Id == id);
		}
		if (autoLearnProposal == null)
		{
			return Loc.T("Suggestion no longer exists.");
		}
		string text = DictionaryService.AddRule(autoLearnProposal.Source, autoLearnProposal.Destination);
		if (text != null)
		{
			return text;
		}
		if (addVocabulary)
		{
			DictionaryService.AddWords(autoLearnProposal.Destination);
		}
		Remove(autoLearnProposal, dismiss: false);
		return null;
	}

	public static void Dismiss(Guid id)
	{
		AutoLearnProposal autoLearnProposal;
		lock (Gate)
		{
			autoLearnProposal = Store.Proposals.FirstOrDefault((AutoLearnProposal x) => x.Id == id);
		}
		if (autoLearnProposal != null)
		{
			Remove(autoLearnProposal, dismiss: true);
		}
	}

	public static void Clear()
	{
		lock (Gate)
		{
			Store.Proposals.Clear();
			Persist();
		}
		AutoLearnService.ProposalsChanged?.Invoke();
	}

	private static void Remove(AutoLearnProposal p, bool dismiss)
	{
		lock (Gate)
		{
			Store.Proposals.Remove(p);
			if (dismiss)
			{
				Store.Dismissed.Add((p.Source + "=>" + p.Destination).ToLowerInvariant());
				if (Store.Dismissed.Count > 500)
				{
					Store.Dismissed.RemoveAt(0);
				}
			}
			Persist();
		}
		AutoLearnService.ProposalsChanged?.Invoke();
	}
}
