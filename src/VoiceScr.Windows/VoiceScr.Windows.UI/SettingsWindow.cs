using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI;

public class SettingsWindow : Window, IComponentConnector
{
	private static readonly Dictionary<string, string> Languages = new Dictionary<string, string>
	{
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

	private static readonly (string Name, string Url, string Model)[] Presets = new(string, string, string)[6]
	{
		("OpenAI", "https://api.openai.com/v1", "gpt-4o-mini"),
		("Groq", "https://api.groq.com/openai/v1", "llama-3.3-70b-versatile"),
		("OpenRouter", "https://openrouter.ai/api/v1", "openai/gpt-4o-mini"),
		("Ollama (local)", "http://localhost:11434/v1", "llama3.2"),
		("LM Studio (local)", "http://localhost:1234/v1", "local-model"),
		("Custom", "", "")
	};

	private readonly AppSettings _s = App.Instance.Settings;

	private bool _loading = true;

	private readonly Dictionary<string, (Button Btn, ProgressBar Bar)> _rows = new Dictionary<string, (Button, ProgressBar)>();

	internal TextBlock HotkeyText;

	internal Button ChangeHotkeyBtn;

	internal ComboBox ModeBox;

	internal ComboBox LanguageBox;

	internal CheckBox FillersCheck;

	internal CheckBox RestoreClipCheck;

	internal CheckBox SoundCheck;

	internal TextBlock StatsText;

	internal ItemsControl ModelsList;

	internal TextBox VocabBox;

	internal TextBox ReplaceBox;

	internal CheckBox EnhanceCheck;

	internal ComboBox PresetBox;

	internal TextBox UrlBox;

	internal TextBox ApiModelBox;

	internal PasswordBox KeyBox;

	internal ComboBox PromptBox;

	internal TextBox PromptTitleBox;

	internal TextBox PromptTextBox;

	internal Button DeletePromptBtn;

	internal TextBlock TestResult;

	internal ListView HistoryList;

	private bool _contentLoaded;

	public SettingsWindow()
	{
		InitializeComponent();
		TranslateTree(this);
		if (HistoryList.View is GridView gridView)
		{
			foreach (GridViewColumn column in gridView.Columns)
			{
				if (column.Header is string english)
				{
					column.Header = Loc.T(english);
				}
			}
		}
		LanguageBox.ItemsSource = Languages.ToDictionary<KeyValuePair<string, string>, string, string>((KeyValuePair<string, string> k) => k.Key, (KeyValuePair<string, string> v) => Loc.T(v.Value));
		PresetBox.ItemsSource = Presets.Select(((string Name, string Url, string Model) p) => p.Name).ToList();
		Load();
		BuildModelRows();
		HistoryList.ItemsSource = App.Instance.History.Items;
		base.Closing += delegate
		{
			Collect();
		};
		_loading = false;
	}

	private static void TranslateTree(DependencyObject o)
	{
		ContentControl contentControl;
		if (!(o is TabItem tabItem))
		{
			if (!(o is TextBlock textBlock))
			{
				contentControl = o as ContentControl;
				if (contentControl != null)
				{
					goto IL_006d;
				}
			}
			else if (!string.IsNullOrEmpty(textBlock.Text))
			{
				textBlock.Text = Loc.T(textBlock.Text);
			}
		}
		else
		{
			if (!(tabItem.Header is string english))
			{
				contentControl = (ContentControl)o;
				goto IL_006d;
			}
			tabItem.Header = Loc.T(english);
		}
		goto IL_008b;
		IL_008b:
		foreach (object child in LogicalTreeHelper.GetChildren(o))
		{
			if (child is DependencyObject o2)
			{
				TranslateTree(o2);
			}
		}
		return;
		IL_006d:
		if (contentControl.Content is string english2)
		{
			contentControl.Content = Loc.T(english2);
		}
		goto IL_008b;
	}

	private void Load()
	{
		UpdateHotkeyText();
		ModeBox.SelectedIndex = ((!_s.HotkeyHold) ? 1 : 0);
		LanguageBox.SelectedValue = _s.Language;
		FillersCheck.IsChecked = _s.RemoveFillers;
		RestoreClipCheck.IsChecked = _s.RestoreClipboard;
		SoundCheck.IsChecked = _s.SoundFeedback;
		StatsText.Text = Loc.F("Dictated so far: {0} words in {1} recordings.", App.Instance.History.TotalWords, App.Instance.History.Items.Count);
		VocabBox.Text = string.Join("\r\n", _s.Vocabulary);
		ReplaceBox.Text = string.Join("\r\n", _s.Replacements.Select((Replacement r) => r.Original + " => " + r.Replacement_));
		EnhanceCheck.IsChecked = _s.EnhanceEnabled;
		UrlBox.Text = _s.ApiBaseUrl;
		ApiModelBox.Text = _s.ApiModel;
		KeyBox.Password = _s.ApiKey;
		int num = Array.FindIndex(Presets, ((string Name, string Url, string Model) p) => p.Url == _s.ApiBaseUrl);
		PresetBox.SelectedIndex = ((num >= 0) ? num : (Presets.Length - 1));
		RefreshPrompts(_s.ActivePromptId);
	}

	private void Collect()
	{
		_s.HotkeyHold = ModeBox.SelectedIndex == 0;
		_s.Language = (LanguageBox.SelectedValue as string) ?? "auto";
		_s.RemoveFillers = FillersCheck.IsChecked.GetValueOrDefault();
		_s.RestoreClipboard = RestoreClipCheck.IsChecked.GetValueOrDefault();
		_s.SoundFeedback = SoundCheck.IsChecked.GetValueOrDefault();
		_s.Vocabulary = (from l in VocabBox.Text.Split('\n')
			select l.Trim() into l
			where l.Length > 0
			select l).ToList();
		_s.Replacements = (from l in ReplaceBox.Text.Split('\n')
			select l.Trim() into l
			select l.Split("=>", 2) into p
			where p.Length == 2 && p[0].Trim().Length > 0
			select new Replacement
			{
				Original = p[0].Trim(),
				Replacement_ = p[1].Trim()
			}).ToList();
		_s.EnhanceEnabled = EnhanceCheck.IsChecked.GetValueOrDefault();
		_s.ApiBaseUrl = UrlBox.Text.Trim();
		_s.ApiModel = ApiModelBox.Text.Trim();
		_s.ApiKey = KeyBox.Password;
		object selectedItem = PromptBox.SelectedItem;
		PromptEntry p2 = selectedItem as PromptEntry;
		if (p2 != null)
		{
			_s.ActivePromptId = p2.Id;
			PromptEntry promptEntry = _s.CustomPrompts.FirstOrDefault((PromptEntry c) => c.Id == p2.Id);
			if (promptEntry != null)
			{
				promptEntry.Title = PromptTitleBox.Text.Trim();
				promptEntry.Text = PromptTextBox.Text;
			}
		}
		App.Instance.ApplyHotkeySettings();
		_s.Save();
	}

	private void UpdateHotkeyText()
	{
		HotkeyText.Text = HotkeyService.KeyName(_s.HotkeyVk);
	}

	private void ChangeHotkey_Click(object sender, RoutedEventArgs e)
	{
		ChangeHotkeyBtn.IsEnabled = false;
		HotkeyText.Text = Loc.T("Press a key...");
		App.Instance.Hotkey.CaptureNextKey(delegate(int vk)
		{
			base.Dispatcher.Invoke(delegate
			{
				_s.HotkeyVk = vk;
				UpdateHotkeyText();
				ChangeHotkeyBtn.IsEnabled = true;
				Collect();
			});
		});
	}

	private void BuildModelRows()
	{
		ModelsList.Items.Clear();
		_rows.Clear();
		WhisperModelInfo[] models = ModelManager.Models;
		foreach (WhisperModelInfo whisperModelInfo in models)
		{
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			StackPanel stackPanel = new StackPanel();
			stackPanel.Children.Add(new TextBlock
			{
				Text = whisperModelInfo.Display + "  (" + whisperModelInfo.Size + ")",
				FontWeight = ((whisperModelInfo.Name == _s.ModelName) ? FontWeights.Bold : FontWeights.SemiBold)
			});
			stackPanel.Children.Add(new TextBlock
			{
				Text = whisperModelInfo.Description,
				Foreground = Brushes.Gray
			});
			ProgressBar bar = new ProgressBar
			{
				Height = 4.0,
				Maximum = 1.0,
				Visibility = Visibility.Collapsed,
				Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
			};
			stackPanel.Children.Add(bar);
			grid.Children.Add(stackPanel);
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center
			};
			WhisperModelInfo model = whisperModelInfo;
			if (ModelManager.IsDownloaded(whisperModelInfo.Name))
			{
				Button button = new Button
				{
					Content = ((whisperModelInfo.Name == _s.ModelName) ? Loc.T("In use") : Loc.T("Use")),
					IsEnabled = (whisperModelInfo.Name != _s.ModelName)
				};
				button.Click += delegate
				{
					_s.ModelName = model.Name;
					_s.Save();
					BuildModelRows();
				};
				Button button2 = new Button
				{
					Content = Loc.T("Delete")
				};
				button2.Click += delegate
				{
					ModelManager.Delete(model.Name);
					BuildModelRows();
				};
				stackPanel2.Children.Add(button);
				stackPanel2.Children.Add(button2);
			}
			else
			{
				Button dl = new Button
				{
					Content = Loc.T("Download")
				};
				dl.Click += async delegate
				{
					await DownloadAsync(model.Name, dl, bar);
				};
				stackPanel2.Children.Add(dl);
			}
			Grid.SetColumn(stackPanel2, 1);
			grid.Children.Add(stackPanel2);
			ModelsList.Items.Add(new Border
			{
				BorderBrush = Brushes.LightGray,
				BorderThickness = new Thickness(0.0, 0.0, 0.0, 1.0),
				Padding = new Thickness(0.0, 0.0, 0.0, 6.0),
				Child = grid
			});
		}
	}

