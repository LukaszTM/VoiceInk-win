using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

public sealed class QuickHistoryWindow : Window
{
	private static QuickHistoryWindow? _instance;

	private readonly ListBox _list = new ListBox
	{
		BorderThickness = new Thickness(0.0),
		Margin = new Thickness(0.0)
	};

	private readonly TextBox _search = new TextBox
	{
		Margin = new Thickness(8.0),
		Padding = new Thickness(4.0)
	};

	public static void Toggle()
	{
		if (_instance != null)
		{
			_instance.Close();
			return;
		}
		_instance = new QuickHistoryWindow();
		_instance.Closed += delegate
		{
			_instance = null;
		};
		_instance.Show();
		_instance.Activate();
	}

	private QuickHistoryWindow()
	{
		base.Title = Loc.T("Recent dictations");
		base.Width = 420.0;
		base.Height = 380.0;
		base.WindowStyle = WindowStyle.ToolWindow;
		base.Topmost = true;
		base.ShowInTaskbar = false;
		base.WindowStartupLocation = WindowStartupLocation.Manual;
		Rect workArea = SystemParameters.WorkArea;
		base.Left = workArea.Right - base.Width - 16.0;
		base.Top = workArea.Bottom - base.Height - 16.0;
		ThemeService.Style(this);
		Grid grid = new Grid
		{
			RowDefinitions = 
			{
				new RowDefinition
				{
					Height = GridLength.Auto
				},
				new RowDefinition(),
				new RowDefinition
				{
					Height = GridLength.Auto
				}
			},
			Children = { (UIElement)_search }
		};
		Grid.SetRow(_list, 1);
		grid.Children.Add(_list);
		TextBlock textBlock = UiKit.Muted("Click or press Enter to copy  ·  Esc to close");
		textBlock.Margin = new Thickness(8.0, 4.0, 8.0, 6.0);
		Grid.SetRow(textBlock, 2);
		grid.Children.Add(textBlock);
		base.Content = grid;
		_search.TextChanged += delegate
		{
			Fill();
		};
		_list.MouseUp += delegate
		{
			CopySelected();
		};
		_list.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				CopySelected();
			}
		};
		base.PreviewKeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				Close();
			}
			else if (e.Key == Key.Down && _search.IsFocused && _list.Items.Count > 0)
			{
				_list.SelectedIndex = 0;
				(_list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
			}
		};
		base.Deactivated += delegate
		{
			if (base.IsVisible)
			{
				Close();
			}
		};
		Fill();
		base.Loaded += delegate
		{
			_search.Focus();
		};
	}

	private void Fill()
	{
		string q = _search.Text.Trim();
		_list.Items.Clear();
		foreach (HistoryEntry item in App.Instance.History.Items.Where((HistoryEntry x) => q.Length == 0 || x.Text.Contains(q, StringComparison.CurrentCultureIgnoreCase)).Take(30))
		{
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(4.0, 3.0, 4.0, 3.0),
				Tag = item
			};
			TextBlock textBlock = UiKit.Text(item.Preview);
			textBlock.MaxHeight = 40.0;
			textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel.Children.Add(textBlock);
			stackPanel.Children.Add(UiKit.Muted(item.TimeText));
			_list.Items.Add(new ListBoxItem
			{
				Content = stackPanel
			});
		}
	}

	private void CopySelected()
	{
		if ((_list.SelectedItem as ListBoxItem)?.Content is FrameworkElement { Tag: HistoryEntry tag })
		{
			UiKit.Copy(tag.Text);
			Close();
		}
	}
}
