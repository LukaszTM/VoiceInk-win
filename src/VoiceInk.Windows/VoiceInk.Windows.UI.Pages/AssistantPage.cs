using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public class AssistantPage : UserControl
{
	private sealed class PromptTitleConverter : IValueConverter
	{
		public object Convert(object value, Type t, object? p, CultureInfo c)
		{
			if (!(value is PromptEntry p2))
			{
				return "";
			}
			return Prompts.DisplayTitle(p2);
		}

		public object ConvertBack(object value, Type t, object? p, CultureInfo c)
		{
			throw new NotSupportedException();
		}
	}

	private readonly AssistantSession _session = AssistantService.Session;

	private readonly StackPanel _messages = new StackPanel();

	private readonly ScrollViewer _scroll;

	private readonly TextBlock _info = new TextBlock
	{
		Opacity = 0.7,
		TextWrapping = TextWrapping.Wrap
	};

	private readonly TextBox _input = new TextBox
	{
		AcceptsReturn = true,
		TextWrapping = TextWrapping.Wrap,
		MinHeight = 48.0,
		MaxHeight = 120.0,
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto
	};

	private readonly Button _send = new Button
	{
		Content = Loc.T("Send"),
		Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
		VerticalAlignment = VerticalAlignment.Bottom
	};

	private CancellationTokenSource? _cts;

	public AssistantPage()
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(24.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		StackPanel stackPanel = new StackPanel
		{
			Children = 
			{
				(UIElement)new TextBlock
				{
					Text = Loc.T("Assistant"),
					FontSize = 22.0,
					FontWeight = FontWeights.Bold
				},
				(UIElement)new TextBlock
				{
					Text = Loc.T("In Assistant mode, what you say is treated as a request: the AI answers it (using the selected text, clipboard and screen as context) and the answer is pasted where you are typing. Pick Assistant mode for an app or hotkey on the Modes page."),
					TextWrapping = TextWrapping.Wrap,
					Opacity = 0.65,
					Margin = new Thickness(0.0, 4.0, 0.0, 8.0)
				}
			}
		};
		EnhancementConfig cfg = EnhancementStore.Config;
		List<PromptEntry> list = Prompts.All(App.Instance.Settings).ToList();
		ComboBox pb = new ComboBox
		{
			Width = 260.0,
			ItemsSource = list,
			ItemTemplate = PromptTemplate()
		};
		pb.SelectedItem = list.FirstOrDefault((PromptEntry p) => p.Id == cfg.AssistantPromptId) ?? list.First((PromptEntry p) => p.Id == Prompts.AssistantId);
		pb.SelectionChanged += delegate
		{
			if (pb.SelectedItem is PromptEntry promptEntry)
			{
				cfg.AssistantPromptId = promptEntry.Id;
				EnhancementStore.Save();
			}
		};
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
		stackPanel2.Children.Add(new TextBlock
		{
			Text = Loc.T("Assistant prompt"),
			Width = 120.0,
			VerticalAlignment = VerticalAlignment.Center
		});
		stackPanel2.Children.Add(pb);
		Button button = new Button
		{
			Content = Loc.T("Clear conversation"),
			Margin = new Thickness(16.0, 0.0, 0.0, 0.0)
		};
		button.Click += delegate
		{
			_cts?.Cancel();
			_session.Reset();
		};
		stackPanel2.Children.Add(button);
		stackPanel.Children.Add(stackPanel2);
		stackPanel.Children.Add(_info);
		Grid.SetRow(stackPanel, 0);
		grid.Children.Add(stackPanel);
		_scroll = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Margin = new Thickness(0.0, 10.0, 0.0, 10.0),
			Content = _messages
		};
		Grid.SetRow(_scroll, 1);
		grid.Children.Add(_scroll);
		DockPanel dockPanel = new DockPanel();
		DockPanel.SetDock(_send, Dock.Right);
		dockPanel.Children.Add(_send);
		dockPanel.Children.Add(_input);
		Grid.SetRow(dockPanel, 2);
		grid.Children.Add(dockPanel);
		base.Content = grid;
		_send.Click += async delegate
		{
			await SendAsync();
		};
		_input.KeyDown += async delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return && Keyboard.Modifiers == ModifierKeys.None)
			{
				e.Handled = true;
				await SendAsync();
			}
		};
		_session.Messages.CollectionChanged += OnMessages;
		_session.PropertyChanged += OnSession;
		base.Unloaded += delegate
		{
			_session.Messages.CollectionChanged -= OnMessages;
			_session.PropertyChanged -= OnSession;
		};
		base.Loaded += delegate
		{
			_session.Messages.CollectionChanged -= OnMessages;
			_session.PropertyChanged -= OnSession;
			_session.Messages.CollectionChanged += OnMessages;
			_session.PropertyChanged += OnSession;
			Rebuild();
		};
		Rebuild();
	}

	private static DataTemplate PromptTemplate()
	{
		FrameworkElementFactory frameworkElementFactory = new FrameworkElementFactory(typeof(TextBlock));
		frameworkElementFactory.SetBinding(TextBlock.TextProperty, new Binding(".")
		{
			Converter = new PromptTitleConverter()
		});
		return new DataTemplate
		{
			VisualTree = frameworkElementFactory
		};
	}

	private void OnMessages(object? s, NotifyCollectionChangedEventArgs e)
	{
		base.Dispatcher.Invoke(Rebuild);
	}

	private void OnSession(object? s, PropertyChangedEventArgs e)
	{
		base.Dispatcher.Invoke(Rebuild);
	}

	private void Rebuild()
	{
		_messages.Children.Clear();
		foreach (AssistantMessage message in _session.Messages)
		{
			bool flag = message.Role == AssistantRole.User;
			TextBox child = new TextBox
			{
				Text = message.Content,
				IsReadOnly = true,
				TextWrapping = TextWrapping.Wrap,
				BorderThickness = new Thickness(0.0),
				Background = Brushes.Transparent,
				Padding = new Thickness(10.0, 6.0, 10.0, 6.0)
			};
			Border element = new Border
			{
				Child = child,
				CornerRadius = new CornerRadius(8.0),
				Margin = new Thickness(flag ? 80 : 0, 4.0, (!flag) ? 80 : 0, 4.0),
				Background = (flag ? SystemColors.ControlLightBrush : SystemColors.ControlBrush),
				BorderBrush = SystemColors.ControlDarkBrush,
				BorderThickness = new Thickness(0.5)
			};
			TextBlock element2 = new TextBlock
			{
				Text = (flag ? Loc.T("You") : Loc.T("Assistant")),
				FontSize = 11.0,
				Opacity = 0.6,
				Margin = new Thickness(flag ? 80 : 4, 6.0, 4.0, 0.0),
				HorizontalAlignment = (flag ? HorizontalAlignment.Right : HorizontalAlignment.Left)
			};
			_messages.Children.Add(element2);
			_messages.Children.Add(element);
		}
		if (_session.IsBusy)
		{
			_messages.Children.Add(new TextBlock
			{
				Text = Loc.T("Thinking..."),
				Opacity = 0.6,
				Margin = new Thickness(4.0, 6.0, 0.0, 0.0)
			});
		}
		if (_session.Phase == AssistantPhase.Failed && _session.Error != null)
		{
			_messages.Children.Add(new TextBlock
			{
				Text = EnhancementFailureFormatter.Message(_session.Error),
				Foreground = Brushes.IndianRed,
				TextWrapping = TextWrapping.Wrap,
				Margin = new Thickness(4.0, 6.0, 0.0, 0.0)
			});
		}
		if (_session.Messages.Count == 0 && !_session.IsBusy)
		{
			_messages.Children.Add(new TextBlock
			{
				Text = Loc.T("No conversation yet. Use Assistant mode with your hotkey to ask something by voice."),
				Opacity = 0.6,
				Margin = new Thickness(4.0, 6.0, 0.0, 0.0)
			});
		}
		_info.Text = ((_session.ProviderId == "") ? "" : Loc.F("{0} / {1}  -  prompt: {2}  -  mode: {3}", AiProviders.Find(_session.ProviderId)?.Name ?? _session.ProviderId, _session.Model, _session.PromptName, _session.ModeName));
		_send.IsEnabled = _session.CanSendFollowUp;
		_input.IsEnabled = _session.Messages.Count > 0 || _session.ProviderId != "";
		_scroll.ScrollToEnd();
	}

	private async Task SendAsync()
	{
		string text = _input.Text.Trim();
		if (text.Length == 0 || !_session.CanSendFollowUp)
		{
			return;
		}
		_input.Clear();
		_cts = new CancellationTokenSource();
		try
		{
			await AssistantService.SendFollowUpAsync(text, _cts.Token);
		}
		catch
		{
		}
	}
}
