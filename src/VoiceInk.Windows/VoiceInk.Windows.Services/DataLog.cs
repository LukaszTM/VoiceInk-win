using System;
using System.IO;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class DataLog
{
	private static readonly object Gate = new object();

	public static string Dir => Path.Combine(AppSettings.Dir, "logs");

	public static string FilePath => Path.Combine(Dir, "voiceink.log");

	public static void Write(string msg)
	{
		try
		{
			lock (Gate)
			{
				Directory.CreateDirectory(Dir);
				FileInfo fileInfo = new FileInfo(FilePath);
				if (fileInfo.Exists && fileInfo.Length > 2000000)
				{
					File.Move(FilePath, FilePath + ".old", overwrite: true);
				}
				File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}{Environment.NewLine}");
			}
		}
		catch
		{
		}
	}

	public static string ReadTail(int lines = 200)
	{
		try
		{
			if (!File.Exists(FilePath))
			{
				return "";
			}
			string[] array = File.ReadAllLines(FilePath);
			return string.Join(Environment.NewLine, (array.Length > lines) ? array[^lines..] : array);
		}
		catch
		{
			return "";
		}
	}
}
