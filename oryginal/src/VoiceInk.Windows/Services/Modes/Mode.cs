using System;
using System.Collections.Generic;
using System.Linq;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public class AppTrigger
{
    /// <summary>Display name, e.g. "Microsoft Outlook".</summary>
    public string Name { get; set; } = "";
    /// <summary>Process name without ".exe" (case-insensitive), e.g. "OUTLOOK". May be empty if ExePath is set.</summary>
    public string Process { get; set; } = "";
    /// <summary>Optional full executable path (exact match when set and Process is empty).</summary>
    public string ExePath { get; set; } = "";

    public string Key => !string.IsNullOrEmpty(Process) ? NormProc(Process) : (ExePath ?? "").ToLowerInvariant();
    public static string NormProc(string p)
    {
        p = (p ?? "").Trim().ToLowerInvariant();
        return p.EndsWith(".exe") ? p[..^4] : p;
    }
    public override string ToString() => string.IsNullOrEmpty(Name) ? Process : Name;
}

/// <summary>A dictation profile (port of VoiceInk ModeConfig for Windows).</summary>
public class Mode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "New Mode";
    public string Icon { get; set; } = "\U0001F3A4";
    public bool Enabled { get; set; } = true;
    public bool IsDefault { get; set; }

    /// <summary>Empty = use global model.</summary>
    public string ModelId { get; set; } = "";
    /// <summary>Empty = use global language.</summary>
    public string Language { get; set; } = "";
    /// <summary>null = follow global AI enhancement switch.</summary>
    public bool? EnhanceEnabled { get; set; }
    /// <summary>null = global active prompt.</summary>
    public Guid? PromptId { get; set; }
    public string AiProviderId { get; set; } = "";
    /// <summary>Empty = global model.</summary>
    public string AiModel { get; set; } = "";

    public bool UseClipboardContext { get; set; }
    public bool UseSelectedTextContext { get; set; }
    public bool UseScreenContext { get; set; }
    public AutoSendKey AutoSend { get; set; } = AutoSendKey.None;
    /// <summary>"clipboard" | "typing"</summary>
    public string PasteMethod { get; set; } = "clipboard";
    public bool IsAssistant { get; set; }

    public List<AppTrigger> Apps { get; set; } = new();
    /// <summary>Website patterns: "github.com", "mail.google.com", "docs.google.com/document".</summary>
    public List<string> Urls { get; set; } = new();
    /// <summary>Spoken phrases at the start/end of a transcript that switch to this mode.</summary>
    public List<string> TriggerWords { get; set; } = new();

    public Mode Clone()
    {
        var m = (Mode)MemberwiseClone();
        m.Apps = Apps.Select(a => new AppTrigger { Name = a.Name, Process = a.Process, ExePath = a.ExePath }).ToList();
        m.Urls = Urls.ToList();
        m.TriggerWords = TriggerWords.ToList();
        return m;
    }

    public override string ToString() => Name;
}

public class ModeStoreData
{
    public List<Mode> Modes { get; set; } = new();
    public Guid? ActiveId { get; set; }
    public bool Seeded { get; set; }
}

/// <summary>Trigger templates (port of TriggerTemplateCatalog, Windows apps).</summary>
public record TriggerTemplate(string Id, string Name, string Icon, (string Name, string Process)[] Apps, string[] Websites);

