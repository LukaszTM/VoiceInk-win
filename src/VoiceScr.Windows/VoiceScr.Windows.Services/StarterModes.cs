using System;
using System.Linq;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class StarterModes
{
	public static readonly (string Kind, Guid Id, string Description)[] Kinds = new(string, Guid, string)[5]
	{
		("Dictation", Guid.Parse("10000000-0000-0000-0000-000000000001"), "Fast transcription, follows your global AI setting."),
		("Enhancement", Guid.Parse("10000000-0000-0000-0000-000000000002"), "Clean up dictated text while preserving your meaning."),
		("Email", Guid.Parse("10000000-0000-0000-0000-000000000003"), "Turn a rough thought into a clean email."),
		("Rewrite", Guid.Parse("10000000-0000-0000-0000-000000000004"), "Rewrite selected or dictated text with better clarity."),
		("Assistant", Guid.Parse("10000000-0000-0000-0000-000000000005"), "Ask a question and get an answer.")
	};

	public static Mode Create(string kind)
	{
		string kind2 = kind;
		Guid item = Kinds.First(((string Kind, Guid Id, string Description) k) => k.Kind == kind2).Id;
		switch (kind2)
		{
		case "Dictation":
			return new Mode
			{
				Id = item,
				Name = "Dictation",
				Icon = "\ud83c\udfa4",
				IsDefault = true
			};
		case "Enhancement":
			return new Mode
			{
				Id = item,
				Name = "Enhancement",
				Icon = "✨",
				EnhanceEnabled = true,
				PromptId = Prompts.DefaultId,
				UseSelectedTextContext = true,
				UseScreenContext = true
			};
		case "Email":
		{
			Mode obj = new Mode
			{
				Id = item,
				Name = "Email",
				Icon = "✉\ufe0f",
				EnhanceEnabled = true,
				PromptId = Prompts.EmailId,
				UseClipboardContext = true,
				UseSelectedTextContext = true,
				UseScreenContext = true
			};
			TriggerTemplates.Apply(obj, TriggerTemplates.All.First((TriggerTemplate t) => t.Id == "email"));
			return obj;
		}
		case "Rewrite":
			return new Mode
			{
				Id = item,
				Name = "Rewrite",
				Icon = "\ud83d\udcdd",
				EnhanceEnabled = true,
				PromptId = Prompts.DefaultId,
				UseSelectedTextContext = true
			};
		default:
			return new Mode
			{
				Id = item,
				Name = "Assistant",
				Icon = "\ud83e\udd16",
				EnhanceEnabled = true,
				IsAssistant = true
			};
		}
	}
}
