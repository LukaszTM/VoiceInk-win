using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.UI.Pages;

internal static class SaUi
{
	public static TextBlock Title(string t)
	{
		return new TextBlock
		{
			Text = Loc.T(t),
			FontSize = 22.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
	}

	public static StackPanel Section(Panel root, string title, string? desc = null)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 22.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = Loc.T(title),
			FontSize = 15.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		});
		if (desc != null)
		{
			stackPanel.Children.Add(Note(desc));
		}
		Border element = new Border
		{
			Height = 1.0,
			Background = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)),
			Margin = new Thickness(0.0, 4.0, 0.0, 8.0)
		};
		stackPanel.Children.Add(element);
		root.Children.Add(stackPanel);
		return stackPanel;
	}

	public static TextBlock Note(string t)
	{
		return new TextBlock
		{
			Text = Loc.T(t),
			Foreground = Brushes.Gray,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0),
			FontSize = 12.0
		};
	}

	public static StackPanel Row(string label, params UIElement[] items)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 3.0, 0.0, 3.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = Loc.T(label),
			Width = 230.0,
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap
		});
		foreach (UIElement element in items)
		{
			stackPanel.Children.Add(element);
		}
		return stackPanel;
	}

	public static CheckBox Check(string text, bool value, Action<bool> set)
	{
		Action<bool> set2 = set;
		CheckBox c = new CheckBox
		{
			Content = Loc.T(text),
			IsChecked = value
		};
		c.Click += delegate
		{
			set2(c.IsChecked.GetValueOrDefault());
		};
		return c;
	}

	public static ComboBox Combo(IList<string> names, int selected, Action<int> onChange, double width = 200.0)
	{
		Action<int> onChange2 = onChange;
		ComboBox c = new ComboBox
		{
			Width = width,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		foreach (string name in names)
		{
			c.Items.Add(Loc.T(name));
		}
		c.SelectedIndex = selected;
		c.SelectionChanged += delegate
		{
			if (c.SelectedIndex >= 0)
			{
				onChange2(c.SelectedIndex);
			}
		};
		return c;
	}

	public static StackPanel SliderRow(string label, double min, double max, double value, Func<double, string> fmt, Action<double> set, double step = 1.0)
	{
		Func<double, string> fmt2 = fmt;
		Action<double> set2 = set;
		TextBlock tb = new TextBlock
		{
			Width = 80.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			Text = fmt2(value)
		};
		Slider slider = new Slider
		{
			Minimum = min,
			Maximum = max,
			Value = value,
			Width = 240.0,
			TickFrequency = step,
			IsSnapToTickEnabled = true,
			VerticalAlignment = VerticalAlignment.Center
		};
		slider.ValueChanged += delegate(object _, RoutedPropertyChangedEventArgs<double> e)
		{
			tb.Text = fmt2(e.NewValue);
			set2(e.NewValue);
		};
		return Row(label, slider, tb);
	}

	public static Button Btn(string text, Action click, double minWidth = 0.0)
	{
		Action click2 = click;
		Button button = new Button();
		button.Content = Loc.T(text);
		button.MinWidth = minWidth;
		button.Click += delegate
		{
			click2();
		};
		return button;
	}

	public static ScrollViewer Page(out StackPanel root)
	{
		root = new StackPanel
		{
			Margin = new Thickness(24.0, 20.0, 24.0, 24.0),
			MaxWidth = 760.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		return new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = root
		};
	}
}
