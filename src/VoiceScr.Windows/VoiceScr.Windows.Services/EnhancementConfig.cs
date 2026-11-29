using System;
using System.Collections.Generic;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public class EnhancementConfig
{
	public string SelectedProviderId { get; set; } = "";


	public Dictionary<string, ProviderSettings> Providers { get; set; } = new Dictionary<string, ProviderSettings>();


	public int TimeoutSeconds { get; set; } = 15;


	public bool RetryOnTimeout { get; set; } = true;


	public LocalCliSettings LocalCli { get; set; } = new LocalCliSettings();


	public bool Migrated { get; set; }

	public bool UseClipboardContext { get; set; } = true;


	public bool UseSelectedTextContext { get; set; } = true;


	public bool UseScreenContext { get; set; }

	public List<string>? FillerWords { get; set; }

	public Guid AssistantPromptId { get; set; } = Prompts.AssistantId;


	public ProviderSettings For(string id)
	{
		if (!Providers.TryGetValue(id, out ProviderSettings value))
		{
			value = (Providers[id] = new ProviderSettings());
		}
		return value;
	}
}
