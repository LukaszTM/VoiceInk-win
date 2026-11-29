using System;
using System.Windows;
using System.Windows.Controls;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.UI.Pages;

namespace VoiceScr.Windows.UI;

public sealed class MainWindow : Window
{
	private static readonly (string Title, Func<UserControl> Create)[] Pages = new(string, Func<UserControl>)[11]
	{
		("Dashboard", () => new DashboardPage()),
		("Modes", () => new ModesPage()),
		("Models", () => new ModelsPage()),
		("Enhancement", () => new EnhancementPage()),
		("Assistant", () => new AssistantPage()),
		("Dictionary", () => new DictionaryPage()),
		("History", () => new HistoryPage()),
		("Transcribe audio", () => new AudioImportPage()),
		("Shortcuts", () => new ShortcutsPage()),
		("Audio & Sounds", () => new AudioPage()),
		("Settings", () => new SettingsPage())
	};

	private readonly ListBox _nav = new ListBox
	{
		BorderThickness = new Thickness(0.0),
		FontSize = 14.0,
		Width = 190.0
	};

	private readonly ContentControl _host = new ContentControl();

	private readonly UserControl?[] _cache = new UserControl[Pages.Length];

	public MainWindow()
	{
		base.Title = "VoiceScr";
		base.Width = 1000.0;
		base.Height = 680.0;
		base.MinWidth = 760.0;
		base.MinHeight = 500.0;
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		(string, Func<UserControl>)[] pages = Pages;
		for (int i = 0; i < pages.Length; i++)
		{
			(string, Func<UserControl>) tuple = pages[i];
			_nav.Items.Add(new ListBoxItem
			{
				Content = Loc.T(tuple.Item1),
				Padding = new Thickness(14.0, 8.0, 14.0, 8.0)
			});
		}
		_nav.SelectionChanged += delegate
		{
			Show(_nav.SelectedIndex);
		};
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = GridLength.Auto
				},
				new ColumnDefinition()
			}
		};
		Grid.SetColumn(_host, 1);
		grid.Children.Add(_nav);
		grid.Children.Add(_host);
		base.Content = grid;
		_nav.SelectedIndex = 0;
	}

	private void Show(int i)
	{
		if (i < 0)
		{
			return;
		}
		try
		{
			ContentControl host = _host;
			UserControl[] cache = _cache;
			host.Content = cache[i] ?? (cache[i] = Pages[i].Create());
		}
		catch (Exception ex)
		{
			_host.Content = new TextBlock
			{
				Text = Loc.T("Failed to load page: ") + ex.Message,
				Margin = new Thickness(24.0),
				TextWrapping = TextWrapping.Wrap
			};
		}
	}

	public void NavigateTo(string title)
	{
		for (int i = 0; i < Pages.Length; i++)
		{
			if (Pages[i].Title == title)
			{
				_nav.SelectedIndex = i;
				break;
			}
		}
	}
}
