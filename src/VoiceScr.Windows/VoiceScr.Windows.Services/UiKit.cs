using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class UiKit
{
	public static readonly Brush Accent = Frozen("#3D8BFD");

	public static readonly Brush AccentSoft = Frozen("#553D8BFD");

	public static readonly Brush Line = Frozen("#44808080");

	public static readonly Brush Good = Frozen("#2EA043");

	public static Brush Frozen(string hex)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	public static TextBlock Text(string text, double size = 13.0, FontWeight? weight = null, bool muted = false, bool wrap = true)
	{
		TextBlock textBlock = new TextBlock();
		textBlock.Text = Loc.T(text);
		textBlock.FontSize = size;
		textBlock.FontWeight = weight ?? FontWeights.Normal;
		textBlock.TextWrapping = ((!wrap) ? TextWrapping.NoWrap : TextWrapping.Wrap);
		textBlock.SetResourceReference(TextBlock.ForegroundProperty, muted ? SystemColors.GrayTextBrushKey : SystemColors.WindowTextBrushKey);
		return textBlock;
	}

	public static TextBlock Title(string text)
	{
		return Text(text, 22.0, FontWeights.SemiBold);
	}

	public static TextBlock Heading(string text)
	{
		return Text(text, 15.0, FontWeights.SemiBold);
	}

	public static TextBlock Muted(string text)
	{
		return Text(text, 12.0, null, muted: true);
	}

	public static Button Btn(string text, Action onClick, bool primary = false)
	{
		Action onClick2 = onClick;
		Button button = new Button
		{
			Content = Loc.T(text),
			Padding = new Thickness(12.0, 5.0, 12.0, 5.0),
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
		};
		if (primary)
		{
			button.Background = Accent;
			button.Foreground = Brushes.White;
			button.BorderBrush = Accent;
		}
		button.Click += delegate
		{
			try
			{
				onClick2();
			}
			catch (Exception ex)
			{
				Error(ex.Message);
			}
		};
		return button;
	}

	public static Border Card(UIElement child, double padding = 14.0)
	{
		Border border = new Border();
		border.BorderBrush = Line;
		border.BorderThickness = new Thickness(1.0);
		border.CornerRadius = new CornerRadius(8.0);
		border.Padding = new Thickness(padding);
		border.Child = child;
		border.Margin = new Thickness(0.0, 0.0, 0.0, 12.0);
		border.SetResourceReference(Border.BackgroundProperty, SystemColors.ControlBrushKey);
		return border;
	}

	public static StackPanel Row(params UIElement[] children)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
		};
		foreach (UIElement uIElement in children)
		{
			if (uIElement is FrameworkElement { VerticalAlignment: VerticalAlignment.Stretch } frameworkElement)
			{
				frameworkElement.VerticalAlignment = VerticalAlignment.Center;
			}
			stackPanel.Children.Add(uIElement);
		}
		return stackPanel;
	}

	public static StackPanel Stack(params UIElement[] children)
	{
		StackPanel stackPanel = new StackPanel();
		foreach (UIElement element in children)
		{
			stackPanel.Children.Add(element);
		}
		return stackPanel;
	}

	public static ScrollViewer Scroll(UIElement content)
	{
		return new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = content
		};
	}

	public static void Info(string msg, string title = "VoiceScr")
	{
		MessageBox.Show(Loc.T(msg), Loc.T(title), MessageBoxButton.OK, MessageBoxImage.Asterisk);
	}

	public static void Error(string msg)
	{
		MessageBox.Show(Loc.T(msg), "VoiceScr", MessageBoxButton.OK, MessageBoxImage.Exclamation);
	}

	public static bool Confirm(string msg)
	{
		return MessageBox.Show(Loc.T(msg), "VoiceScr", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
	}

	public static void Copy(string text)
	{
		try
		{
			Clipboard.SetText(text);
		}
		catch
		{
		}
	}
}