public static class TriggerTemplates
{
    public static readonly TriggerTemplate[] All =
    {
        new("ai", "AI", "✨", new[]
        {
            ("ChatGPT", "ChatGPT"), ("Claude", "Claude"), ("Cursor", "Cursor"), ("Windsurf", "Windsurf"),
            ("LM Studio", "LM Studio"), ("Ollama", "ollama app"), ("Jan", "Jan"), ("Visual Studio Code", "Code"),
            ("IntelliJ IDEA", "idea64"), ("WebStorm", "webstorm64"), ("PyCharm", "pycharm64"), ("Perplexity", "Perplexity"),
        }, new[] { "chatgpt.com", "chat.openai.com", "claude.ai", "perplexity.ai", "gemini.google.com", "copilot.microsoft.com", "grok.com" }),
        new("email", "Email", "✉️", new[]
        {
            ("Outlook", "OUTLOOK"), ("Outlook (new)", "olk"), ("Windows Mail", "HxOutlook"), ("Thunderbird", "thunderbird"),
            ("eM Client", "MailClient"), ("Mailspring", "mailspring"), ("Proton Mail", "Proton Mail"), ("Spark", "Spark"),
            ("Mailbird", "Mailbird"), ("Superhuman", "Superhuman"), ("Missive", "Missive"),
        }, new[] { "mail.google.com", "gmail.com", "outlook.live.com", "outlook.office.com", "mail.proton.me", "app.superhuman.com", "app.shortwave.com", "hey.com", "fastmail.com", "missiveapp.com" }),
        new("chat", "Messaging", "\U0001F4AC", new[]
        {
            ("Slack", "slack"), ("Discord", "Discord"), ("Microsoft Teams", "ms-teams"), ("Teams (classic)", "Teams"),
            ("WhatsApp", "WhatsApp"), ("Telegram", "Telegram"), ("Signal", "Signal"), ("Messenger", "Messenger"),
            ("Viber", "Viber"), ("LINE", "LINE"), ("WeChat", "WeChat"), ("Element", "Element"), ("Beeper", "Beeper"),
        }, new[] { "slack.com", "discord.com", "teams.microsoft.com", "web.whatsapp.com", "web.telegram.org", "messenger.com", "messages.google.com", "chat.google.com", "app.element.io", "web.wechat.com", "line.me" }),
        new("writing", "Writing", "✍️", new[]
        {
            ("Word", "WINWORD"), ("Notepad", "notepad"), ("Notion", "Notion"), ("Obsidian", "Obsidian"), ("Typora", "Typora"),
            ("Evernote", "Evernote"), ("OneNote", "ONENOTE"), ("Scrivener", "Scrivener"), ("Joplin", "Joplin"), ("Craft", "Craft"),
        }, new[] { "docs.google.com", "notion.so", "medium.com", "dropbox.com/paper", "craft.do", "bear.app" }),
    };

    public static void Apply(Mode m, TriggerTemplate t)
    {
        foreach (var (n, p) in t.Apps)
            if (!m.Apps.Any(a => a.Key == AppTrigger.NormProc(p))) m.Apps.Add(new AppTrigger { Name = n, Process = p });
        foreach (var w in t.Websites)
            if (!m.Urls.Any(u => ModeService.CleanUrl(u) == ModeService.CleanUrl(w))) m.Urls.Add(w);
    }
}

/// <summary>Starter modes (port of StarterModeCatalog).</summary>
public static class StarterModes
{
    public static readonly (string Kind, Guid Id, string Description)[] Kinds =
    {
        ("Dictation", Guid.Parse("10000000-0000-0000-0000-000000000001"), "Fast transcription, follows your global AI setting."),
        ("Enhancement", Guid.Parse("10000000-0000-0000-0000-000000000002"), "Clean up dictated text while preserving your meaning."),
        ("Email", Guid.Parse("10000000-0000-0000-0000-000000000003"), "Turn a rough thought into a clean email."),
        ("Rewrite", Guid.Parse("10000000-0000-0000-0000-000000000004"), "Rewrite selected or dictated text with better clarity."),
        ("Assistant", Guid.Parse("10000000-0000-0000-0000-000000000005"), "Ask a question and get an answer."),
    };

