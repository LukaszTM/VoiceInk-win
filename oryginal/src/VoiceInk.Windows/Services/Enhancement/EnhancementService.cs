using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

/// <summary>AI enhancement of a transcript (AIEnhancementService).</summary>
public static class EnhancementService
{
    static DateTime _last = DateTime.MinValue;

    public static (string ProviderId, string Model) ResolveProvider(ResolvedConfig cfg)
    {
        var c = EnhancementStore.Config;
        var pid = !string.IsNullOrEmpty(cfg.AiProviderId) && AiProviders.Find(cfg.AiProviderId) != null
            ? cfg.AiProviderId : c.SelectedProviderId;
        if (string.IsNullOrEmpty(pid)) pid = AiProviders.OpenAI;
        var model = !string.IsNullOrEmpty(cfg.AiProviderId) && !string.IsNullOrEmpty(cfg.AiModel)
            ? cfg.AiModel : EnhancementCatalog.CurrentModel(pid);
        return (pid, model);
    }

    public static bool IsConfigured(ResolvedConfig cfg) => EnhancementCatalog.IsConfigured(ResolveProvider(cfg).ProviderId);

    /// <summary>Builds the system message for the given prompt and context (flags decide which context is included).</summary>
    public static string BuildSystemMessage(PromptEntry prompt, DictationContext ctx, bool selected, bool clipboard, bool screen)
        => Prompts.BuildSystemMessage(prompt, App.Instance.Settings.Vocabulary,
            selected ? ctx.SelectedText : null, clipboard ? ctx.ClipboardText : null, screen ? ctx.ScreenText : null);

    public static async Task<string> EnhanceAsync(string text, ResolvedConfig cfg, DictationContext ctx, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        var (pid, model) = ResolveProvider(cfg);
        if (!EnhancementCatalog.IsConfigured(pid)) throw EnhancementException.NotConfigured;

        var prompt = Prompts.Find(App.Instance.Settings, cfg.PromptId);
        var system = BuildSystemMessage(prompt, ctx ?? new DictationContext(), cfg.UseSelectedTextContext || EnhancementStore.Config.UseSelectedTextContext, cfg.UseClipboardContext || EnhancementStore.Config.UseClipboardContext, cfg.UseScreenContext || EnhancementStore.Config.UseScreenContext);
        var user = Prompts.WrapTranscript(text);

        if (pid is not (AiProviders.OpenRouter or AiProviders.Ollama or AiProviders.LocalCli or AiProviders.LmStudio))
        {
            var wait = TimeSpan.FromSeconds(1) - (DateTime.UtcNow - _last);
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            _last = DateTime.UtcNow;
        }

        var raw = await AiClient.CompleteAsync(pid, model, new[] { new ChatMsg("user", user) }, system, ct);
        var filtered = AIEnhancementOutputFilter.Filter(raw.Trim());
        if (filtered.Length == 0 && pid is not (AiProviders.Ollama or AiProviders.LocalCli)) throw EnhancementException.Failed;
        return filtered;
    }
}

public enum AssistantRole { User, Assistant }
public enum AssistantPhase { Inactive, Responding, Ready, SendingFollowUp, Failed }

public class AssistantMessage
{
    public Guid Id { get; } = Guid.NewGuid();
    public AssistantRole Role { get; init; }
    public string Content { get; init; } = "";
    public DateTime CreatedAt { get; } = DateTime.Now;
}

/// <summary>Conversation state of the assistant mode (AssistantSession). Mutate on the UI thread.</summary>
public class AssistantSession : INotifyPropertyChanged
{
    public ObservableCollection<AssistantMessage> Messages { get; } = new();
    AssistantPhase _phase;
    string? _error;

