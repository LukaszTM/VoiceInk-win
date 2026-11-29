using System;
using System.Collections.Generic;
using System.Linq;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class ModeValidator
{
	public static List<ModeIssue> Validate(Mode m, IReadOnlyList<Mode> all)
	{
		Mode i = m;
		List<ModeIssue> list = new List<ModeIssue>();
		if (string.IsNullOrWhiteSpace(i.Name))
		{
			list.Add(new ModeIssue(ModeIssueLevel.Error, Loc.T("Mode name cannot be empty.")));
		}
		else if (all.Any((Mode o) => o.Id != i.Id && string.Equals(o.Name.Trim(), i.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
		{
			list.Add(new ModeIssue(ModeIssueLevel.Error, Loc.F("A mode named '{0}' already exists.", i.Name)));
		}
		if (i.EnhanceEnabled.GetValueOrDefault() && !i.IsAssistant && !string.IsNullOrEmpty(i.AiProviderId) && string.IsNullOrWhiteSpace(i.AiModel))
		{
			list.Add(new ModeIssue(ModeIssueLevel.Error, Loc.T("Enter a model ID for AI enhancement.")));
		}
		foreach (AppTrigger a in i.Apps)
		{
			foreach (Mode item in all.Where((Mode o) => o.Id != i.Id))
			{
				if (a.Key.Length > 0 && item.Apps.Any((AppTrigger x) => x.Key == a.Key))
				{
					list.Add(new ModeIssue(ModeIssueLevel.Warning, Loc.F("The app '{0}' is also configured in mode '{1}' (the first mode in the list wins).", a, item.Name)));
				}
			}
		}
		foreach (string u in i.Urls)
		{
			foreach (Mode item2 in all.Where((Mode o) => o.Id != i.Id))
			{
				if (item2.Urls.Any((string x) => ModeService.CleanUrl(x) == ModeService.CleanUrl(u)))
				{
					list.Add(new ModeIssue(ModeIssueLevel.Warning, Loc.F("The website '{0}' is also configured in mode '{1}'.", u, item2.Name)));
				}
			}
		}
		foreach (string w2 in i.TriggerWords.Where((string w) => !string.IsNullOrWhiteSpace(w)))
		{
			foreach (Mode item3 in all.Where((Mode o) => o.Id != i.Id))
			{
				if (item3.TriggerWords.Any((string x) => string.Equals(x.Trim(), w2.Trim(), StringComparison.OrdinalIgnoreCase)))
				{
					list.Add(new ModeIssue(ModeIssueLevel.Warning, Loc.F("The trigger word '{0}' is also used by mode '{1}'.", w2, item3.Name)));
				}
			}
		}
		if (i.IsAssistant && i.EnhanceEnabled == false)
		{
			list.Add(new ModeIssue(ModeIssueLevel.Warning, Loc.T("Assistant needs an AI provider; AI enhancement is switched off for this mode.")));
		}
		if (i.Enabled && i.Apps.Count == 0 && i.Urls.Count == 0 && i.TriggerWords.Count == 0 && !i.IsDefault)
		{
			list.Add(new ModeIssue(ModeIssueLevel.Warning, Loc.T("No triggers: this mode is only used when you switch to it manually.")));
		}
		if (i.PasteMethod == "typing" && i.AutoSend != 0)
		{
			list.Add(new ModeIssue(ModeIssueLevel.Warning, Loc.T("Auto-send is pressed right after typing; some apps may need the clipboard method.")));
		}
		return list;
	}
}
