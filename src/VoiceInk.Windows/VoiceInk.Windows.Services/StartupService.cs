using System;
using Microsoft.Win32;

namespace VoiceInk.Windows.Services;

public static class StartupService
{
	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string ValueName = "VoiceInk";

	public static bool IsEnabled
	{
		get
		{
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
				return registryKey?.GetValue("VoiceInk") != null;
			}
			catch
			{
				return false;
			}
		}
	}

	public static void Set(bool enabled)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
			if (enabled)
			{
				string text = Environment.ProcessPath ?? "";
				registryKey.SetValue("VoiceInk", "\"" + text + "\"");
			}
			else
			{
				registryKey.DeleteValue("VoiceInk", throwOnMissingValue: false);
			}
		}
		catch (Exception ex)
		{
			DataLog.Write("StartupService: " + ex.Message);
		}
	}
}
