using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public class ModesPage : UserControl
{
	private static readonly string[] Emojis = new string[32]
	{
		"\ud83c\udfa4", "✨", "✉\ufe0f", "\ud83d\udcdd", "\ud83e\udd16", "\ud83d\udcac", "\ud83d\udcbb", "\ud83d\udcda", "\ud83d\udcbc", "\ud83d\udcc5",
		"\ud83d\udca1", "\ud83d\ude80", "\ud83d\udd27", "\ud83c\udfaf", "\ud83d\udcf1", "\ud83c\udf0d", "\ud83c\udfb5", "\ud83c\udfa8", "\ud83e\udde0", "⚡",
		"\ud83d\udd25", "⭐", "❤\ufe0f", "\ud83d\udccb", "\ud83d\udcde", "\ud83d\uded2", "\ud83c\udfe0", "\ud83c\udf93", "\ud83e\uddea", "\ud83d\udcb0",
		"\ud83d\uddc2\ufe0f", "✅"
	};

	private static readonly Dictionary<string, string> Languages = new Dictionary<string, string>
	{
		[""] = "(Global setting)",
		["auto"] = "Auto-detect",
		["en"] = "English",
		["pl"] = "Polski",
		["de"] = "Deutsch",
		["es"] = "Espanol",
		["fr"] = "Francais",
		["it"] = "Italiano",
		["pt"] = "Portugues",
		["nl"] = "Nederlands",
		["uk"] = "Ukrainian",
		["ru"] = "Russian",
		["cs"] = "Cestina",
		["sv"] = "Svenska",
		["tr"] = "Turkce",
		["ja"] = "Japanese",
		["zh"] = "Chinese",
		["ko"] = "Korean"
	};

	private readonly ListBox _list = new ListBox
	{
		MinWidth = 220.0,
		MaxWidth = 280.0
	};

	private readonly Grid _editor = new Grid();

	private readonly TextBlock _empty = new TextBlock
	{
		Text = Loc.T("Select or add a mode."),
		Margin = new Thickness(24.0),
		Foreground = Brushes.Gray
	};

	private readonly ScrollViewer _scroll = new ScrollViewer
	{
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto
	};

	private readonly TextBox _name = new TextBox();

	private readonly TextBox _provider = new TextBox();

	private readonly TextBox _aiModel = new TextBox();

	private readonly TextBox _words = new TextBox();

	private readonly TextBox _urlInput = new TextBox();

	private readonly Button _iconBtn = new Button
	{
		Width = 48.0,
		Height = 36.0,
		FontSize = 20.0
	};

	private readonly CheckBox _enabled = new CheckBox
	{
		Content = Loc.T("Enabled")
	};

	private readonly CheckBox _default = new CheckBox
	{
		Content = Loc.T("Default mode (used when no trigger matches)")
	};

	private readonly CheckBox _enh = new CheckBox
	{
		Content = Loc.T("AI enhancement (indeterminate = follow global setting)"),
		IsThreeState = true
	};

	private readonly CheckBox _clip = new CheckBox
	{
		Content = Loc.T("Use clipboard text as context")
	};

	private readonly CheckBox _sel = new CheckBox
	{
		Content = Loc.T("Use selected text as context")
	};

	private readonly CheckBox _scr = new CheckBox
	{
		Content = Loc.T("Use on-screen text as context (OCR of the active window)")
	};

	private readonly CheckBox _assistant = new CheckBox
	{
		Content = Loc.T("Assistant mode (answer instead of rewriting)")
	};

	private readonly ComboBox _model = new ComboBox();

	private readonly ComboBox _lang = new ComboBox();

	private readonly ComboBox _prompt = new ComboBox();

	private readonly ComboBox _autoSend = new ComboBox();

	private readonly ComboBox _paste = new ComboBox();

	private readonly ListBox _apps = new ListBox
	{
		MinHeight = 60.0,
		MaxHeight = 140.0
	};

	private readonly ListBox _urls = new ListBox
	{
		MinHeight = 48.0,
		MaxHeight = 120.0
	};

	private readonly StackPanel _warnings = new StackPanel();

	private Mode? _cur;

	private bool _loading;

	public ModesPage()
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(12.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0)
		};
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
		DockPanel.SetDock(wrapPanel, Dock.Top);
		Button element = Btn(Loc.T("+ Add"), AddClick);
		wrapPanel.Children.Add(element);
		wrapPanel.Children.Add(Btn(Loc.T("Duplicate"), delegate
		{
			if (_cur != null)
			{
				Mode select = ModeService.Duplicate(_cur);
				Refresh(select);
			}
		}));
		wrapPanel.Children.Add(Btn(Loc.T("Delete"), DeleteClick));
		wrapPanel.Children.Add(Btn("▲", delegate
		{
			Move(-1);
		}));
		wrapPanel.Children.Add(Btn("▼", delegate
		{
			Move(1);
		}));
		dockPanel.Children.Add(wrapPanel);
		_list.SelectionChanged += delegate
		{
			if (_list.SelectedItem is ListBoxItem { Tag: Mode tag })
			{
				Load(tag);
			}
		};
		dockPanel.Children.Add(_list);
		Grid.SetColumn(dockPanel, 0);
		grid.Children.Add(dockPanel);
		BuildEditor();
		_scroll.Content = _editor;
		Grid element2 = new Grid
		{
			Children = 
			{
				(UIElement)_scroll,
				(UIElement)_empty
			}
		};
		Grid.SetColumn(element2, 1);
		grid.Children.Add(element2);
		base.Content = grid;
		Refresh(ModeService.Active ?? ModeService.Modes.FirstOrDefault());
	}

	private static Button Btn(string text, RoutedEventHandler h)
	{
		Button button = new Button();
		button.Content = text;
		button.Margin = new Thickness(0.0, 0.0, 4.0, 4.0);
		button.Padding = new Thickness(8.0, 3.0, 8.0, 3.0);
		button.Click += h;
		return button;
	}

	private static TextBlock Label(string t)
	{
		return new TextBlock
		{
			Text = t,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 12.0, 0.0, 4.0)
		};
	}

	private static TextBlock Hint(string t)
	{
		return new TextBlock
		{
			Text = t,
			Foreground = Brushes.Gray,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
	}

	private void BuildEditor()
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(4.0, 0.0, 12.0, 24.0),
			MaxWidth = 620.0,
			HorizontalAlignment = HorizontalAlignment.Left
		};
		stackPanel.Children.Add(_warnings);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		_iconBtn.Click += IconClick;
		DockPanel.SetDock(_iconBtn, Dock.Left);
		_iconBtn.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		dockPanel.Children.Add(_iconBtn);
		_name.FontSize = 15.0;
		_name.VerticalContentAlignment = VerticalAlignment.Center;
		_name.TextChanged += delegate
		{
			Commit();
		};
		dockPanel.Children.Add(_name);
		stackPanel.Children.Add(dockPanel);
		CheckBox[] array = new CheckBox[2] { _enabled, _default };
		foreach (CheckBox checkBox in array)
		{
			checkBox.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
			checkBox.Click += delegate
			{
				Commit();
			};
			stackPanel.Children.Add(checkBox);
		}
		stackPanel.Children.Add(Label(Loc.T("Transcription")));
		_model.Items.Add(new ComboBoxItem
		{
			Content = Loc.T("(Global setting)"),
			Tag = ""
		});
		WhisperModelInfo[] models = ModelManager.Models;
		foreach (WhisperModelInfo whisperModelInfo in models)
		{
			_model.Items.Add(new ComboBoxItem
			{
				Content = whisperModelInfo.Display + " (" + whisperModelInfo.Size + ")",
				Tag = whisperModelInfo.Name
			});
		}
		_model.SelectionChanged += delegate
		{
			Commit();
		};
		stackPanel.Children.Add(_model);
		stackPanel.Children.Add(Label(Loc.T("Language")));
		foreach (KeyValuePair<string, string> language in Languages)
		{
			_lang.Items.Add(new ComboBoxItem
			{
				Content = Loc.T(language.Value),
				Tag = language.Key
			});
		}
		_lang.SelectionChanged += delegate
		{
			Commit();
		};
		stackPanel.Children.Add(_lang);
		stackPanel.Children.Add(Label(Loc.T("AI enhancement")));
		_enh.Click += delegate
		{
			Commit();
		};
		stackPanel.Children.Add(_enh);
		stackPanel.Children.Add(Label(Loc.T("Prompt")));
		_prompt.SelectionChanged += delegate
		{
			Commit();
		};
		stackPanel.Children.Add(_prompt);
		stackPanel.Children.Add(Label(Loc.T("AI provider id / model (optional overrides)")));
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		_provider.ToolTip = Loc.T("Provider id (leave empty for the global provider)");
		_aiModel.ToolTip = Loc.T("Model id (leave empty for the global model)");
		_provider.Margin = new Thickness(0.0, 0.0, 4.0, 0.0);
		_aiModel.Margin = new Thickness(4.0, 0.0, 0.0, 0.0);
		Grid.SetColumn(_aiModel, 1);
		_provider.TextChanged += delegate
		{
			Commit();
		};
		_aiModel.TextChanged += delegate
		{
			Commit();
		};
		grid.Children.Add(_provider);
		grid.Children.Add(_aiModel);
		stackPanel.Children.Add(grid);
		stackPanel.Children.Add(Label(Loc.T("Context sent to the AI")));
		array = new CheckBox[4] { _clip, _sel, _scr, _assistant };
		foreach (CheckBox checkBox2 in array)
		{
			checkBox2.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
			checkBox2.Click += delegate
			{
				Commit();
			};
			stackPanel.Children.Add(checkBox2);
		}
		stackPanel.Children.Add(Label(Loc.T("Output")));
		(string, AutoSendKey)[] array2 = new(string, AutoSendKey)[4]
		{
			(Loc.T("No auto-send"), AutoSendKey.None),
			(Loc.T("Press Enter after pasting"), AutoSendKey.Enter),
			(Loc.T("Press Ctrl+Enter after pasting"), AutoSendKey.CtrlEnter),
			(Loc.T("Press Shift+Enter after pasting"), AutoSendKey.ShiftEnter)
		};
		for (int i = 0; i < array2.Length; i++)
		{
			var (content, autoSendKey) = array2[i];
			_autoSend.Items.Add(new ComboBoxItem
			{
				Content = content,
				Tag = autoSendKey
			});
		}
		_autoSend.SelectionChanged += delegate
		{
			Commit();
		};
		stackPanel.Children.Add(_autoSend);
		_paste.Items.Add(new ComboBoxItem
		{
			Content = Loc.T("Paste via clipboard"),
			Tag = "clipboard"
		});
		_paste.Items.Add(new ComboBoxItem
		{
			Content = Loc.T("Type text directly"),
			Tag = "typing"
		});
		_paste.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		_paste.SelectionChanged += delegate
		{
			Commit();
		};
		stackPanel.Children.Add(_paste);
		stackPanel.Children.Add(new Separator
		{
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0)
		});
		stackPanel.Children.Add(Label(Loc.T("Triggers")));
		stackPanel.Children.Add(Hint(Loc.T("When one of these matches the active window, this mode is used automatically. Websites are read from Chrome, Edge, Firefox, Brave and others.")));
		stackPanel.Children.Add(new TextBlock
		{
			Text = Loc.T("Applications"),
			Margin = new Thickness(0.0, 6.0, 0.0, 4.0)
		});
		stackPanel.Children.Add(_apps);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
		};
		wrapPanel.Children.Add(Btn(Loc.T("Add installed app..."), delegate
		{
			PickApps(running: false);
		}));
		wrapPanel.Children.Add(Btn(Loc.T("Add running app..."), delegate
		{
			PickApps(running: true);
		}));
		wrapPanel.Children.Add(Btn(Loc.T("Remove selected"), delegate
		{
			if (_cur != null && _apps.SelectedIndex >= 0)
			{
				_cur.Apps.RemoveAt(_apps.SelectedIndex);
				Commit();
				LoadTriggers();
			}
		}));
		stackPanel.Children.Add(wrapPanel);
		stackPanel.Children.Add(new TextBlock
		{
			Text = Loc.T("Websites"),
			Margin = new Thickness(0.0, 8.0, 0.0, 4.0)
		});
		stackPanel.Children.Add(_urls);
		DockPanel dockPanel2 = new DockPanel
		{
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
		};
		Button element = Btn(Loc.T("Add"), delegate
		{
			AddUrl();
		});
		DockPanel.SetDock(element, Dock.Right);
		Button element2 = Btn(Loc.T("Remove selected"), delegate
		{
			if (_cur != null && _urls.SelectedIndex >= 0)
			{
				_cur.Urls.RemoveAt(_urls.SelectedIndex);
				Commit();
				LoadTriggers();
			}
		});
		DockPanel.SetDock(element2, Dock.Right);
		dockPanel2.Children.Add(element2);
		dockPanel2.Children.Add(element);
		_urlInput.ToolTip = Loc.T("e.g. github.com or docs.google.com/document");
		_urlInput.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				AddUrl();
			}
		};
		_urlInput.Margin = new Thickness(0.0, 0.0, 4.0, 4.0);
		dockPanel2.Children.Add(_urlInput);
		stackPanel.Children.Add(dockPanel2);
		Button element3 = Btn(Loc.T("Add from template..."), delegate(object s, RoutedEventArgs _)
		{
			ContextMenu contextMenu = new ContextMenu();
			TriggerTemplate[] all = TriggerTemplates.All;
			foreach (TriggerTemplate triggerTemplate in all)
			{
				TriggerTemplate tt = triggerTemplate;
				MenuItem menuItem = new MenuItem
				{
					Header = Loc.F("{0}  {1}  ({2} apps, {3} sites)", triggerTemplate.Icon, Loc.T(triggerTemplate.Name), triggerTemplate.Apps.Length, triggerTemplate.Websites.Length)
				};
				menuItem.Click += delegate
				{
					if (_cur != null)
					{
						TriggerTemplates.Apply(_cur, tt);
						Commit();
						LoadTriggers();
					}
				};
				contextMenu.Items.Add(menuItem);
			}
			contextMenu.PlacementTarget = (UIElement)s;
			contextMenu.IsOpen = true;
		});
		stackPanel.Children.Add(element3);
		stackPanel.Children.Add(new TextBlock
		{
			Text = Loc.T("Spoken trigger words (one per line)"),
			Margin = new Thickness(0.0, 10.0, 0.0, 4.0)
		});
		stackPanel.Children.Add(Hint(Loc.T("Say the phrase at the start or end of your dictation to switch to this mode, e.g. \"email, ...\". The phrase is removed from the text.")));
		_words.AcceptsReturn = true;
		_words.MinHeight = 56.0;
		_words.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
		_words.TextChanged += delegate
		{
			Commit();
		};
		stackPanel.Children.Add(_words);
		_editor.Children.Add(stackPanel);
	}

	private void Refresh(Mode? select)
	{
		_list.Items.Clear();
		ListBoxItem listBoxItem = null;
		foreach (Mode mode in ModeService.Modes)
		{
			ListBoxItem listBoxItem2 = new ListBoxItem
			{
				Tag = mode,
				Content = ItemContent(mode),
				Opacity = (mode.Enabled ? 1.0 : 0.5)
			};
			_list.Items.Add(listBoxItem2);
			if (select != null && mode.Id == select.Id)
			{
				listBoxItem = listBoxItem2;
			}
		}
		if (listBoxItem != null)
		{
			_list.SelectedItem = listBoxItem;
		}
		else if (_list.Items.Count > 0)
		{
			_list.SelectedIndex = 0;
		}
		else
		{
			Load(null);
		}
	}

	private static UIElement ItemContent(Mode m)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = m.Icon,
			FontSize = 18.0,
			Width = 30.0,
			VerticalAlignment = VerticalAlignment.Center
		});
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(new TextBlock
		{
			Text = m.Name + (m.IsDefault ? ("  " + Loc.T("(default)")) : ""),
			FontWeight = FontWeights.SemiBold
		});
		List<string> list = new List<string>();
		if (ModeService.Active?.Id == m.Id)
		{
			list.Add(Loc.T("active"));
		}
		if (m.Apps.Count > 0)
		{
			list.Add(Loc.F("{0} apps", m.Apps.Count));
		}
		if (m.Urls.Count > 0)
		{
			list.Add(Loc.F("{0} sites", m.Urls.Count));
		}
		if (m.TriggerWords.Count > 0)
		{
			list.Add(Loc.F("{0} words", m.TriggerWords.Count));
		}
		if (list.Count > 0)
		{
			stackPanel2.Children.Add(new TextBlock
			{
				Text = string.Join(" - ", list),
				FontSize = 11.0,
				Foreground = Brushes.Gray
			});
		}
		stackPanel.Children.Add(stackPanel2);
		return stackPanel;
	}

	private void AddClick(object s, RoutedEventArgs e)
	{
		ContextMenu contextMenu = new ContextMenu();
		MenuItem menuItem = new MenuItem
		{
			Header = Loc.T("Blank mode")
		};
		menuItem.Click += delegate
		{
			Mode mode2 = new Mode
			{
				Name = ModeService.UniqueName("New Mode")
			};
			ModeService.Add(mode2);
			Refresh(mode2);
		};
		contextMenu.Items.Add(menuItem);
		contextMenu.Items.Add(new Separator());
		(string, Guid, string)[] kinds = StarterModes.Kinds;
		for (int i = 0; i < kinds.Length; i++)
		{
			(string, Guid, string) tuple = kinds[i];
			(string Kind, Guid Id, string Description) kind = tuple;
			MenuItem menuItem2 = new MenuItem
			{
				Header = Loc.T(tuple.Item1) + " - " + Loc.T(tuple.Item3)
			};
			menuItem2.Click += delegate
			{
				Mode mode = StarterModes.Create(kind.Kind);
				mode.Id = Guid.NewGuid();
				mode.IsDefault = false;
				mode.Name = ModeService.UniqueName(mode.Name);
				ModeService.Add(mode);
				Refresh(mode);
			};
			contextMenu.Items.Add(menuItem2);
		}
		contextMenu.PlacementTarget = (UIElement)s;
		contextMenu.IsOpen = true;
	}

	private void DeleteClick(object s, RoutedEventArgs e)
	{
		if (_cur != null && MessageBox.Show(Loc.F("Delete mode '{0}'?", _cur.Name), Loc.T("Delete mode"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
		{
			bool isDefault = _cur.IsDefault;
			ModeService.Remove(_cur);
			if (isDefault && ModeService.Modes.Count > 0)
			{
				ModeService.SetDefault(ModeService.Modes[0]);
			}
			Refresh(null);
		}
	}

	private void Move(int d)
	{
		if (_cur != null)
		{
			ModeService.Move(_cur, d);
			Refresh(_cur);
		}
	}

	private static void Select(ComboBox c, object? tag)
	{
		foreach (ComboBoxItem item in (IEnumerable)c.Items)
		{
			if (object.Equals(item.Tag, tag))
			{
				c.SelectedItem = item;
				return;
			}
		}
		c.SelectedIndex = ((c.Items.Count <= 0) ? (-1) : 0);
	}

	private void Load(Mode? m)
	{
		_loading = true;
		try
		{
			_cur = m;
			_empty.Visibility = ((m != null) ? Visibility.Collapsed : Visibility.Visible);
			_editor.Visibility = ((m == null) ? Visibility.Collapsed : Visibility.Visible);
			if (m == null)
			{
				return;
			}
			_name.Text = m.Name;
			_iconBtn.Content = m.Icon;
			_enabled.IsChecked = m.Enabled;
			_default.IsChecked = m.IsDefault;
			Select(_model, m.ModelId ?? "");
			Select(_lang, m.Language ?? "");
			_enh.IsChecked = m.EnhanceEnabled;
			_prompt.Items.Clear();
			_prompt.Items.Add(new ComboBoxItem
			{
				Content = Loc.T("(Global active prompt)"),
				Tag = null
			});
			foreach (PromptEntry item in Prompts.All(App.Instance.Settings))
			{
				_prompt.Items.Add(new ComboBoxItem
				{
					Content = item.Title,
					Tag = item.Id
				});
			}
			Select(_prompt, m.PromptId);
			_provider.Text = m.AiProviderId ?? "";
			_aiModel.Text = m.AiModel ?? "";
			_clip.IsChecked = m.UseClipboardContext;
			_sel.IsChecked = m.UseSelectedTextContext;
			_scr.IsChecked = m.UseScreenContext;
			_assistant.IsChecked = m.IsAssistant;
			Select(_autoSend, m.AutoSend);
			Select(_paste, m.PasteMethod);
			_words.Text = string.Join(Environment.NewLine, m.TriggerWords);
			LoadTriggers();
			ShowWarnings();
		}
		finally
		{
			_loading = false;
		}
	}

	private void LoadTriggers()
	{
		if (_cur == null)
		{
			return;
		}
		bool loading = _loading;
		_loading = true;
		_apps.Items.Clear();
		foreach (AppTrigger app in _cur.Apps)
		{
			_apps.Items.Add((string.IsNullOrEmpty(app.Name) || app.Name == app.Process) ? app.Process : (app.Name + "  (" + app.Process + ")"));
		}
		_urls.Items.Clear();
		foreach (string url in _cur.Urls)
		{
			_urls.Items.Add(url);
		}
		_loading = loading;
		ShowWarnings();
		RefreshItemOnly();
	}

	private void Commit()
	{
		if (!_loading && _cur != null)
		{
			Mode cur = _cur;
			cur.Name = _name.Text;
			cur.Enabled = _enabled.IsChecked.GetValueOrDefault();
			bool valueOrDefault = _default.IsChecked.GetValueOrDefault();
			cur.ModelId = ((_model.SelectedItem as ComboBoxItem)?.Tag as string) ?? "";
			cur.Language = ((_lang.SelectedItem as ComboBoxItem)?.Tag as string) ?? "";
			cur.EnhanceEnabled = _enh.IsChecked;
			cur.PromptId = (_prompt.SelectedItem as ComboBoxItem)?.Tag as Guid?;
			cur.AiProviderId = _provider.Text.Trim();
			cur.AiModel = _aiModel.Text.Trim();
			cur.UseClipboardContext = _clip.IsChecked.GetValueOrDefault();
			cur.UseSelectedTextContext = _sel.IsChecked.GetValueOrDefault();
			cur.UseScreenContext = _scr.IsChecked.GetValueOrDefault();
			cur.IsAssistant = _assistant.IsChecked.GetValueOrDefault();
			if ((_autoSend.SelectedItem as ComboBoxItem)?.Tag is AutoSendKey autoSend)
			{
				cur.AutoSend = autoSend;
			}
			cur.PasteMethod = ((_paste.SelectedItem as ComboBoxItem)?.Tag as string) ?? "clipboard";
			cur.TriggerWords = (from x in _words.Text.Split('\n')
				select x.Trim() into x
				where x.Length > 0
				select x).ToList();
			if (valueOrDefault && !cur.IsDefault)
			{
				ModeService.SetDefault(cur);
			}
			else if (!valueOrDefault && cur.IsDefault)
			{
				_loading = true;
				_default.IsChecked = true;
				_loading = false;
			}
			else
			{
				ModeService.Save();
			}
			ShowWarnings();
			RefreshItemOnly();
		}
	}

	private void RefreshItemOnly()
	{
		if (_cur == null)
		{
			return;
		}
		foreach (ListBoxItem item in (IEnumerable)_list.Items)
		{
			if (item.Tag == _cur)
			{
				item.Content = ItemContent(_cur);
				item.Opacity = (_cur.Enabled ? 1.0 : 0.5);
			}
		}
	}

	private void ShowWarnings()
	{
		_warnings.Children.Clear();
		if (_cur == null)
		{
			return;
		}
		foreach (ModeIssue item in ModeValidator.Validate(_cur, ModeService.Modes))
		{
			bool flag = item.Level == ModeIssueLevel.Error;
			_warnings.Children.Add(new Border
			{
				Background = new SolidColorBrush(flag ? Color.FromRgb(253, 231, 233) : Color.FromRgb(byte.MaxValue, 244, 206)),
				Padding = new Thickness(8.0, 4.0, 8.0, 4.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0),
				CornerRadius = new CornerRadius(4.0),
				Child = new TextBlock
				{
					Text = (flag ? Loc.T("Error: ") : Loc.T("Warning: ")) + item.Message,
					TextWrapping = TextWrapping.Wrap,
					Foreground = Brushes.Black
				}
			});
		}
	}

	private void AddUrl()
	{
		if (_cur == null)
		{
			return;
		}
		string u = ModeService.CleanUrl(_urlInput.Text);
		if (u.Length != 0)
		{
			if (!_cur.Urls.Any((string x) => ModeService.CleanUrl(x) == u))
			{
				_cur.Urls.Add(u);
			}
			_urlInput.Clear();
			Commit();
			LoadTriggers();
		}
	}

	private void IconClick(object s, RoutedEventArgs e)
	{
		if (_cur == null)
		{
			return;
		}
		WrapPanel wrapPanel = new WrapPanel
		{
			Width = 300.0
		};
		Popup pop = new Popup
		{
			PlacementTarget = _iconBtn,
			StaysOpen = false,
			AllowsTransparency = true
		};
		string[] emojis = Emojis;
		foreach (string text in emojis)
		{
			Button button = new Button
			{
				Content = text,
				FontSize = 20.0,
				Width = 36.0,
				Height = 36.0,
				Margin = new Thickness(1.0)
			};
			string v2 = text;
			button.Click += delegate
			{
				Set(v2);
			};
			wrapPanel.Children.Add(button);
		}
		TextBox custom = new TextBox
		{
			Width = 200.0,
			Margin = new Thickness(2.0, 6.0, 4.0, 2.0),
			ToolTip = Loc.T("Type or paste any emoji (Win + . opens the emoji panel)")
		};
		Button button2 = new Button
		{
			Content = Loc.T("Use"),
			Margin = new Thickness(0.0, 6.0, 0.0, 2.0),
			Padding = new Thickness(8.0, 2.0, 8.0, 2.0)
		};
		button2.Click += delegate
		{
			Set(custom.Text);
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(custom);
		stackPanel.Children.Add(button2);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(wrapPanel);
		stackPanel2.Children.Add(stackPanel);
		pop.Child = new Border
		{
			Child = stackPanel2,
			Padding = new Thickness(8.0),
			BorderThickness = new Thickness(1.0),
			BorderBrush = Brushes.Gray,
			Background = SystemColors.WindowBrush,
			CornerRadius = new CornerRadius(6.0)
		};
		pop.IsOpen = true;
		void Set(string v)
		{
			if (_cur != null && !string.IsNullOrWhiteSpace(v))
			{
				_cur.Icon = v.Trim();
				_iconBtn.Content = _cur.Icon;
				pop.IsOpen = false;
				Commit();
			}
		}
	}

	private void PickApps(bool running)
	{
		if (_cur == null)
		{
			return;
		}
		Window win = new Window
		{
			Title = (running ? Loc.T("Add running application") : Loc.T("Add installed application")),
			Width = 420.0,
			Height = 520.0,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = Window.GetWindow(this)
		};
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(12.0)
		};
		TextBox search = new TextBox
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		DockPanel.SetDock(search, Dock.Top);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		DockPanel.SetDock(stackPanel, Dock.Bottom);
		TextBlock status = new TextBlock
		{
			Text = Loc.T("Loading..."),
			Foreground = Brushes.Gray
		};
		DockPanel.SetDock(status, Dock.Top);
		ListBox list = new ListBox
		{
			SelectionMode = SelectionMode.Extended,
			DisplayMemberPath = "Name"
		};
		Button button = new Button
		{
			Content = Loc.T("Add"),
			Width = 80.0,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			IsDefault = true
		};
		Button element = new Button
		{
			Content = Loc.T("Cancel"),
			Width = 80.0,
			IsCancel = true
		};
		stackPanel.Children.Add(button);
		stackPanel.Children.Add(element);
		dockPanel.Children.Add(search);
		dockPanel.Children.Add(status);
		dockPanel.Children.Add(stackPanel);
		dockPanel.Children.Add(list);
		win.Content = dockPanel;
		List<InstalledApp> all = new List<InstalledApp>();
		search.TextChanged += delegate
		{
			Filter();
		};
		button.Click += delegate
		{
			Accept();
		};
		list.MouseDoubleClick += delegate
		{
			if (list.SelectedItem != null)
			{
				Accept();
			}
		};
		win.Loaded += async delegate
		{
			all = await Task.Run(() => (!running) ? InstalledApps.Load() : InstalledApps.Running());
			status.Text = Loc.F("{0} applications", all.Count);
			Filter();
		};
		if (win.ShowDialog().GetValueOrDefault())
		{
			Commit();
			LoadTriggers();
		}
		void Accept()
		{
			if (_cur != null)
			{
				foreach (InstalledApp a2 in list.SelectedItems)
				{
					if (!_cur.Apps.Any((AppTrigger x) => x.Key == AppTrigger.NormProc(a2.Process)))
					{
						_cur.Apps.Add(new AppTrigger
						{
							Name = a2.Name,
							Process = a2.Process,
							ExePath = a2.ExePath
						});
					}
				}
				win.DialogResult = true;
			}
		}
		void Filter()
		{
			string q = search.Text.Trim();
			list.ItemsSource = all.Where((InstalledApp a) => q.Length == 0 || a.Name.Contains(q, StringComparison.CurrentCultureIgnoreCase) || a.Process.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
		}
	}
}
