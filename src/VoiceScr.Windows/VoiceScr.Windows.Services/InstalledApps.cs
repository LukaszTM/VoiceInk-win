using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace VoiceScr.Windows.Services;

public static class InstalledApps
{
	public static List<InstalledApp> Load()
	{
		Dictionary<string, InstalledApp> dictionary = new Dictionary<string, InstalledApp>();
		try
		{
			string[] source = new string[2]
			{
				Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
				Environment.GetFolderPath(Environment.SpecialFolder.Programs)
			};
			Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
			dynamic val = ((typeFromProgID != null) ? Activator.CreateInstance(typeFromProgID) : null);
			foreach (string item in source.Where(Directory.Exists))
			{
				IEnumerable<string> enumerable;
				try
				{
					enumerable = Directory.EnumerateFiles(item, "*.lnk", SearchOption.AllDirectories).ToList();
				}
				catch
				{
					continue;
				}
				foreach (string item2 in enumerable)
				{
					try
					{
						if (val == null)
						{
							break;
						}
						string text = val.CreateShortcut(item2).TargetPath;
						if (!string.IsNullOrEmpty(text) && text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
						{
							string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text);
							string fileNameWithoutExtension2 = Path.GetFileNameWithoutExtension(item2);
							if (!fileNameWithoutExtension2.Contains("uninstall", StringComparison.OrdinalIgnoreCase))
							{
								dictionary.TryAdd(fileNameWithoutExtension.ToLowerInvariant(), new InstalledApp(fileNameWithoutExtension2, fileNameWithoutExtension, text));
							}
						}
						continue;
					}
					catch
					{
						continue;
					}
				}
			}
		}
		catch
		{
		}
		return dictionary.Values.OrderBy<InstalledApp, string>((InstalledApp a) => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
	}

	public static List<InstalledApp> Running()
	{
		Dictionary<string, InstalledApp> dictionary = new Dictionary<string, InstalledApp>();
		try
		{
			Process[] processes = Process.GetProcesses();
			foreach (Process process in processes)
			{
				try
				{
					if (process.MainWindowHandle == IntPtr.Zero || string.IsNullOrEmpty(process.MainWindowTitle))
					{
						continue;
					}
					string text = "";
					try
					{
						text = process.MainModule?.FileName ?? "";
					}
					catch
					{
					}
					string name = process.ProcessName;
					try
					{
						FileVersionInfo fileVersionInfo = ((text.Length > 0) ? FileVersionInfo.GetVersionInfo(text) : null);
						if (!string.IsNullOrWhiteSpace(fileVersionInfo?.FileDescription))
						{
							name = fileVersionInfo.FileDescription;
						}
					}
					catch
					{
					}
					dictionary.TryAdd(process.ProcessName.ToLowerInvariant(), new InstalledApp(name, process.ProcessName, text));
				}
				catch
				{
				}
				finally
				{
					process.Dispose();
				}
			}
		}
		catch
		{
		}
		return dictionary.Values.OrderBy<InstalledApp, string>((InstalledApp a) => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
	}
}
