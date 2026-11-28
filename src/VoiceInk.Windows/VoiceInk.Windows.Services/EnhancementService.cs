using System;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class EnhancementService
{
	private static DateTime _last = DateTime.MinValue;

	public static (string ProviderId, string Model) ResolveProvider(ResolvedConfig cfg)
	{
		EnhancementConfig config = EnhancementStore.Config;
		string text = ((!string.IsNullOrEmpty(cfg.AiProviderId) && AiProviders.Find(cfg.AiProviderId) != null) ? cfg.AiProviderId : config.SelectedProviderId);
		if (string.IsNullOrEmpty(text))
		{
			text = "openai";
		}
		string item = ((!string.IsNullOrEmpty(cfg.AiProviderId) && !string.IsNullOrEmpty(cfg.AiModel)) ? cfg.AiModel : EnhancementCatalog.CurrentModel(text));
		return (ProviderId: text, Model: item);
	}

	public static bool IsConfigured(ResolvedConfig cfg)
	{
		return EnhancementCatalog.IsConfigured(ResolveProvider(cfg).ProviderId);
	}

	public static string BuildSystemMessage(PromptEntry prompt, DictationContext ctx, bool selected, bool clipboard, bool screen)
	{
		return Prompts.BuildSystemMessage(prompt, App.Instance.Settings.Vocabulary, selected ? ctx.SelectedText : null, clipboard ? ctx.ClipboardText : null, screen ? ctx.ScreenText : null);
	}

	public static async Task<string> EnhanceAsync(string text, ResolvedConfig cfg, DictationContext ctx, CancellationToken ct = default(CancellationToken))
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return text;
		}
		var (pid, model) = ResolveProvider(cfg);
		if (!EnhancementCatalog.IsConfigured(pid))
		{
			throw EnhancementException.NotConfigured;
		}
		PromptEntry prompt = Prompts.Find(App.Instance.Settings, cfg.PromptId);
		string system = BuildSystemMessage(prompt, ctx ?? new DictationContext(), cfg.UseSelectedTextContext || EnhancementStore.Config.UseSelectedTextContext, cfg.UseClipboardContext || EnhancementStore.Config.UseClipboardContext, cfg.UseScreenContext || EnhancementStore.Config.UseScreenContext);
		string user = Prompts.WrapTranscript(text);
		bool flag;
		switch (pid)
		{
		case "openrouter":
		case "ollama":
		case "localcli":
		case "lmstudio":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			TimeSpan timeSpan = TimeSpan.FromSeconds(1L) - (DateTime.UtcNow - _last);
			if (timeSpan > TimeSpan.Zero)
			{
				await Task.Delay(timeSpan, ct);
			}
			_last = DateTime.UtcNow;
		}
		string text2 = AIEnhancementOutputFilter.Filter((await AiClient.CompleteAsync(pid, model, new ChatMsg[1]
		{
			new ChatMsg("user", user)
		}, system, ct)).Trim());
		flag = text2.Length == 0;
		if (flag)
		{
			string text3 = pid;
			bool flag2 = ((text3 == "ollama" || text3 == "localcli") ? true : false);
			flag = !flag2;
		}
		if (flag)
		{
			throw EnhancementException.Failed;
		}
		return text2;
	}
}
