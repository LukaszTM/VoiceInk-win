using System;
using Microsoft.Win32;

namespace VoiceScr.Windows.Services;

public static class StartupService
{
	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string ValueName = "VoiceScr";

	public static bool IsEnabled
	{
		get
		{
			try
			{
				using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
				return registryKey?.GetValue("VoiceScr") != null;
			}
			catch
			{
				return false;
			}
		}
	}

	/// <summary>Moves the autostart entry written under the app's previous name (VoiceInk) to the current one.</summary>
	public static void MigrateOldName()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true);
			string name = "Voice" + "Ink";
			if (registryKey?.GetValue(name) != null)
			{
				registryKey.DeleteValue(name, throwOnMissingValue: false);
				Set(enabled: true);
			}
		}
		catch
		{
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
				registryKey.SetValue("VoiceScr", "\"" + text + "\"");
			}
			else
			{
				registryKey.DeleteValue("VoiceScr", throwOnMissingValue: false);
			}
		}
		catch (Exception ex)
		{
			DataLog.Write("StartupService: " + ex.Message);
		}
	}
}