    public AssistantPhase Phase { get => _phase; private set { _phase = value; Raise(nameof(Phase)); Raise(nameof(IsBusy)); } }
    public string? Error { get => _error; private set { _error = value; Raise(nameof(Error)); } }
    public bool IsBusy => Phase is AssistantPhase.Responding or AssistantPhase.SendingFollowUp;
    public string ProviderId { get; private set; } = "";
    public string Model { get; private set; } = "";
    public string ModeName { get; private set; } = "";
    public string PromptName { get; private set; } = "";
    public string? SystemPrompt { get; private set; }
    public bool CanSendFollowUp => ProviderId != "" && Messages.Count > 0 && !IsBusy;

    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));

    public void Begin(string transcript, string providerId, string model, string modeName, string promptName, string system)
    {
        ProviderId = providerId; Model = model; ModeName = modeName; PromptName = promptName; SystemPrompt = system;
        Messages.Clear();
        Error = null;
        if (!string.IsNullOrWhiteSpace(transcript)) Messages.Add(new AssistantMessage { Role = AssistantRole.User, Content = transcript.Trim() });
        Phase = AssistantPhase.Responding;
        Raise(nameof(CanSendFollowUp));
    }

    public void AddUser(string text) { Messages.Add(new AssistantMessage { Role = AssistantRole.User, Content = text }); Phase = AssistantPhase.SendingFollowUp; Raise(nameof(CanSendFollowUp)); }
    public void AddAssistant(string text) { Messages.Add(new AssistantMessage { Role = AssistantRole.Assistant, Content = text.Trim() }); Phase = AssistantPhase.Ready; Raise(nameof(CanSendFollowUp)); }
    public void Fail(string message) { Error = message; Phase = AssistantPhase.Failed; Raise(nameof(CanSendFollowUp)); }
    public void Reset()
    {
        Messages.Clear(); ProviderId = Model = ModeName = PromptName = ""; SystemPrompt = null; Error = null;
        Phase = AssistantPhase.Inactive; Raise(nameof(CanSendFollowUp));
    }
}

/// <summary>Assistant mode: answers the spoken request instead of cleaning it (AssistantChatService).</summary>
public static class AssistantService
{
    public static AssistantSession Session { get; } = new();

    static void OnUi(Action a)
    {
        var d = System.Windows.Application.Current?.Dispatcher;
        if (d == null || d.CheckAccess()) a(); else d.Invoke(a);
    }

    static PromptEntry PickPrompt(ResolvedConfig cfg)
    {
        var s = App.Instance.Settings;
        // A mode that selected a non-cleaning prompt (Rewrite, Assistant or custom) is honoured; otherwise the assistant prompt.
        var id = cfg.PromptId;
        if (id == Guid.Empty || id == Prompts.DefaultId || id == Prompts.ChatId || id == Prompts.EmailId)
            id = EnhancementStore.Config.AssistantPromptId;
        var p = Prompts.All(s).FirstOrDefault(x => x.Id == id);
        return p ?? Prompts.BuiltIn.First(b => b.Id == Prompts.AssistantId);
    }

    public static async Task<string> AnswerAsync(string spokenText, ResolvedConfig cfg, DictationContext ctx, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(spokenText)) return spokenText;
        ctx ??= new DictationContext();
        var (pid, model) = EnhancementService.ResolveProvider(cfg);
        if (!EnhancementCatalog.IsConfigured(pid)) throw EnhancementException.NotConfigured;
        var prompt = PickPrompt(cfg);
        // Assistant sees whatever context the pipeline captured.
        var system = EnhancementService.BuildSystemMessage(prompt, ctx, true, true, true);
        var user = Prompts.WrapTranscript(spokenText);

        OnUi(() => Session.Begin(spokenText, pid, model, cfg.ModeName, Prompts.DisplayTitle(prompt), system));
        try
        {
            var raw = await AiClient.CompleteAsync(pid, model, new[] { new ChatMsg("user", user) }, system, ct);
            var text = AIEnhancementOutputFilter.Filter(raw.Trim());
            if (text.Length == 0 && pid != AiProviders.Ollama && pid != AiProviders.LocalCli) throw EnhancementException.Failed;
            OnUi(() => Session.AddAssistant(text));
            return text;
        }
        catch (OperationCanceledException) { OnUi(() => Session.Reset()); throw; }
        catch (Exception ex)
        {
            var msg = EnhancementFailureFormatter.Description(ex);
            OnUi(() => Session.Fail(msg));
            throw;
        }
    }

    /// <summary>Typed follow-up in the AssistantPage. Returns the assistant reply.</summary>
    public static async Task<string> SendFollowUpAsync(string text, CancellationToken ct = default)
    {
        var s = Session;
        if (!s.CanSendFollowUp || string.IsNullOrWhiteSpace(text)) return "";
        s.AddUser(text.Trim());
        try
        {
            var history = s.Messages.Select(m => new ChatMsg(m.Role == AssistantRole.User ? "user" : "assistant", m.Content)).ToList();
            var raw = await AiClient.CompleteAsync(s.ProviderId, s.Model, history, s.SystemPrompt, ct);
            var reply = AIEnhancementOutputFilter.Filter(raw.Trim());
            if (reply.Length == 0) throw EnhancementException.Failed;
            s.AddAssistant(reply);
            return reply;
        }
        catch (OperationCanceledException) { s.Fail(Loc.T("Cancelled.")); throw; }
        catch (Exception ex) { s.Fail(EnhancementFailureFormatter.Description(ex)); throw; }
    }
}
