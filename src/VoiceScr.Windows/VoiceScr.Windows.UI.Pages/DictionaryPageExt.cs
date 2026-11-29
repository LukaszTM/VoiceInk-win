using System;

namespace VoiceScr.Windows.UI.Pages;

internal static class DictionaryPageExt
{
	public static T Also<T>(this T x, Action<T> a)
	{
		a(x);
		return x;
	}
}
