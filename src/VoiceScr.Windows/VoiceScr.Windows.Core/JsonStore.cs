using System.IO;
using System.Text.Json;

namespace VoiceScr.Windows.Core;

public static class JsonStore
{
	private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	public static T Load<T>(string name) where T : new()
	{
		try
		{
			string path = Path.Combine(AppSettings.Dir, name + ".json");
			if (File.Exists(path))
			{
				T val = JsonSerializer.Deserialize<T>(File.ReadAllText(path));
				return (val != null) ? val : new T();
			}
		}
		catch
		{
		}
		return new T();
	}

	public static void Save<T>(string name, T value)
	{
		Directory.CreateDirectory(AppSettings.Dir);
		File.WriteAllText(Path.Combine(AppSettings.Dir, name + ".json"), JsonSerializer.Serialize(value, Opts));
	}
}
