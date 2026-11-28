using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Automation;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class ActiveWindowService
{
	private static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"chrome", "msedge", "firefox", "brave", "vivaldi", "opera", "opera_gx", "arc", "chromium", "iexplore",
		"zen", "librewolf", "waterfox", "thorium"
	};

	private const int UrlBudgetMs = 250;

	private static (nint hwnd, string title, long tick, string? url) _cache;

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint h, out uint pid);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowText(nint h, StringBuilder sb, int max);

	public static bool IsBrowser(string processName)
	{
		return Browsers.Contains(AppTrigger.NormProc(processName));
	}

	public static WindowInfo Get()
	{
		try
		{
			nint foregroundWindow = GetForegroundWindow();
			StringBuilder stringBuilder = new StringBuilder(512);
			GetWindowText(foregroundWindow, stringBuilder, stringBuilder.Capacity);
			GetWindowThreadProcessId(foregroundWindow, out var pid);
			using Process process = Process.GetProcessById((int)pid);
			string exePath = "";
			try
			{
				exePath = process.MainModule?.FileName ?? "";
			}
			catch
			{
			}
			string url = null;
			if (IsBrowser(process.ProcessName))
			{
				url = GetBrowserUrl(foregroundWindow, stringBuilder.ToString());
			}
			return new WindowInfo(process.ProcessName, exePath, stringBuilder.ToString(), url);
		}
		catch
		{
			return new WindowInfo("", "", "", null);
		}
	}

	public static string? GetBrowserUrl(nint hwnd, string title)
	{
		try
		{
			(nint, string, long, string) cache = _cache;
			if (cache.Item1 == hwnd && cache.Item2 == title && Environment.TickCount64 - cache.Item3 < 2000)
			{
				return cache.Item4;
			}
			Task<string> task = Task.Run(() => ReadUrl(hwnd));
			string text = ((!task.Wait(250)) ? ((cache.Item1 == hwnd) ? cache.Item4 : null) : task.Result);
			if (task.IsCompleted)
			{
				_cache = (hwnd: hwnd, title: title, tick: Environment.TickCount64, url: text);
			}
			return text;
		}
		catch
		{
			return null;
		}
	}

	private static string? ReadUrl(nint hwnd)
	{
		try
		{
			foreach (AutomationElement item in AutomationElement.FromHandle(hwnd).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit)))
			{
				try
				{
					if (item.TryGetCurrentPattern(ValuePattern.Pattern, out var patternObject))
					{
						string text = ((ValuePattern)patternObject).Current.Value?.Trim();
						if (LooksLikeUrl(text))
						{
							return text;
						}
					}
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static bool LooksLikeUrl(string? v)
	{
		if (string.IsNullOrEmpty(v) || v.Length > 2048 || v.Contains(' '))
		{
			return false;
		}
		if (!v.Contains('.') && !v.Contains("://") && !v.StartsWith("localhost", StringComparison.OrdinalIgnoreCase))
		{
			return v.StartsWith("about:", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}
}
