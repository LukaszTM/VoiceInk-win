using System;
using System.Collections.Generic;
using System.Linq;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public class Mode
{
	public Guid Id { get; set; } = Guid.NewGuid();


	public string Name { get; set; } = "New Mode";


	public string Icon { get; set; } = "\ud83c\udfa4";


	public bool Enabled { get; set; } = true;


	public bool IsDefault { get; set; }

	public string ModelId { get; set; } = "";


	public string Language { get; set; } = "";


	public bool? EnhanceEnabled { get; set; }

	public Guid? PromptId { get; set; }

	public string AiProviderId { get; set; } = "";


	public string AiModel { get; set; } = "";


	public bool UseClipboardContext { get; set; }

	public bool UseSelectedTextContext { get; set; }

	public bool UseScreenContext { get; set; }

	public AutoSendKey AutoSend { get; set; }

	public string PasteMethod { get; set; } = "clipboard";


	public bool IsAssistant { get; set; }

	public List<AppTrigger> Apps { get; set; } = new List<AppTrigger>();


	public List<string> Urls { get; set; } = new List<string>();


	public List<string> TriggerWords { get; set; } = new List<string>();


	public Mode Clone()
	{
		Mode obj = (Mode)MemberwiseClone();
		obj.Apps = Apps.Select((AppTrigger a) => new AppTrigger
		{
			Name = a.Name,
			Process = a.Process,
			ExePath = a.ExePath
		}).ToList();
		obj.Urls = Urls.ToList();
		obj.TriggerWords = TriggerWords.ToList();
		return obj;
	}

	public override string ToString()
	{
		return Name;
	}
}
