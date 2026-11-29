using System;
using System.Linq;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class EnhancementStore
{
	private static EnhancementConfig? _cfg;

	private static readonly object Lock = new object();

	public static EnhancementConfig Config
	{
		get
		{
			lock (Lock)
			{
				if (_cfg != null)
				{
					return _cfg;
				}
				_cfg = JsonStore.Load<EnhancementConfig>("enhancement");
				Migrate(_cfg);
				return _cfg;
			}
		}
	}

	public static void Save()
	{
		lock (Lock)
		{
			JsonStore.Save("enhancement", Config);
		}
	}

	private static void Migrate(EnhancementConfig c)
	{
		if (c.Migrated)
		{
			return;
		}
		c.Migrated = true;
		try
		{
			AppSettings appSettings = App.Instance?.Settings;
			if (appSettings != null && !string.IsNullOrEmpty(appSettings.ApiKeyProtected))
			{
				string url = (appSettings.ApiBaseUrl ?? "").TrimEnd('/');
				AiProviderInfo aiProviderInfo = AiProviders.All.FirstOrDefault((AiProviderInfo p) => p.Kind == ProviderKind.OpenAICompat && p.DefaultBaseUrl != "" && string.Equals(p.DefaultBaseUrl.TrimEnd('/'), url, StringComparison.OrdinalIgnoreCase));
				if (aiProviderInfo == null && url.Contains("openrouter.ai", StringComparison.OrdinalIgnoreCase))
				{
					aiProviderInfo = AiProviders.Find("openrouter");
				}
				if (aiProviderInfo == null && url.Contains("11434"))
				{
					aiProviderInfo = AiProviders.Find("ollama");
				}
				if (aiProviderInfo == null)
				{
					aiProviderInfo = AiProviders.Find("custom");
				}
				ProviderSettings providerSettings = c.For(aiProviderInfo.Id);
				providerSettings.ApiKeyProtected = appSettings.ApiKeyProtected;
				providerSettings.Model = appSettings.ApiModel;
				if (aiProviderInfo.Id == "custom")
				{
					providerSettings.BaseUrl = url;
				}
				if (aiProviderInfo.Id == "ollama")
				{
					providerSettings.BaseUrl = url.Replace("/v1", "");
				}
				if (aiProviderInfo.Id == "custom" && !string.IsNullOrEmpty(appSettings.ApiModel))
				{
					providerSettings.ExtraModels.Add(appSettings.ApiModel);
				}
				c.SelectedProviderId = aiProviderInfo.Id;
			}
		}
		catch
		{
		}
		if (string.IsNullOrEmpty(c.SelectedProviderId))
		{
			c.SelectedProviderId = "openai";
		}
		try
		{
			JsonStore.Save("enhancement", c);
		}
		catch
		{
		}
	}
}
