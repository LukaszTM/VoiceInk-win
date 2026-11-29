using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VoiceScr.Windows.Core;

public class AppSettings
{
	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	public int HotkeyVk { get; set; } = 163;


	public bool HotkeyHold { get; set; } = true;


	public string ModelName { get; set; } = "ggml-base";


	public string Language { get; set; } = "auto";


	public bool RemoveFillers { get; set; } = true;


	public bool RestoreClipboard { get; set; } = true;


	public bool SoundFeedback { get; set; } = true;


	public string UiLanguage { get; set; } = "auto";


	public bool EnhanceEnabled { get; set; }

	public string ApiBaseUrl { get; set; } = "https://api.openai.com/v1";


	public string ApiModel { get; set; } = "gpt-4o-mini";


	public string ApiKeyProtected { get; set; } = "";


	public Guid ActivePromptId { get; set; } = Prompts.DefaultId;


	public List<PromptEntry> CustomPrompts { get; set; } = new List<PromptEntry>();


	public List<string> Vocabulary { get; set; } = new List<string>();


	public List<Replacement> Replacements { get; set; } = new List<Replacement>();


	[JsonIgnore]
	public string ApiKey
	{
		get
		{
			if (string.IsNullOrEmpty(ApiKeyProtected))
			{
				return "";
			}
			try
			{
				byte[] bytes = ProtectedData.Unprotect(Convert.FromBase64String(ApiKeyProtected), null, DataProtectionScope.CurrentUser);
				return Encoding.UTF8.GetString(bytes);
			}
			catch
			{
				return "";
			}
		}
		set
		{
			ApiKeyProtected = (string.IsNullOrEmpty(value) ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser)));
		}
	}

	public static string Dir { get; } = ResolveDir();

	/// <summary>
	/// Data folder. The app used to be called VoiceInk: its folder (settings,
	/// history, downloaded models) is taken over on the first start under the new name.
	/// </summary>
	private static string ResolveDir()
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		string text = Path.Combine(folderPath, "VoiceScr");
		string text2 = Path.Combine(folderPath, "Voice" + "Ink");
		try
		{
			if (!Directory.Exists(text) && Directory.Exists(text2))
			{
				Directory.Move(text2, text);
			}
		}
		catch
		{
			// The old folder is in use or cannot be moved: keep working from it.
			if (Directory.Exists(text2))
			{
				return text2;
			}
		}
		return text;
	}


	private static string FilePath => Path.Combine(Dir, "settings.json");

	public static AppSettings Load()
	{
		try
		{
			if (File.Exists(FilePath))
			{
				return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
			}
		}
		catch
		{
		}
		return new AppSettings();
	}

	public void Save()
	{
		Directory.CreateDirectory(Dir);
		File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
	}
}
