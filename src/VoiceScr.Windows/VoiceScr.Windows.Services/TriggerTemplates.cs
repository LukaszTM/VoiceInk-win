using System.Linq;

namespace VoiceScr.Windows.Services;

public static class TriggerTemplates
{
	public static readonly TriggerTemplate[] All = new TriggerTemplate[4]
	{
		new TriggerTemplate("ai", "AI", "✨", new(string, string)[12]
		{
			("ChatGPT", "ChatGPT"),
			("Claude", "Claude"),
			("Cursor", "Cursor"),
			("Windsurf", "Windsurf"),
			("LM Studio", "LM Studio"),
			("Ollama", "ollama app"),
			("Jan", "Jan"),
			("Visual Studio Code", "Code"),
			("IntelliJ IDEA", "idea64"),
			("WebStorm", "webstorm64"),
			("PyCharm", "pycharm64"),
			("Perplexity", "Perplexity")
		}, new string[7] { "chatgpt.com", "chat.openai.com", "claude.ai", "perplexity.ai", "gemini.google.com", "copilot.microsoft.com", "grok.com" }),
		new TriggerTemplate("email", "Email", "✉\ufe0f", new(string, string)[11]
		{
			("Outlook", "OUTLOOK"),
			("Outlook (new)", "olk"),
			("Windows Mail", "HxOutlook"),
			("Thunderbird", "thunderbird"),
			("eM Client", "MailClient"),
			("Mailspring", "mailspring"),
			("Proton Mail", "Proton Mail"),
			("Spark", "Spark"),
			("Mailbird", "Mailbird"),
			("Superhuman", "Superhuman"),
			("Missive", "Missive")
		}, new string[10] { "mail.google.com", "gmail.com", "outlook.live.com", "outlook.office.com", "mail.proton.me", "app.superhuman.com", "app.shortwave.com", "hey.com", "fastmail.com", "missiveapp.com" }),
		new TriggerTemplate("chat", "Messaging", "\ud83d\udcac", new(string, string)[13]
		{
			("Slack", "slack"),
			("Discord", "Discord"),
			("Microsoft Teams", "ms-teams"),
			("Teams (classic)", "Teams"),
			("WhatsApp", "WhatsApp"),
			("Telegram", "Telegram"),
			("Signal", "Signal"),
			("Messenger", "Messenger"),
			("Viber", "Viber"),
			("LINE", "LINE"),
			("WeChat", "WeChat"),
			("Element", "Element"),
			("Beeper", "Beeper")
		}, new string[11]
		{
			"slack.com", "discord.com", "teams.microsoft.com", "web.whatsapp.com", "web.telegram.org", "messenger.com", "messages.google.com", "chat.google.com", "app.element.io", "web.wechat.com",
			"line.me"
		}),
		new TriggerTemplate("writing", "Writing", "✍\ufe0f", new(string, string)[10]
		{
			("Word", "WINWORD"),
			("Notepad", "notepad"),
			("Notion", "Notion"),
			("Obsidian", "Obsidian"),
			("Typora", "Typora"),
			("Evernote", "Evernote"),
			("OneNote", "ONENOTE"),
			("Scrivener", "Scrivener"),
			("Joplin", "Joplin"),
			("Craft", "Craft")
		}, new string[6] { "docs.google.com", "notion.so", "medium.com", "dropbox.com/paper", "craft.do", "bear.app" })
	};

	public static void Apply(Mode m, TriggerTemplate t)
	{
		(string, string)[] apps = t.Apps;
		for (int i = 0; i < apps.Length; i++)
		{
			var (name, p) = apps[i];
			if (!m.Apps.Any((AppTrigger a) => a.Key == AppTrigger.NormProc(p)))
			{
				m.Apps.Add(new AppTrigger
				{
					Name = name,
					Process = p
				});
			}
		}
		string[] websites = t.Websites;
		foreach (string w in websites)
		{
			if (!m.Urls.Any((string u) => ModeService.CleanUrl(u) == ModeService.CleanUrl(w)))
			{
				m.Urls.Add(w);
			}
		}
	}
}
