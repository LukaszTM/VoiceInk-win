using System.Collections.Generic;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public sealed class PasteSettings
{
	private static PasteSettings? _cur;

	public string Method { get; set; } = "auto";


	public bool CtrlShiftVInTerminals { get; set; } = true;


	public List<string> TerminalApps { get; set; } = new List<string>
	{
		"windowsterminal", "wt", "cmd", "conhost", "openconsole", "powershell", "pwsh", "wezterm-gui", "alacritty", "mintty",
		"putty", "kitty", "tabby", "hyper", "termius", "ubuntu", "wsl", "wslhost"
	};


	public int RestoreDelayMs { get; set; } = 400;


	public bool SmartPunctuation { get; set; }

	public bool AutoCapitalize { get; set; }

	public bool TrailingSpace { get; set; }

	public bool NewlineAsShiftEnter { get; set; } = true;


	public int AutoSendDelayMs { get; set; } = 150;


	public bool ExcludeFromClipboardHistory { get; set; } = true;


	public int MaxTypingChars { get; set; } = 4000;


	public static PasteSettings Current => _cur ?? (_cur = JsonStore.Load<PasteSettings>("paste"));

	public void Save()
	{
		try
		{
			JsonStore.Save("paste", this);
		}
		catch
		{
		}
	}
}
