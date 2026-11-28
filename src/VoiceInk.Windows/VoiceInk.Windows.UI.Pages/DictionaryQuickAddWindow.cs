using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public sealed class DictionaryQuickAddWindow : Window
{
	private static DictionaryQuickAddWindow? _instance;

	public static void Open(string? prefill = null)
	{
		if (_instance != null)
		{
			_instance.Activate();
			return;
		}
		_instance = new DictionaryQuickAddWindow(prefill);
		_instance.Closed += delegate
		{
			_instance = null;
		};
		_instance.Show();
		_instance.Activate();
	}

	private DictionaryQuickAddWindow(string? prefill)
	{
		DictionaryQuickAddWindow dictionaryQuickAddWindow = this;
		base.Title = Loc.T("Add to dictionary");
		base.Width = 380.0;
		base.SizeToContent = SizeToContent.Height;
		base.ResizeMode = ResizeMode.NoResize;
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		base.Topmost = true;
		ThemeService.Style(this);
		TextBox word = new TextBox
		{
			Text = (prefill?.Trim() ?? ""),
			Padding = new Thickness(4.0),
			Margin = new Thickness(0.0, 2.0, 0.0, 8.0)
		};
		TextBox repl = new TextBox
		{
			Padding = new Thickness(4.0),
			Margin = new Thickness(0.0, 2.0, 0.0, 8.0)
		};
		TextBlock msg = UiKit.Muted("");
		word.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Save();
			}
		};
		repl.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				Save();
			}
		};
		base.Content = new StackPanel
		{
			Margin = new Thickness(16.0),
			Children = 
			{
				(UIElement)UiKit.Text("Word or phrase"),
				(UIElement)word,
				(UIElement)UiKit.Text("Replace with (optional; leave empty to add as vocabulary)"),
				(UIElement)repl,
				(UIElement)msg,
				(UIElement)UiKit.Row(UiKit.Btn("Add", Save, primary: true), UiKit.Btn("Cancel", base.Close))
			}
		};
		base.Loaded += delegate
		{
			word.Focus();
			word.SelectAll();
		};
		void Save()
		{
			if (!string.IsNullOrWhiteSpace(word.Text))
			{
				if (string.IsNullOrWhiteSpace(repl.Text))
				{
					if (DictionaryService.AddWords(word.Text) == 0)
					{
						msg.Text = Loc.T("Already in the dictionary.");
						return;
					}
				}
				else
				{
					string text = DictionaryService.AddRule(word.Text, repl.Text);
					if (text != null)
					{
						msg.Text = Loc.T(text);
						return;
					}
				}
				dictionaryQuickAddWindow.Close();
			}
		}
	}
}
