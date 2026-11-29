using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

public class EnhancementPage : UserControl
{
	private readonly AppSettings _s = App.Instance.Settings;

	private readonly EnhancementConfig _c = EnhancementStore.Config;

	private readonly StackPanel _root = new StackPanel
	{
		Margin = new Thickness(24.0)
	};

	private ComboBox _providerBox;

	private ComboBox _modelBox;

	private ComboBox _templateBox;

	private PasswordBox _keyBox;

	private TextBox _urlBox;

	private TextBox _cliBox;

	private TextBox _cliTimeout;

	private TextBlock _status;

	private StackPanel _keyRow;

	private StackPanel _urlRow;

	private StackPanel _cliPanel;

	private StackPanel _modelRow;

	private bool _loading;

	private WrapPanel _promptGrid;

	private TextBox _pTitle;

	private TextBox _pText;

	private CheckBox _pSys;

	private Button _pSave;

	private Button _pDelete;

	private Button _pDuplicate;

	private PromptEntry? _editing;

	private bool _editingIsNew;

	private WrapPanel _fillers;

	private StackPanel _editor;

	private AiProviderInfo Current => (AiProviderInfo)(_providerBox.SelectedItem ?? AiProviders.All[0]);

	public EnhancementPage()
	{
		base.Content = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = _root
		};
		BuildGeneral();
		BuildProvider();
		BuildContext();
		BuildPrompts();
		BuildFillers();
		LoadProvider();
		RefreshPrompts();
		RefreshFillers();
	}

	private static TextBlock Heading(string t)
	{
		return new TextBlock
		{
			Text = t,
			FontSize = 16.0,
			FontWeight = FontWeights.SemiBold,
			Margin = new Thickness(0.0, 22.0, 0.0, 8.0)
		};
	}

	private static TextBlock Hint(string t)
	{
		return new TextBlock
		{
			Text = t,
			Opacity = 0.65,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
	}

	private static StackPanel Row(string label, UIElement el, double labelWidth = 110.0)
	{
		return new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 3.0, 0.0, 3.0),
			Children = 
			{
				(UIElement)new TextBlock
				{
					Text = label,
					Width = labelWidth,
					VerticalAlignment = VerticalAlignment.Center
				},
				el
			}
		};
	}

	private static Button Btn(string text, RoutedEventHandler h)
	{
		Button button = new Button();
		button.Content = text;
		button.Click += h;
		return button;
	}

	private void Save()
	{
		_s.Save();
		EnhancementStore.Save();
	}

	private void BuildGeneral()
	{
		_root.Children.Add(new TextBlock
		{
			Text = Loc.T("AI Enhancement"),
			FontSize = 22.0,
			FontWeight = FontWeights.Bold
		});
		_root.Children.Add(Hint(Loc.T("Clean up transcripts with an AI model of your choice. Your API keys are stored encrypted for this Windows user only.")));
		CheckBox en = new CheckBox
		{
			Content = Loc.T("Enable AI enhancement"),
			IsChecked = _s.EnhanceEnabled
		};
		en.Click += delegate
		{
			_s.EnhanceEnabled = en.IsChecked.GetValueOrDefault();
			Save();
		};
		_root.Children.Add(en);
	}

	private void BuildProvider()
	{
		_root.Children.Add(Heading(Loc.T("Provider")));
		_providerBox = new ComboBox
		{
			Width = 280.0,
			ItemsSource = AiProviders.All,
			DisplayMemberPath = "Name"
		};
		_providerBox.SelectionChanged += delegate
		{
			if (!_loading)
			{
				OnProviderChanged();
			}
		};
		_root.Children.Add(Row(Loc.T("Provider"), _providerBox));
		_keyBox = new PasswordBox
		{
			Width = 280.0
		};
		_keyBox.LostFocus += delegate
		{
			SaveProvider();
		};
		_keyRow = Row(Loc.T("API key"), _keyBox);
		_root.Children.Add(_keyRow);
		_urlBox = new TextBox
		{
			Width = 280.0
		};
		_urlBox.LostFocus += delegate
		{
			SaveProvider();
		};
		_urlRow = Row(Loc.T("Base URL"), _urlBox);
		_root.Children.Add(_urlRow);
		_modelBox = new ComboBox
		{
			Width = 280.0,
			IsEditable = true
		};
		_modelBox.LostFocus += delegate
		{
			SaveProvider();
		};
		_modelBox.SelectionChanged += delegate
		{
			if (!_loading && _modelBox.SelectedItem is string)
			{
				SaveProvider();
			}
		};
		_modelRow = Row(Loc.T("Model"), _modelBox);
		_modelRow.Children.Add(new Button
		{
			Content = Loc.T("Fetch models"),
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0)
		});
		((Button)_modelRow.Children[2]).Click += async delegate
		{
			await FetchModels();
		};
		_root.Children.Add(_modelRow);
		_cliPanel = new StackPanel();
		_templateBox = new ComboBox
		{
			Width = 280.0,
			ItemsSource = LocalCliService.Templates.Select(((string Name, string Command) t) => t.Name).ToList()
		};
		_templateBox.SelectionChanged += delegate
		{
			if (!_loading && _templateBox.SelectedIndex >= 0)
			{
				_cli().Template = LocalCliService.Templates[_templateBox.SelectedIndex].Name;
				_cliBox.Text = LocalCliService.Templates[_templateBox.SelectedIndex].Command;
				SaveProvider();
			}
		};
		_cliPanel.Children.Add(Row(Loc.T("Template"), _templateBox));
		_cliBox = new TextBox
		{
			Width = 520.0,
			Height = 70.0,
			AcceptsReturn = true,
			TextWrapping = TextWrapping.Wrap,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		};
		_cliBox.LostFocus += delegate
		{
			SaveProvider();
		};
		_cliPanel.Children.Add(Row(Loc.T("Command"), _cliBox));
		_cliTimeout = new TextBox
		{
			Width = 60.0
		};
		_cliTimeout.LostFocus += delegate
		{
			SaveProvider();
		};
		_cliPanel.Children.Add(Row(Loc.T("Timeout (s)"), _cliTimeout));
		_cliPanel.Children.Add(Hint(Loc.T("Runs in PowerShell. The prompt is sent on stdin, or use $VOICESCR_SYSTEM_PROMPT, $VOICESCR_USER_PROMPT and $VOICESCR_FULL_PROMPT in the command.")));
		_root.Children.Add(_cliPanel);
		TextBox to = new TextBox
		{
			Width = 60.0,
			Text = _c.TimeoutSeconds.ToString()
		};
		to.LostFocus += delegate
		{
			if (int.TryParse(to.Text, out var result) && result > 0)
			{
				_c.TimeoutSeconds = result;
				Save();
			}
			to.Text = _c.TimeoutSeconds.ToString();
		};
		_root.Children.Add(Row(Loc.T("Timeout (s)"), to));
		CheckBox retry = new CheckBox
		{
			Content = Loc.T("Retry once on timeout"),
			IsChecked = _c.RetryOnTimeout
		};
		retry.Click += delegate
		{
			_c.RetryOnTimeout = retry.IsChecked.GetValueOrDefault();
			Save();
		};
		_root.Children.Add(retry);
		Button button = Btn(Loc.T("Test connection"), async delegate
		{
			await TestConnection();
		});
		button.Margin = new Thickness(0.0, 8.0, 8.0, 0.0);
		_status = new TextBlock
		{
			VerticalAlignment = VerticalAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(button);
		stackPanel.Children.Add(_status);
		_root.Children.Add(stackPanel);
	}

	private LocalCliSettings _cli()
	{
		return _c.LocalCli;
	}

	private void LoadProvider()
	{
		_loading = true;
		AiProviderInfo aiProviderInfo = AiProviders.Find(_c.SelectedProviderId) ?? AiProviders.All[0];
		_providerBox.SelectedItem = aiProviderInfo;
		ShowProvider(aiProviderInfo);
		_loading = false;
	}

	private void ShowProvider(AiProviderInfo info)
	{
		ProviderSettings providerSettings = _c.For(info.Id);
		bool flag = info.Kind == ProviderKind.LocalCli;
		_keyRow.Visibility = ((!info.RequiresKey) ? Visibility.Collapsed : Visibility.Visible);
		_urlRow.Visibility = ((!info.EditableBaseUrl) ? Visibility.Collapsed : Visibility.Visible);
		_modelRow.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
		_cliPanel.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		_keyBox.Password = providerSettings.ApiKey;
		_urlBox.Text = (string.IsNullOrEmpty(providerSettings.BaseUrl) ? info.DefaultBaseUrl : providerSettings.BaseUrl);
		_modelBox.ItemsSource = EnhancementCatalog.ModelsFor(info.Id);
		_modelBox.Text = EnhancementCatalog.CurrentModel(info.Id);
		_cliBox.Text = _c.LocalCli.Command;
		_cliTimeout.Text = _c.LocalCli.TimeoutSeconds.ToString("0");
		_templateBox.SelectedItem = _c.LocalCli.Template;
		_status.Text = "";
	}

	private void OnProviderChanged()
	{
		_c.SelectedProviderId = Current.Id;
		Save();
		_loading = true;
		ShowProvider(Current);
		_loading = false;
	}

	private void SaveProvider()
	{
		if (_loading)
		{
			return;
		}
		AiProviderInfo current = Current;
		ProviderSettings providerSettings = _c.For(current.Id);
		if (current.Kind == ProviderKind.LocalCli)
		{
			_c.LocalCli.Command = _cliBox.Text.Trim();
			if (double.TryParse(_cliTimeout.Text, out var result) && result >= 5.0)
			{
				_c.LocalCli.TimeoutSeconds = result;
			}
		}
		else
		{
			if (current.RequiresKey)
			{
				providerSettings.ApiKey = _keyBox.Password.Trim();
			}
			if (current.EditableBaseUrl)
			{
				string text = _urlBox.Text.Trim();
				providerSettings.BaseUrl = ((text == current.DefaultBaseUrl) ? "" : text);
			}
			string text3 = (providerSettings.Model = (_modelBox.Text ?? "").Trim());
			if (text3.Length > 0 && !current.Models.Contains(text3) && !providerSettings.ExtraModels.Contains(text3))
			{
				providerSettings.ExtraModels.Add(text3);
			}
		}
		_c.SelectedProviderId = current.Id;
		Save();
	}

	private async Task FetchModels()
	{
		SaveProvider();
		_status.Text = Loc.T("Fetching models...");
		try
		{
			List<string> list = await AiClient.FetchModelsAsync(Current.Id);
			_c.For(Current.Id).ExtraModels = list.Where((string x) => !Current.Models.Contains(x)).ToList();
			Save();
			string text = _modelBox.Text;
			_modelBox.ItemsSource = EnhancementCatalog.ModelsFor(Current.Id);
			_modelBox.Text = ((string.IsNullOrWhiteSpace(text) && list.Count > 0) ? list[0] : text);
			SaveProvider();
			_status.Text = Loc.F("Found {0} models.", list.Count);
		}
		catch (Exception ex)
		{
			_status.Text = Loc.T("Could not fetch models: ") + EnhancementFailureFormatter.Description(ex);
		}
	}

	private async Task TestConnection()
	{
		SaveProvider();
		_status.Text = Loc.T("Testing...");
		try
		{
			string text = await AiClient.TestAsync(Current.Id, _modelBox.Text.Trim());
			_status.Text = Loc.T("Connected. Reply: ") + ((text.Length > 60) ? (text.Substring(0, 60) + "...") : text);
		}
		catch (Exception ex)
		{
			_status.Text = Loc.T("Failed: ") + EnhancementFailureFormatter.Description(ex);
		}
	}

	private void BuildContext()
	{
		_root.Children.Add(Heading(Loc.T("Context sent to the AI")));
		_root.Children.Add(Hint(Loc.T("Extra information that helps the model fix names and understand references. Modes can override these.")));
		Add("Use selected text", _c.UseSelectedTextContext, delegate(bool v)
		{
			_c.UseSelectedTextContext = v;
		});
		Add("Use clipboard content", _c.UseClipboardContext, delegate(bool v)
		{
			_c.UseClipboardContext = v;
		});
		Add("Use text from the active window (screen context)", _c.UseScreenContext, delegate(bool v)
		{
			_c.UseScreenContext = v;
		});
		void Add(string text, bool val, Action<bool> set)
		{
			Action<bool> set2 = set;
			CheckBox cb = new CheckBox
			{
				Content = Loc.T(text),
				IsChecked = val
			};
			cb.Click += delegate
			{
				set2(cb.IsChecked.GetValueOrDefault());
				Save();
			};
			_root.Children.Add(cb);
		}
	}

	private void BuildPrompts()
	{
		_root.Children.Add(Heading(Loc.T("Prompts")));
		_root.Children.Add(Hint(Loc.T("Click a prompt to make it the default. Built-in prompts are read-only; duplicate one to customize it.")));
		_promptGrid = new WrapPanel();
		_root.Children.Add(_promptGrid);
		Button button = Btn(Loc.T("+ New prompt"), delegate
		{
			BeginEdit(new PromptEntry
			{
				Title = "",
				Text = "<TASK>\n\n</TASK>"
			}, isNew: true);
		});
		button.Margin = new Thickness(0.0, 8.0, 8.0, 8.0);
		_root.Children.Add(button);
		_pTitle = new TextBox
		{
			Width = 360.0
		};
		_pText = new TextBox
		{
			Width = 640.0,
			Height = 220.0,
			AcceptsReturn = true,
			TextWrapping = TextWrapping.Wrap,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			FontFamily = new FontFamily("Consolas")
		};
		_pSys = new CheckBox
		{
			Content = Loc.T("Use system instructions (wrap with VoiceScr's transcript-cleaning rules)")
		};
		_pSave = Btn(Loc.T("Save"), delegate
		{
			SavePrompt();
		});
		_pDelete = Btn(Loc.T("Delete"), delegate
		{
			DeletePrompt();
		});
		_pDuplicate = Btn(Loc.T("Duplicate as custom"), delegate
		{
			if (_editing != null)
			{
				BeginEdit(new PromptEntry
				{
					Title = Prompts.DisplayTitle(_editing) + Loc.T(" (copy)"),
					Text = _editing.Text,
					UseSystemInstructions = _editing.UseSystemInstructions
				}, isNew: true);
			}
		});
		StackPanel stackPanel = new StackPanel
		{
			Name = "Editor",
			Visibility = Visibility.Collapsed,
			Tag = "editor"
		};
		stackPanel.Children.Add(Row(Loc.T("Title"), _pTitle, 60.0));
		stackPanel.Children.Add(_pText);
		stackPanel.Children.Add(_pSys);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		stackPanel2.Children.Add(_pSave);
		stackPanel2.Children.Add(_pDuplicate);
		stackPanel2.Children.Add(_pDelete);
		stackPanel.Children.Add(stackPanel2);
		_editor = stackPanel;
		_root.Children.Add(stackPanel);
	}

	private void RefreshPrompts()
	{
		_promptGrid.Children.Clear();
		foreach (PromptEntry item in Prompts.All(_s))
		{
			bool flag = item.Id == _s.ActivePromptId;
			Button button = new Button
			{
				Content = Prompts.DisplayTitle(item),
				MinWidth = 90.0,
				Margin = new Thickness(0.0, 0.0, 8.0, 8.0),
				FontWeight = (flag ? FontWeights.Bold : FontWeights.Normal),
				BorderBrush = (flag ? SystemColors.HighlightBrush : SystemColors.ControlDarkBrush),
				BorderThickness = new Thickness((!flag) ? 1 : 2),
				ToolTip = Loc.T("Click: use as default. Double-click: view/edit.")
			};
			PromptEntry pp = item;
			button.Click += delegate
			{
				_s.ActivePromptId = pp.Id;
				Save();
				RefreshPrompts();
			};
			button.MouseDoubleClick += delegate
			{
				BeginEdit(pp, isNew: false);
			};
			_promptGrid.Children.Add(button);
		}
	}

	private void BeginEdit(PromptEntry p, bool isNew)
	{
		_editing = p;
		_editingIsNew = isNew;
		bool flag = !isNew && Prompts.IsBuiltIn(p.Id);
		_pTitle.Text = (isNew ? p.Title : Prompts.DisplayTitle(p));
		_pText.Text = p.Text;
		_pSys.IsChecked = p.UseSystemInstructions;
		TextBox pTitle = _pTitle;
		bool isReadOnly = (_pText.IsReadOnly = flag);
		pTitle.IsReadOnly = isReadOnly;
		CheckBox pSys = _pSys;
		isReadOnly = (_pSave.IsEnabled = !flag);
		pSys.IsEnabled = isReadOnly;
		_pDelete.IsEnabled = !flag && !isNew;
		_pDuplicate.Visibility = (isNew ? Visibility.Collapsed : Visibility.Visible);
		_editor.Visibility = Visibility.Visible;
	}

	private void SavePrompt()
	{
		if (_editing == null)
		{
			return;
		}
		string text = _pTitle.Text.Trim();
		if (text.Length == 0)
		{
			MessageBox.Show(Loc.T("Please enter a title."));
			return;
		}
		if (_editingIsNew)
		{
			PromptEntry promptEntry = new PromptEntry
			{
				Title = text,
				Text = _pText.Text,
				UseSystemInstructions = _pSys.IsChecked.GetValueOrDefault()
			};
			_s.CustomPrompts.Add(promptEntry);
			_editing = promptEntry;
			_editingIsNew = false;
			_pDelete.IsEnabled = true;
			_pDuplicate.Visibility = Visibility.Visible;
		}
		else
		{
			PromptEntry promptEntry2 = _s.CustomPrompts.FirstOrDefault((PromptEntry x) => x.Id == _editing.Id);
			if (promptEntry2 == null)
			{
				return;
			}
			promptEntry2.Title = text;
			promptEntry2.Text = _pText.Text;
			promptEntry2.UseSystemInstructions = _pSys.IsChecked.GetValueOrDefault();
		}
		Save();
		RefreshPrompts();
	}

	private void DeletePrompt()
	{
		if (_editing == null || _editingIsNew)
		{
			return;
		}
		if (_s.CustomPrompts.RemoveAll((PromptEntry x) => x.Id == _editing.Id) > 0)
		{
			if (_s.ActivePromptId == _editing.Id)
			{
				_s.ActivePromptId = Prompts.DefaultId;
			}
			Save();
		}
		_editor.Visibility = Visibility.Collapsed;
		_editing = null;
		RefreshPrompts();
	}

	private void BuildFillers()
	{
		_root.Children.Add(Heading(Loc.T("Filler words")));
		_root.Children.Add(Hint(Loc.T("Words removed from the transcript when filler removal is on (e.g. \"um\", \"uh\").")));
		_fillers = new WrapPanel();
		_root.Children.Add(_fillers);
		TextBox box = new TextBox
		{
			Width = 160.0,
			Margin = new Thickness(0.0, 6.0, 8.0, 0.0)
		};
		Button button = Btn(Loc.T("Add"), delegate
		{
			if (FillerWordManager.Add(box.Text))
			{
				box.Clear();
			}
			RefreshFillers();
		});
		button.Margin = new Thickness(0.0, 6.0, 8.0, 0.0);
		box.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				if (FillerWordManager.Add(box.Text))
				{
					box.Clear();
				}
				RefreshFillers();
			}
		};
		Button button2 = Btn(Loc.T("Reset to defaults"), delegate
		{
			FillerWordManager.ResetToDefaults();
			RefreshFillers();
		});
		button2.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(box);
		stackPanel.Children.Add(button);
		stackPanel.Children.Add(button2);
		_root.Children.Add(stackPanel);
		_root.Children.Add(new Border
		{
			Height = 30.0
		});
	}

	private void RefreshFillers()
	{
		_fillers.Children.Clear();
		foreach (string item in FillerWordManager.Words.ToList())
		{
			string word = item;
			Button button = new Button
			{
				Content = word + "  ✕",
				Margin = new Thickness(0.0, 0.0, 6.0, 6.0),
				Padding = new Thickness(8.0, 2.0, 8.0, 2.0)
			};
			button.Click += delegate
			{
				FillerWordManager.RemoveWord(word);
				RefreshFillers();
			};
			_fillers.Children.Add(button);
		}
	}
}
