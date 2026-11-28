using System;
using System.Collections.Generic;
using System.Linq;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class EnhancementCatalog
{
	public static bool IsConfigured(string providerId)
	{
		AiProviderInfo aiProviderInfo = AiProviders.Find(providerId);
		if (aiProviderInfo == null)
		{
			return false;
		}
		EnhancementConfig config = EnhancementStore.Config;
		if (aiProviderInfo.Kind == ProviderKind.LocalCli)
		{
			return !string.IsNullOrWhiteSpace(config.LocalCli.Command);
		}
		if (!aiProviderInfo.RequiresKey)
		{
			return true;
		}
		return !string.IsNullOrEmpty(config.For(providerId).ApiKey);
	}

	public static IEnumerable<AiProviderInfo> ConfiguredProviders()
	{
		return AiProviders.All.Where((AiProviderInfo p) => IsConfigured(p.Id));
	}

	public static IReadOnlyList<string> ModelsFor(string providerId)
	{
		AiProviderInfo aiProviderInfo = AiProviders.Find(providerId);
		if (aiProviderInfo == null)
		{
			return Array.Empty<string>();
		}
		ProviderSettings providerSettings = EnhancementStore.Config.For(providerId);
		return aiProviderInfo.Models.Concat(providerSettings.ExtraModels).Distinct().ToList();
	}

	public static string CurrentModel(string providerId)
	{
		AiProviderInfo aiProviderInfo = AiProviders.Find(providerId);
		string model = EnhancementStore.Config.For(providerId).Model;
		object obj;
		if (string.IsNullOrWhiteSpace(model))
		{
			obj = aiProviderInfo?.DefaultModel;
			if (obj == null)
			{
				return "";
			}
		}
		else
		{
			obj = model;
		}
		return (string)obj;
	}

	public static IReadOnlyList<PromptEntry> PromptList(AppSettings s)
	{
		return Prompts.All(s).ToList();
	}
}