    public static Mode Create(string kind)
    {
        var id = Kinds.First(k => k.Kind == kind).Id;
        switch (kind)
        {
            case "Dictation":
                return new Mode { Id = id, Name = "Dictation", Icon = "\U0001F3A4", IsDefault = true };
            case "Enhancement":
                return new Mode { Id = id, Name = "Enhancement", Icon = "✨", EnhanceEnabled = true, PromptId = Prompts.DefaultId, UseSelectedTextContext = true, UseScreenContext = true };
            case "Email":
                var m = new Mode { Id = id, Name = "Email", Icon = "✉️", EnhanceEnabled = true, PromptId = Prompts.EmailId, UseClipboardContext = true, UseSelectedTextContext = true, UseScreenContext = true };
                TriggerTemplates.Apply(m, TriggerTemplates.All.First(t => t.Id == "email"));
                return m;
            case "Rewrite":
                return new Mode { Id = id, Name = "Rewrite", Icon = "\U0001F4DD", EnhanceEnabled = true, PromptId = Prompts.DefaultId, UseSelectedTextContext = true };
            default:
                return new Mode { Id = id, Name = "Assistant", Icon = "\U0001F916", EnhanceEnabled = true, IsAssistant = true };
        }
    }
}

public enum ModeIssueLevel { Error, Warning }
public record ModeIssue(ModeIssueLevel Level, string Message);

/// <summary>Port of ModeValidator (+ extra warnings).</summary>
public static class ModeValidator
{
    public static List<ModeIssue> Validate(Mode m, IReadOnlyList<Mode> all)
    {
        var r = new List<ModeIssue>();
        if (string.IsNullOrWhiteSpace(m.Name)) r.Add(new(ModeIssueLevel.Error, Loc.T("Mode name cannot be empty.")));
        else if (all.Any(o => o.Id != m.Id && string.Equals(o.Name.Trim(), m.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            r.Add(new(ModeIssueLevel.Error, Loc.F("A mode named '{0}' already exists.", m.Name)));
        if (m.EnhanceEnabled == true && !m.IsAssistant && !string.IsNullOrEmpty(m.AiProviderId) && string.IsNullOrWhiteSpace(m.AiModel))
            r.Add(new(ModeIssueLevel.Error, Loc.T("Enter a model ID for AI enhancement.")));
        foreach (var a in m.Apps)
            foreach (var o in all.Where(o => o.Id != m.Id))
                if (a.Key.Length > 0 && o.Apps.Any(x => x.Key == a.Key))
                    r.Add(new(ModeIssueLevel.Warning, Loc.F("The app '{0}' is also configured in mode '{1}' (the first mode in the list wins).", a, o.Name)));
        foreach (var u in m.Urls)
            foreach (var o in all.Where(o => o.Id != m.Id))
                if (o.Urls.Any(x => ModeService.CleanUrl(x) == ModeService.CleanUrl(u)))
                    r.Add(new(ModeIssueLevel.Warning, Loc.F("The website '{0}' is also configured in mode '{1}'.", u, o.Name)));
        foreach (var w in m.TriggerWords.Where(w => !string.IsNullOrWhiteSpace(w)))
            foreach (var o in all.Where(o => o.Id != m.Id))
                if (o.TriggerWords.Any(x => string.Equals(x.Trim(), w.Trim(), StringComparison.OrdinalIgnoreCase)))
                    r.Add(new(ModeIssueLevel.Warning, Loc.F("The trigger word '{0}' is also used by mode '{1}'.", w, o.Name)));
        if (m.IsAssistant && m.EnhanceEnabled == false)
            r.Add(new(ModeIssueLevel.Warning, Loc.T("Assistant needs an AI provider; AI enhancement is switched off for this mode.")));
        if (m.Enabled && m.Apps.Count == 0 && m.Urls.Count == 0 && m.TriggerWords.Count == 0 && !m.IsDefault)
            r.Add(new(ModeIssueLevel.Warning, Loc.T("No triggers: this mode is only used when you switch to it manually.")));
        if (m.PasteMethod == "typing" && m.AutoSend != AutoSendKey.None)
            r.Add(new(ModeIssueLevel.Warning, Loc.T("Auto-send is pressed right after typing; some apps may need the clipboard method.")));
        return r;
    }
}
