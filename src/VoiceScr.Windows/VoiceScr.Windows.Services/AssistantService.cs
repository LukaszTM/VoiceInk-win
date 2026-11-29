using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class AssistantService
{
	public static AssistantSession Session { get; } = new AssistantSession();


	private static void OnUi(Action a)
	{
		Dispatcher dispatcher = Application.Current?.Dispatcher;
		if (dispatcher == null || dispatcher.CheckAccess())
		{
			a();
		}
		else
		{
			dispatcher.Invoke(a);
		}
	}

	private static PromptEntry PickPrompt(ResolvedConfig cfg)
	{
		AppSettings settings = App.Instance.Settings;
		Guid id = cfg.PromptId;
		if (id == Guid.Empty || id == Prompts.DefaultId || id == Prompts.ChatId || id == Prompts.EmailId)
		{
			id = EnhancementStore.Config.AssistantPromptId;
		}
		return Prompts.All(settings).FirstOrDefault((PromptEntry x) => x.Id == id) ?? Prompts.BuiltIn.First((PromptEntry b) => b.Id == Prompts.AssistantId);
	}

	public static async Task<string> AnswerAsync(string spokenText, ResolvedConfig cfg, DictationContext ctx, CancellationToken ct = default(CancellationToken))
	{
		string spokenText2 = spokenText;
		ResolvedConfig cfg2 = cfg;
		if (string.IsNullOrWhiteSpace(spokenText2))
		{
			return spokenText2;
		}
		if (ctx == null)
		{
			ctx = new DictationContext();
		}
		var (pid, model) = EnhancementService.ResolveProvider(cfg2);
		if (!EnhancementCatalog.IsConfigured(pid))
		{
			throw EnhancementException.NotConfigured;
		}
		PromptEntry prompt = PickPrompt(cfg2);
		string system = EnhancementService.BuildSystemMessage(prompt, ctx, selected: true, clipboard: true, screen: true);
		string content = Prompts.WrapTranscript(spokenText2);
		OnUi(delegate
		{
			Session.Begin(spokenText2, pid, model, cfg2.ModeName, Prompts.DisplayTitle(prompt), system);
		});
		try
		{
			string text = AIEnhancementOutputFilter.Filter((await AiClient.CompleteAsync(pid, model, new ChatMsg[1]
			{
				new ChatMsg("user", content)
			}, system, ct)).Trim());
			if (text.Length == 0 && pid != "ollama" && pid != "localcli")
			{
				throw EnhancementException.Failed;
			}
			OnUi(delegate
			{
				Session.AddAssistant(text);
			});
			return text;
		}
		catch (OperationCanceledException)
		{
			OnUi(delegate
			{
				Session.Reset();
			});
			throw;
		}
		catch (Exception ex2)
		{
			string msg = EnhancementFailureFormatter.Description(ex2);
			OnUi(delegate
			{
				Session.Fail(msg);
			});
			throw;
		}
	}

	public static async Task<string> SendFollowUpAsync(string text, CancellationToken ct = default(CancellationToken))
	{
		AssistantSession s = Session;
		if (!s.CanSendFollowUp || string.IsNullOrWhiteSpace(text))
		{
			return "";
		}
		s.AddUser(text.Trim());
		try
		{
			List<ChatMsg> messages = s.Messages.Select((AssistantMessage m) => new ChatMsg((m.Role == AssistantRole.User) ? "user" : "assistant", m.Content)).ToList();
			string text2 = AIEnhancementOutputFilter.Filter((await AiClient.CompleteAsync(s.ProviderId, s.Model, messages, s.SystemPrompt, ct)).Trim());
			if (text2.Length == 0)
			{
				throw EnhancementException.Failed;
			}
			s.AddAssistant(text2);
			return text2;
		}
		catch (OperationCanceledException)
		{
			s.Fail(Loc.T("Cancelled."));
			throw;
		}
		catch (Exception ex2)
		{
			s.Fail(EnhancementFailureFormatter.Description(ex2));
			throw;
		}
	}
}
