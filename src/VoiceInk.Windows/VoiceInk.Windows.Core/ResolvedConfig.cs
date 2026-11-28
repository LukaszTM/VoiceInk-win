using System;
using System.Collections.Generic;

namespace VoiceInk.Windows.Core;

public class ResolvedConfig
{
	public Guid? ModeId { get; set; }

	public string ModeName { get; set; } = "Default";


	public string ModelId { get; set; } = "ggml-base";


	public string Language { get; set; } = "auto";


	public bool EnhanceEnabled { get; set; }

	public Guid PromptId { get; set; } = Prompts.DefaultId;


	public string AiProviderId { get; set; } = "";


	public string AiModel { get; set; } = "";


	public bool UseClipboardContext { get; set; }

	public bool UseSelectedTextContext { get; set; }

	public bool UseScreenContext { get; set; }

	public AutoSendKey AutoSend { get; set; }

	public bool IsAssistant { get; set; }

	public string PasteMethod { get; set; } = "clipboard";


	public Dictionary<string, string> Extra { get; set; } = new Dictionary<string, string>();

}