	private async Task DownloadAsync(string name, Button btn, ProgressBar bar)
	{
		ProgressBar bar2 = bar;
		btn.IsEnabled = false;
		bar2.Visibility = Visibility.Visible;
		try
		{
			await ModelManager.DownloadAsync(name, new Progress<double>(delegate(double p)
			{
				bar2.Value = p;
			}));
			if (!ModelManager.IsDownloaded(_s.ModelName))
			{
				_s.ModelName = name;
			}
			_s.Save();
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, ex.Message, Loc.T("Download failed"), MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
		BuildModelRows();
	}

	private void RefreshPrompts(Guid select)
	{
		List<PromptEntry> list = Prompts.All(_s).ToList();
		PromptBox.ItemsSource = list;
		PromptBox.SelectedItem = list.FirstOrDefault((PromptEntry p) => p.Id == select) ?? list[0];
	}

	private void Preset_Changed(object sender, SelectionChangedEventArgs e)
	{
		if (!_loading && PresetBox.SelectedIndex >= 0)
		{
			(string, string, string) tuple = Presets[PresetBox.SelectedIndex];
			if (!(tuple.Item1 == "Custom"))
			{
				UrlBox.Text = tuple.Item2;
				ApiModelBox.Text = tuple.Item3;
			}
		}
	}

	private void Prompt_Changed(object sender, SelectionChangedEventArgs e)
	{
		object selectedItem = PromptBox.SelectedItem;
		PromptEntry p = selectedItem as PromptEntry;
		if (p != null)
		{
			bool flag = Prompts.BuiltIn.Any((PromptEntry b) => b.Id == p.Id);
			PromptTitleBox.Text = p.Title;
			PromptTextBox.Text = p.Text;
			TextBox promptTitleBox = PromptTitleBox;
			bool isReadOnly = (PromptTextBox.IsReadOnly = flag);
			promptTitleBox.IsReadOnly = isReadOnly;
			DeletePromptBtn.IsEnabled = !flag;
		}
	}

	private void NewPrompt_Click(object sender, RoutedEventArgs e)
	{
		string title = PromptTitleBox.Text.Trim();
		if (title.Length == 0 || Prompts.BuiltIn.Any((PromptEntry b) => b.Title == title))
		{
			title = Loc.T("Custom prompt ") + (_s.CustomPrompts.Count + 1);
		}
		PromptEntry promptEntry = new PromptEntry
		{
			Title = title,
			Text = PromptTextBox.Text
		};
		_s.CustomPrompts.Add(promptEntry);
		RefreshPrompts(promptEntry.Id);
	}

	private void DeletePrompt_Click(object sender, RoutedEventArgs e)
	{
		if (PromptBox.SelectedItem is PromptEntry item && _s.CustomPrompts.Remove(item))
		{
			RefreshPrompts(Prompts.DefaultId);
		}
	}

	private async void Test_Click(object sender, RoutedEventArgs e)
	{
		Collect();
		TestResult.Text = Loc.T("Testing...");
		try
		{
			string text = await Enhancer.EnhanceAsync("hello world this is a test of voice ink um enhancement", _s);
			TestResult.Text = Loc.T("OK: ") + text;
		}
		catch (Exception ex)
		{
			TestResult.Text = ex.Message;
		}
	}

	private void CopyHistory_Click(object sender, RoutedEventArgs e)
	{
		if (HistoryList.SelectedItem is HistoryEntry historyEntry)
		{
			Clipboard.SetText(historyEntry.Text);
		}
	}

	private void ClearHistory_Click(object sender, RoutedEventArgs e)
	{
		if (MessageBox.Show(this, Loc.T("Delete all history?"), "VoiceScr", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
		{
			App.Instance.History.Clear();
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.13.0")]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("/VoiceScr;component/ui/settingswindow.xaml", UriKind.Relative);
			Application.LoadComponent(this, resourceLocator);
		}
	}

	[DebuggerNonUserCode]
	[GeneratedCode("PresentationBuildTasks", "9.0.13.0")]
	[EditorBrowsable(EditorBrowsableState.Never)]
	void IComponentConnector.Connect(int connectionId, object target)
	{
		switch (connectionId)
		{
		case 1:
			HotkeyText = (TextBlock)target;
			break;
		case 2:
			ChangeHotkeyBtn = (Button)target;
			ChangeHotkeyBtn.Click += ChangeHotkey_Click;
			break;
		case 3:
			ModeBox = (ComboBox)target;
			break;
		case 4:
			LanguageBox = (ComboBox)target;
			break;
		case 5:
			FillersCheck = (CheckBox)target;
			break;
		case 6:
			RestoreClipCheck = (CheckBox)target;
			break;
		case 7:
			SoundCheck = (CheckBox)target;
			break;
		case 8:
			StatsText = (TextBlock)target;
			break;
		case 9:
			ModelsList = (ItemsControl)target;
			break;
		case 10:
			VocabBox = (TextBox)target;
			break;
		case 11:
			ReplaceBox = (TextBox)target;
			break;
		case 12:
			EnhanceCheck = (CheckBox)target;
			break;
		case 13:
			PresetBox = (ComboBox)target;
			PresetBox.SelectionChanged += Preset_Changed;
			break;
		case 14:
			UrlBox = (TextBox)target;
			break;
		case 15:
			ApiModelBox = (TextBox)target;
			break;
		case 16:
			KeyBox = (PasswordBox)target;
			break;
		case 17:
			PromptBox = (ComboBox)target;
			PromptBox.SelectionChanged += Prompt_Changed;
			break;
		case 18:
			PromptTitleBox = (TextBox)target;
			break;
		case 19:
			PromptTextBox = (TextBox)target;
			break;
		case 20:
			((Button)target).Click += NewPrompt_Click;
			break;
		case 21:
			DeletePromptBtn = (Button)target;
			DeletePromptBtn.Click += DeletePrompt_Click;
			break;
		case 22:
			((Button)target).Click += Test_Click;
			break;
		case 23:
			TestResult = (TextBlock)target;
			break;
		case 24:
			((Button)target).Click += CopyHistory_Click;
			break;
		case 25:
			((Button)target).Click += ClearHistory_Click;
			break;
		case 26:
			HistoryList = (ListView)target;
			break;
		default:
			_contentLoaded = true;
			break;
		}
	}
}
