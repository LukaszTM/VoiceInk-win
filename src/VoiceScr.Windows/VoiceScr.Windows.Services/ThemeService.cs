using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace VoiceScr.Windows.Services;

public static class ThemeService
{
	private static readonly object[] Keys = new object[9]
	{
		SystemColors.WindowBrushKey,
		SystemColors.ControlBrushKey,
		SystemColors.ControlLightBrushKey,
		SystemColors.WindowTextBrushKey,
		SystemColors.ControlTextBrushKey,
		SystemColors.GrayTextBrushKey,
		SystemColors.HighlightBrushKey,
		SystemColors.HighlightTextBrushKey,
		SystemColors.InactiveSelectionHighlightBrushKey
	};

	public static bool IsDark
	{
		get
		{
			string theme = DataSettings.Current.Theme;
			if (!(theme == "dark"))
			{
				if (theme == "light")
				{
					return false;
				}
				return WindowsUsesDark();
			}
			return true;
		}
	}

	public static bool WindowsUsesDark()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
			return registryKey?.GetValue("AppsUseLightTheme") is int num && num == 0;
		}
		catch
		{
			return false;
		}
	}

	public static void Apply()
	{
		Application app = Application.Current;
		if (app != null)
		{
			if (app.Dispatcher.CheckAccess())
			{
				Do();
			}
			else
			{
				app.Dispatcher.BeginInvoke(new Action(Do));
			}
		}
		static SolidColorBrush B(string hex)
		{
			SolidColorBrush solidColorBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
			solidColorBrush.Freeze();
			return solidColorBrush;
		}
		void Do()
		{
			bool isDark = IsDark;
			app.ThemeMode = (isDark ? ThemeMode.Dark : ThemeMode.Light);
			ResourceDictionary resources = app.Resources;
			if (isDark)
			{
				resources[SystemColors.WindowBrushKey] = B("#1E1E1E");
				resources[SystemColors.ControlBrushKey] = B("#2B2B2B");
				resources[SystemColors.ControlLightBrushKey] = B("#3A3A3A");
				resources[SystemColors.WindowTextBrushKey] = B("#F0F0F0");
				resources[SystemColors.ControlTextBrushKey] = B("#F0F0F0");
				resources[SystemColors.GrayTextBrushKey] = B("#9A9A9A");
				resources[SystemColors.HighlightBrushKey] = B("#3D6FB6");
				resources[SystemColors.HighlightTextBrushKey] = B("#FFFFFF");
				resources[SystemColors.InactiveSelectionHighlightBrushKey] = B("#3A4A62");
			}
			else
			{
				object[] keys = Keys;
				foreach (object key in keys)
				{
					resources.Remove(key);
				}
			}
			foreach (Window window in app.Windows)
			{
				Style(window);
			}
		}
	}

	public static void Style(Window w)
	{
		w.SetResourceReference(Control.BackgroundProperty, SystemColors.WindowBrushKey);
		w.SetResourceReference(Control.ForegroundProperty, SystemColors.WindowTextBrushKey);
	}
}
