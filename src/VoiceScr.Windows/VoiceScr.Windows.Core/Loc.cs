using System;
using System.Collections.Generic;
using System.Globalization;

namespace VoiceScr.Windows.Core;

public static class Loc
{
	private static readonly Dictionary<string, string> Pl = new Dictionary<string, string>();

	private static bool? _pl;

	public static bool IsPolish
	{
		get
		{
			if (_pl.HasValue)
			{
				return _pl.Value;
			}
			string text = "auto";
			try
			{
				text = AppSettings.Load().UiLanguage;
			}
			catch
			{
			}
			_pl = text == "pl" || (text != "en" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl");
			return _pl.Value;
		}
	}

	public static void Add(Dictionary<string, string> entries)
	{
		lock (Pl)
		{
			foreach (KeyValuePair<string, string> entry in entries)
			{
				Pl[entry.Key] = entry.Value;
			}
		}
	}

	public static string T(string english)
	{
		if (!IsPolish || string.IsNullOrEmpty(english))
		{
			return english;
		}
		lock (Pl)
		{
			string value;
			return Pl.TryGetValue(english, out value) ? value : english;
		}
	}

	public static string F(string englishFormat, params object?[] args)
	{
		try
		{
			return string.Format(T(englishFormat), args);
		}
		catch (FormatException)
		{
			return string.Format(englishFormat, args);
		}
	}
}
