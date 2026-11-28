using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class BackupService
{
	private const string Manifest = "backup-manifest.json";

	private static string Dir => AppSettings.Dir;

	public static string Export(string zipPath, bool includeAudio)
	{
		if (File.Exists(zipPath))
		{
			File.Delete(zipPath);
		}
		int num = 0;
		using (ZipArchive zipArchive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
		{
			if (Directory.Exists(Dir))
			{
				string[] files = Directory.GetFiles(Dir, "*.json");
				foreach (string path in files)
				{
					string fileName = Path.GetFileName(path);
					if (!(fileName == "backup-manifest.json") && !IsSecretFile(fileName))
					{
						string json;
						try
						{
							json = File.ReadAllText(path);
						}
						catch
						{
							continue;
						}
						json = StripSecrets(json);
						using StreamWriter streamWriter = new StreamWriter(zipArchive.CreateEntry(fileName, CompressionLevel.Optimal).Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
						streamWriter.Write(json);
						num++;
					}
				}
				string path2 = Path.Combine(Dir, "audio");
				if (includeAudio && Directory.Exists(path2))
				{
					files = Directory.GetFiles(path2, "*.wav");
					foreach (string text in files)
					{
						zipArchive.CreateEntryFromFile(text, "audio/" + Path.GetFileName(text), CompressionLevel.Fastest);
						num++;
					}
				}
			}
			using StreamWriter streamWriter2 = new StreamWriter(zipArchive.CreateEntry("backup-manifest.json").Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			streamWriter2.Write(JsonSerializer.Serialize(new
			{
				app = "VoiceInk.Windows",
				version = "1",
				created = DateTime.UtcNow,
				files = num
			}, new JsonSerializerOptions
			{
				WriteIndented = true
			}));
		}
		return Loc.F("Backed up {0} file(s). API keys are not included in backups.", num);
	}

	private static bool IsSecretFile(string name)
	{
		return name.Equals("cloud_keys.json", StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsSecretName(string n)
	{
		return n.Contains("ApiKey", StringComparison.OrdinalIgnoreCase);
	}

	internal static string StripSecrets(string json)
	{
		try
		{
			JsonNode jsonNode = JsonNode.Parse(json);
			if (jsonNode == null)
			{
				return json;
			}
			Strip(jsonNode);
			return jsonNode.ToJsonString(new JsonSerializerOptions
			{
				WriteIndented = true
			});
		}
		catch
		{
			return json;
		}
	}

	private static void Strip(JsonNode node)
	{
		if (node is JsonObject jsonObject)
		{
			{
				foreach (string item in jsonObject.Select<KeyValuePair<string, JsonNode>, string>((KeyValuePair<string, JsonNode> kv) => kv.Key).ToList())
				{
					if (IsSecretName(item) && jsonObject[item] is JsonValue)
					{
						jsonObject[item] = "";
						continue;
					}
					JsonNode jsonNode = jsonObject[item];
					if (jsonNode != null)
					{
						Strip(jsonNode);
					}
				}
				return;
			}
		}
		if (!(node is JsonArray jsonArray))
		{
			return;
		}
		foreach (JsonNode item2 in jsonArray)
		{
			if (item2 != null)
			{
				Strip(item2);
			}
		}
	}

	internal static void MergeSecrets(JsonNode restored, JsonNode? current)
	{
		if (!(restored is JsonObject jsonObject) || !(current is JsonObject jsonObject2))
		{
			return;
		}
		foreach (string item in jsonObject.Select<KeyValuePair<string, JsonNode>, string>((KeyValuePair<string, JsonNode> kv) => kv.Key).ToList())
		{
			if (IsSecretName(item) && jsonObject[item] is JsonValue jsonValue && string.IsNullOrEmpty(jsonValue.ToString()) && jsonObject2[item] is JsonValue jsonValue2)
			{
				jsonObject[item] = jsonValue2.ToString();
				continue;
			}
			JsonNode jsonNode = jsonObject[item];
			if (jsonNode != null)
			{
				JsonNode jsonNode2 = jsonObject2[item];
				if (jsonNode2 != null)
				{
					MergeSecrets(jsonNode, jsonNode2);
				}
			}
		}
	}

	public static string Import(string zipPath)
	{
		using ZipArchive zipArchive = ZipFile.OpenRead(zipPath);
		if (zipArchive.GetEntry("backup-manifest.json") == null && !zipArchive.Entries.Any((ZipArchiveEntry e) => e.FullName.Equals("settings.json", StringComparison.OrdinalIgnoreCase)))
		{
			throw new InvalidDataException(Loc.T("This does not look like a VoiceInk backup."));
		}
		Directory.CreateDirectory(Dir);
		string text = Path.Combine(Dir, "pre-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
		Directory.CreateDirectory(text);
		string[] files = Directory.GetFiles(Dir, "*.json");
		foreach (string text2 in files)
		{
			File.Copy(text2, Path.Combine(text, Path.GetFileName(text2)), overwrite: true);
		}
		int num = 0;
		foreach (ZipArchiveEntry entry in zipArchive.Entries)
		{
			if (string.IsNullOrEmpty(entry.Name))
			{
				continue;
			}
			string name = entry.Name;
			if (entry.FullName.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
			{
				Directory.CreateDirectory(Path.Combine(Dir, "audio"));
				entry.ExtractToFile(Path.Combine(Dir, "audio", name), overwrite: true);
				num++;
			}
			else
			{
				if (entry.FullName.Contains('/') || !name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || !(name != "backup-manifest.json") || IsSecretFile(name))
				{
					continue;
				}
				string text3;
				using (StreamReader streamReader = new StreamReader(entry.Open(), Encoding.UTF8))
				{
					text3 = streamReader.ReadToEnd();
				}
				JsonNode jsonNode;
				try
				{
					jsonNode = JsonNode.Parse(text3);
				}
				catch
				{
					continue;
				}
				if (jsonNode != null)
				{
					try
					{
						string path = Path.Combine(Dir, name);
						if (File.Exists(path))
						{
							MergeSecrets(jsonNode, JsonNode.Parse(File.ReadAllText(path)));
						}
						text3 = jsonNode.ToJsonString(new JsonSerializerOptions
						{
							WriteIndented = true
						});
					}
					catch
					{
					}
				}
				File.WriteAllText(Path.Combine(Dir, name), text3, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				num++;
			}
		}
		DataSettings.Reload();
		return Loc.F("Restored {0} file(s). Restart VoiceInk to apply. (Previous data saved in {1}.)", num, Path.GetFileName(text));
	}

	public static void ResetAll()
	{
		if (!Directory.Exists(Dir))
		{
			return;
		}
		string[] files = Directory.GetFiles(Dir, "*.json");
		foreach (string path in files)
		{
			try
			{
				File.Delete(path);
			}
			catch
			{
			}
		}
		try
		{
			string path2 = Path.Combine(Dir, "audio");
			if (Directory.Exists(path2))
			{
				Directory.Delete(path2, recursive: true);
			}
		}
		catch
		{
		}
		DataSettings.Reload();
	}

	public static void Restart()
	{
		string processPath = Environment.ProcessPath;
		if (!string.IsNullOrEmpty(processPath))
		{
			Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 >nul & start \"\" \"" + processPath + "\"")
			{
				CreateNoWindow = true,
				UseShellExecute = false
			});
		}
		Application.Current.Shutdown();
	}
}
