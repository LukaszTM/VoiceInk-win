using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class PasteService
{
	private sealed record Target(nint Hwnd, uint Pid, string Exe, string ClassName, bool Elevated);

	private static readonly string[] SaveFormats = new string[11]
	{
		DataFormats.UnicodeText,
		DataFormats.Text,
		DataFormats.OemText,
		DataFormats.Html,
		DataFormats.Rtf,
		DataFormats.CommaSeparatedValue,
		DataFormats.FileDrop,
		DataFormats.Bitmap,
		"PNG",
		"FileName",
		"FileNameW"
	};

	private static bool _selfElevated;

	private static bool _selfChecked;

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint h, out uint pid);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetClassName(nint h, StringBuilder sb, int max);

	[DllImport("user32.dll")]
	private static extern short GetAsyncKeyState(int vk);

	[DllImport("kernel32.dll")]
	private static extern nint OpenProcess(uint access, bool inherit, uint pid);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint h);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern bool QueryFullProcessImageName(nint h, int flags, StringBuilder sb, ref int size);

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool OpenProcessToken(nint proc, uint access, out nint token);

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool GetTokenInformation(nint token, int cls, out int info, int len, out int ret);

	public static async Task PasteAsync(string text, ResolvedConfig cfg)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		PasteSettings s = PasteSettings.Current;
		bool restore = (App.Instance?.Settings)?.RestoreClipboard ?? true;
		Target target = Probe();
		string block = BlockReason(target);
		if (block == null && (s.SmartPunctuation || s.AutoCapitalize))
		{
			(string, string)? tuple = await TextContextReader.ReadAsync();
			if (s.AutoCapitalize)
			{
				text = Capitalize(text, tuple?.Item1);
			}
			if (s.SmartPunctuation && tuple.HasValue)
			{
				text = SmartPunctuation.Adjusted(text, tuple.Value.Item1, tuple.Value.Item2);
			}
		}
		if (s.TrailingSpace && text.Length > 0)
		{
			string text2 = text;
			if (!char.IsWhiteSpace(text2[text2.Length - 1]))
			{
				text += " ";
			}
		}
		if (block != null)
		{
			SetClipboard(text, excludeFromHistory: false);
			App.Instance?.Notify("VoiceInk", Loc.F("Text copied to clipboard ({0}).", block));
			return;
		}
		await WaitForModifiersReleased();
		string text3 = ((!(s.Method == "auto")) ? s.Method : ((cfg.PasteMethod == "typing") ? "typing" : "clipboard"));
		if (text3 == "typing" && text.Length > s.MaxTypingChars)
		{
			text3 = "clipboard";
		}
		if (text3 == "typing")
		{
			if (!(await TextPaster.TypeAsync(text, s.NewlineAsShiftEnter)))
			{
				App.Instance?.Notify("VoiceInk", Loc.T("Typing was blocked by the target window."));
			}
		}
		else
		{
			bool ctrlShift = s.CtrlShiftVInTerminals && IsTerminal(target, s);
			await PasteClipboardAsync(text, restore, ctrlShift);
		}
		if (cfg.AutoSend != 0)
		{
			await Task.Delay(Math.Max(50, s.AutoSendDelayMs));
			switch (cfg.AutoSend)
			{
			case AutoSendKey.Enter:
				TextPaster.Chord(13);
				break;
			case AutoSendKey.CtrlEnter:
				TextPaster.Chord(13, 17);
				break;
			case AutoSendKey.ShiftEnter:
				TextPaster.Chord(13, 16);
				break;
			}
		}
	}

	public static async Task PasteClipboardAsync(string text, bool restore, bool ctrlShift)
	{
		PasteSettings s = PasteSettings.Current;
		DataObject saved = (restore ? Snapshot() : null);
		SetClipboard(text, s.ExcludeFromClipboardHistory);
		await Task.Delay(60);
		if (ctrlShift)
		{
			TextPaster.CtrlShiftV();
		}
		else
		{
			TextPaster.CtrlV();
		}
		if (!restore)
		{
			return;
		}
		await Task.Delay(Math.Clamp(s.RestoreDelayMs, 100, 3000));
		try
		{
			if (Clipboard.ContainsText() && Clipboard.GetText() == text)
			{
				if (saved != null && saved.GetFormats().Length != 0)
				{
					Clipboard.SetDataObject(saved, copy: true);
				}
				else
				{
					Clipboard.Clear();
				}
			}
		}
		catch
		{
		}
	}

	private static DataObject? Snapshot()
	{
		for (int i = 0; i < 3; i++)
		{
			try
			{
				IDataObject dataObject = Clipboard.GetDataObject();
				DataObject dataObject2 = new DataObject();
				if (dataObject == null)
				{
					return dataObject2;
				}
				string[] saveFormats = SaveFormats;
				foreach (string format in saveFormats)
				{
					try
					{
						if (dataObject.GetDataPresent(format, autoConvert: false))
						{
							object obj = dataObject.GetData(format, autoConvert: false);
							if (obj is MemoryStream memoryStream)
							{
								obj = new MemoryStream(memoryStream.ToArray());
							}
							if (obj != null)
							{
								dataObject2.SetData(format, obj);
							}
						}
					}
					catch
					{
					}
				}
				return dataObject2;
			}
			catch
			{
				Thread.Sleep(30);
			}
		}
		return null;
	}

	private static void SetClipboard(string text, bool excludeFromHistory)
	{
		for (int i = 0; i < 6; i++)
		{
			try
			{
				DataObject dataObject = new DataObject();
				dataObject.SetText(text, TextDataFormat.UnicodeText);
				if (excludeFromHistory)
				{
					dataObject.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4] { 1, 0, 0, 0 }));
					dataObject.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]));
					dataObject.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4]));
				}
				Clipboard.SetDataObject(dataObject, copy: true);
				return;
			}
			catch
			{
				Thread.Sleep(40);
			}
		}
		try
		{
			Clipboard.SetText(text);
		}
		catch
		{
		}
	}

	private static string Capitalize(string text, string? before)
	{
		int i;
		for (i = 0; i < text.Length && char.IsWhiteSpace(text[i]); i++)
		{
		}
		if (i >= text.Length || !char.IsLower(text[i]))
		{
			return text;
		}
		if (before != null && !SmartPunctuation.StartsSentence(before))
		{
			return text;
		}
		ReadOnlySpan<char> readOnlySpan = text.Substring(0, i);
		char reference = char.ToUpperInvariant(text[i]);
		ReadOnlySpan<char> readOnlySpan2 = new ReadOnlySpan<char>(ref reference);
		int num = i + 1;
		return string.Concat(readOnlySpan, readOnlySpan2, text.Substring(num, text.Length - num));
	}

	private static Target? Probe()
	{
		try
		{
			nint foregroundWindow = GetForegroundWindow();
			if (foregroundWindow == IntPtr.Zero)
			{
				return null;
			}
			GetWindowThreadProcessId(foregroundWindow, out var pid);
			StringBuilder stringBuilder = new StringBuilder(128);
			GetClassName(foregroundWindow, stringBuilder, 128);
			string exe = "";
			bool elevated = false;
			nint num = OpenProcess(4096u, inherit: false, pid);
			if (num != IntPtr.Zero)
			{
				try
				{
					StringBuilder stringBuilder2 = new StringBuilder(520);
					int size = stringBuilder2.Capacity;
					if (QueryFullProcessImageName(num, 0, stringBuilder2, ref size))
					{
						exe = Path.GetFileNameWithoutExtension(stringBuilder2.ToString()).ToLowerInvariant();
					}
					if (OpenProcessToken(num, 8u, out var token))
					{
						try
						{
							if (GetTokenInformation(token, 20, out var info, 4, out var _))
							{
								elevated = info != 0;
							}
						}
						finally
						{
							CloseHandle(token);
						}
					}
				}
				finally
				{
					CloseHandle(num);
				}
			}
			return new Target(foregroundWindow, pid, exe, stringBuilder.ToString(), elevated);
		}
		catch
		{
			return null;
		}
	}

	private static bool SelfElevated()
	{
		if (!_selfChecked)
		{
			_selfChecked = true;
			try
			{
				using WindowsIdentity ntIdentity = WindowsIdentity.GetCurrent();
				_selfElevated = new WindowsPrincipal(ntIdentity).IsInRole(WindowsBuiltInRole.Administrator);
			}
			catch
			{
			}
		}
		return _selfElevated;
	}

	private static string? BlockReason(Target? t)
	{
		if (t == null)
		{
			return Loc.T("no window has focus");
		}
		bool flag;
		switch (t.ClassName)
		{
		case "Progman":
		case "WorkerW":
		case "Shell_TrayWnd":
		case "Shell_SecondaryTrayWnd":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return Loc.T("the desktop has focus");
		}
		if (t.Elevated && !SelfElevated())
		{
			return Loc.T("the focused app runs as administrator");
		}
		return null;
	}

	private static bool IsTerminal(Target? t, PasteSettings s)
	{
		Target t2 = t;
		if (t2 != null && t2.Exe.Length > 0)
		{
			return s.TerminalApps.Exists((string a) => string.Equals(a, t2.Exe, StringComparison.OrdinalIgnoreCase));
		}
		return false;
	}

	private static async Task WaitForModifiersReleased()
	{
		int[] keys = new int[6] { 160, 161, 164, 165, 91, 92 };
		for (int i = 0; i < 25; i++)
		{
			bool flag = false;
			int[] array = keys;
			for (int j = 0; j < array.Length; j++)
			{
				if (((uint)GetAsyncKeyState(array[j]) & 0x8000u) != 0)
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				break;
			}
			await Task.Delay(30);
		}
	}
}
