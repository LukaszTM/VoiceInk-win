using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VoiceScr.Windows.Core;

public class Replacement
{
    public string Original { get; set; } = "";
    public string Replacement_ { get; set; } = "";
}

public class PromptEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public bool UseSystemInstructions { get; set; } = true;
    public override string ToString() => Title;
}

public class AppSettings
{
    public int HotkeyVk { get; set; } = 0xA3; // Right Ctrl
    public bool HotkeyHold { get; set; } = true; // push-to-talk; false = toggle
    public string ModelName { get; set; } = "ggml-base";
    public string Language { get; set; } = "auto";
    public bool RemoveFillers { get; set; } = true;
    public bool RestoreClipboard { get; set; } = true;
    public bool SoundFeedback { get; set; } = true;
    /// <summary>"auto" (follow Windows), "pl" or "en". Applied at next start.</summary>
    public string UiLanguage { get; set; } = "auto";

    public bool EnhanceEnabled { get; set; } = false;
    public string ApiBaseUrl { get; set; } = "https://api.openai.com/v1";
    public string ApiModel { get; set; } = "gpt-4o-mini";
    public string ApiKeyProtected { get; set; } = "";
    public Guid ActivePromptId { get; set; } = Prompts.DefaultId;
    public List<PromptEntry> CustomPrompts { get; set; } = new();

    public List<string> Vocabulary { get; set; } = new();
    public List<Replacement> Replacements { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public string ApiKey
    {
        get
        {
            if (string.IsNullOrEmpty(ApiKeyProtected)) return "";
            try
            {
                var raw = ProtectedData.Unprotect(Convert.FromBase64String(ApiKeyProtected), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(raw);
            }
            catch { return ""; }
        }
        set
        {
            ApiKeyProtected = string.IsNullOrEmpty(value) ? "" :
                Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
        }
    }

    public static string Dir { get; } = ResolveDir();

    /// <summary>
    /// Data folder. The app used to be called VoiceInk: its folder (settings, history, downloaded models)
    /// is taken over on the first start under the new name.
    /// </summary>
    static string ResolveDir()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var current = Path.Combine(appData, "VoiceScr");
        var old = Path.Combine(appData, "VoiceInk");
        try
        {
            if (!Directory.Exists(current) && Directory.Exists(old)) Directory.Move(old, current);
        }
        catch
        {
            // The old folder is in use or cannot be moved: keep working from it.
            if (Directory.Exists(old)) return old;
        }
        return current;
    }
    static string FilePath => Path.Combine(Dir, "settings.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
    }
}
