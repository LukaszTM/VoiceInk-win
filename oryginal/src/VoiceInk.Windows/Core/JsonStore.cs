using System;
using System.IO;
using System.Text.Json;

namespace VoiceInk.Windows.Core;

/// <summary>Tiny JSON persistence helper: each module keeps its own file in %APPDATA%\VoiceInk.</summary>
public static class JsonStore
{
    static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    public static T Load<T>(string name) where T : new()
    {
        try
        {
            var p = Path.Combine(AppSettings.Dir, name + ".json");
            if (File.Exists(p)) return JsonSerializer.Deserialize<T>(File.ReadAllText(p)) ?? new T();
        }
        catch { }
        return new T();
    }

    public static void Save<T>(string name, T value)
    {
        Directory.CreateDirectory(AppSettings.Dir);
        File.WriteAllText(Path.Combine(AppSettings.Dir, name + ".json"), JsonSerializer.Serialize(value, Opts));
    }
}
