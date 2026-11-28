using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public class DictionaryPage : UserControl
{
	private readonly TabControl _tabs = new TabControl();

	private readonly WrapPanel _wordsPanel = new WrapPanel();

	private readonly StackPanel _rulesPanel = new StackPanel();

	private readonly WrapPanel _fillerPanel = new WrapPanel();

	private readonly StackPanel _suggestPanel = new StackPanel();

	private readonly TabItem _suggestTab = new TabItem();

	private readonly TextBox _wordBox = new TextBox
	{
		Width = 260.0,
		Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
		Padding = new Thickness(4.0)
	};

	private readonly TextBox _origBox = new TextBox
	{
		Width = 220.0,
		Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
		Padding = new Thickness(4.0),
		ToolTip = Loc.T("Words to replace; separate variants with commas")
	};

	private readonly TextBox _replBox = new TextBox
	{
		Width = 220.0,
		Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
		Padding = new Thickness(4.0)
	};

	private readonly TextBox _fillerBox = new TextBox
	{
		Width = 200.0,
		Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
		Padding = new Thickness(4.0)
	};

	private readonly ComboBox _wordSort = new ComboBox
	{
		Width = 150.0,
		Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
	};

	private readonly ComboBox _ruleSort = new ComboBox
	{
		Width = 170.0,
		Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
	};

	private readonly TextBlock _status = UiKit.Muted("");

	public DictionaryPage()
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(24.0, 20.0, 24.0, 12.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition());
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		StackPanel element = UiKit.Stack(UiKit.Title("Dictionary"), UiKit.Muted("Teach VoiceInk your words. Vocabulary improves recognition; replacements rewrite what is heard; suggestions come from corrections you make after pasting."), UiKit.Row(UiKit.Btn("Import...", Import), UiKit.Btn("Export...", Export)));
		grid.Children.Add(element);
		_tabs.Items.Add(new TabItem
		{
			Header = Loc.T("Vocabulary"),
			Content = BuildVocabulary()
		});
		_tabs.Items.Add(new TabItem
		{
			Header = Loc.T("Replacements"),
			Content = BuildRules()
		});
		_tabs.Items.Add(new TabItem
		{
			Header = Loc.T("Filler words"),
			Content = BuildFillers()
		});
		_suggestTab.Content = BuildSuggestions();
		_tabs.Items.Add(_suggestTab);
		_tabs.Items.Add(new TabItem
		{
			Header = Loc.T("Options"),
			Content = BuildOptions()
		});
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 10.0, 0.0, 8.0)
		};
		ContentControl tabHost = new ContentControl();
		List<ToggleButton> toggles = new List<ToggleButton>();
		foreach (TabItem item2 in (IEnumerable)_tabs.Items)
		{
			ToggleButton tb = new ToggleButton
			{
				Padding = new Thickness(14.0, 6.0, 14.0, 6.0),
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
			};
			tb.SetBinding(ContentControl.ContentProperty, new Binding("Header")
			{
				Source = item2
			});
			TabItem item = item2;
			tb.Click += delegate
			{
				foreach (ToggleButton item3 in toggles)
				{
					item3.IsChecked = item3 == tb;
				}
				tabHost.Content = item.Content;
			};
			toggles.Add(tb);
			stackPanel.Children.Add(tb);
		}
		toggles[0].IsChecked = true;
		tabHost.Content = ((TabItem)_tabs.Items[0]).Content;
		DockPanel dockPanel = new DockPanel();
		DockPanel.SetDock(stackPanel, Dock.Top);
		dockPanel.Children.Add(stackPanel);
		dockPanel.Children.Add(tabHost);
		Grid.SetRow(dockPanel, 1);
		grid.Children.Add(dockPanel);
		Grid.SetRow(_status, 2);
		grid.Children.Add(_status);
		base.Content = grid;
		string[] array = new string[4] { "A to Z", "Z to A", "Newest", "Oldest" };
		foreach (string english in array)
		{
			_wordSort.Items.Add(Loc.T(english));
		}
		array = new string[6] { "Original A-Z", "Original Z-A", "Replacement A-Z", "Replacement Z-A", "Newest", "Oldest" };
		foreach (string english2 in array)
		{
			_ruleSort.Items.Add(Loc.T(english2));
		}
		_wordSort.SelectedIndex = (int)(Enum.TryParse<VocabularySortMode>(DataSettings.Current.VocabularySort, ignoreCase: true, out var result) ? result : VocabularySortMode.WordAsc);
		_ruleSort.SelectedIndex = (int)(Enum.TryParse<ReplacementSortMode>(DataSettings.Current.ReplacementSort, ignoreCase: true, out var result2) ? result2 : ReplacementSortMode.OriginalAsc);
		_wordSort.SelectionChanged += delegate
		{
			DataSettings.Current.VocabularySort = ((VocabularySortMode)Math.Max(0, _wordSort.SelectedIndex)).ToString();
			DataSettings.Save();
			RefreshWords();
		};
		_ruleSort.SelectionChanged += delegate
		{
			DataSettings.Current.ReplacementSort = ((ReplacementSortMode)Math.Max(0, _ruleSort.SelectedIndex)).ToString();
			DataSettings.Save();
			RefreshRules();
		};
		Action refresh = delegate
		{
			base.Dispatcher.Invoke(RefreshAll);
		};
		DictionaryService.Changed += refresh;
		AutoLearnService.ProposalsChanged += refresh;
		base.Unloaded += delegate
		{
			DictionaryService.Changed -= refresh;
			AutoLearnService.ProposalsChanged -= refresh;
		};
		RefreshAll();
	}

	private UIElement BuildVocabulary()
	{
		_wordBox.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				AddWord();
			}
		};
		StackPanel stackPanel = UiKit.Row(_wordBox, UiKit.Btn("Add word", AddWord, primary: true), _wordSort);
		Grid grid = new Grid();
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition());
		grid.Children.Add(UiKit.Stack(stackPanel, UiKit.Muted("Names, brands and jargon. Separate several words with commas. Add the exact spelling you want.")));
		ScrollViewer element = UiKit.Scroll(_wordsPanel);
		Grid.SetRow(element, 1);
		grid.Children.Add(element);
		grid.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
		return grid;
	}

	private UIElement BuildRules()
	{
		_replBox.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				AddRule();
			}
		};
		StackPanel stackPanel = UiKit.Row(_origBox, UiKit.Text("→", 16.0), new FrameworkElement
		{
			Width = 8.0
		}, _replBox, UiKit.Btn("Add rule", AddRule, primary: true), _ruleSort);
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition());
		grid.Children.Add(UiKit.Stack(stackPanel, UiKit.Muted("Matching ignores case and only replaces whole words. Use commas to give several spoken variants one replacement.")));
		ScrollViewer element = UiKit.Scroll(_rulesPanel);
		Grid.SetRow(element, 1);
		grid.Children.Add(element);
		return grid;
	}

	private UIElement BuildFillers()
	{
		_fillerBox.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Return)
			{
				AddFiller();
			}
		};
		CheckBox removeCheck = new CheckBox
		{
			Content = Loc.T("Remove filler words from transcripts"),
			IsChecked = App.Instance.Settings.RemoveFillers
		};
		removeCheck.Click += delegate
		{
			App.Instance.Settings.RemoveFillers = removeCheck.IsChecked.GetValueOrDefault();
			App.Instance.Settings.Save();
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition());
		grid.Children.Add(UiKit.Stack(removeCheck, UiKit.Row(_fillerBox, UiKit.Btn("Add filler", AddFiller, primary: true), UiKit.Btn("Reset to defaults", delegate
		{
			FillerWordManager.Reset();
			RefreshFillers();
		}))));
		ScrollViewer element = UiKit.Scroll(_fillerPanel);
		Grid.SetRow(element, 1);
		grid.Children.Add(element);
		return grid;
	}

	private UIElement BuildSuggestions()
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition());
		grid.Children.Add(UiKit.Stack(UiKit.Muted("After VoiceInk pastes text, it watches (briefly) for edits you make in the same field. Corrections you make appear here for review. Everything is analysed on this device."), UiKit.Row(UiKit.Btn("Clear all", delegate
		{
			AutoLearnService.Clear();
		}))));
		ScrollViewer element = UiKit.Scroll(_suggestPanel);
		Grid.SetRow(element, 1);
		grid.Children.Add(element);
		return grid;
	}

	private UIElement BuildOptions()
	{
		DataSettings ds = DataSettings.Current;
		return UiKit.Stack(Check("Phonetic vocabulary matching", ds.PhoneticMatching, delegate(bool v)
		{
			ds.PhoneticMatching = v;
		}, "Fix words that sound like (and are spelled close to) your vocabulary words."), Check("Format long text into paragraphs", ds.ParagraphFormatting, delegate(bool v)
		{
			ds.ParagraphFormatting = v;
		}), Check("Learn from my corrections (Auto Learn)", ds.AutoLearn, delegate(bool v)
		{
			ds.AutoLearn = v;
		}), new FrameworkElement
		{
			Height = 6.0
		}).Also(delegate(StackPanel p)
		{
			p.Margin = new Thickness(0.0, 12.0, 0.0, 0.0);
		});
		static CheckBox Check(string text, bool value, Action<bool> set, string? tip = null)
		{
			Action<bool> set2 = set;
			CheckBox c = new CheckBox
			{
				Content = Loc.T(text),
				IsChecked = value,
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
				ToolTip = ((tip == null) ? null : Loc.T(tip))
			};
			c.Click += delegate
			{
				set2(c.IsChecked.GetValueOrDefault());
				DataSettings.Save();
			};
			return c;
		}
	}

	private void AddWord()
	{
		int num = DictionaryService.AddWords(_wordBox.Text);
		_status.Text = ((num > 0) ? Loc.F("Added words: {0}.", num) : Loc.T("Nothing added (empty or already in the dictionary)."));
		if (num > 0)
		{
			_wordBox.Clear();
		}
	}

	private void AddRule()
	{
		string text = DictionaryService.AddRule(_origBox.Text, _replBox.Text);
		if (text != null)
		{
			_status.Text = Loc.T(text);
			return;
		}
		_origBox.Clear();
		_replBox.Clear();
		_status.Text = Loc.T("Rule added.");
	}

	private void AddFiller()
	{
		_status.Text = (FillerWordManager.Add(_fillerBox.Text) ? Loc.T("Filler word added.") : Loc.T("Empty or already present."));
		_fillerBox.Clear();
		RefreshFillers();
	}

	private void Export()
	{
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = Loc.T("VoiceInk dictionary") + " (*.json)|*.json",
			FileName = "VoiceInk-dictionary.json"
		};
		if (saveFileDialog.ShowDialog().GetValueOrDefault())
		{
			DictionaryService.Export(saveFileDialog.FileName);
			_status.Text = Loc.F("Exported to {0}", saveFileDialog.FileName);
		}
	}

	private void Import()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Filter = Loc.T("Dictionary files") + " (*.json;*.csv;*.txt)|*.json;*.csv;*.txt|" + Loc.T("All files") + "|*.*"
		};
		if (openFileDialog.ShowDialog().GetValueOrDefault())
		{
			ImportPreview importPreview = DictionaryService.ParseImport(openFileDialog.FileName);
			string msg = Loc.F("Import {0} new word(s) and {1} new replacement rule(s)?\n\nSkipped: {2} duplicate word(s), {3} duplicate rule(s), {4} invalid rule(s).", importPreview.Words.Count, importPreview.Rules.Count, importPreview.DuplicateWords, importPreview.DuplicateRules, importPreview.InvalidRules);
			if (importPreview.Words.Count + importPreview.Rules.Count == 0)
			{
				UiKit.Info(msg, "Import dictionary");
			}
			else if (UiKit.Confirm(msg))
			{
				var (num, num2) = DictionaryService.ApplyImport(importPreview);
				_status.Text = Loc.F("Imported {0} word(s) and {1} rule(s).", num, num2);
			}
		}
	}

	private void RefreshAll()
	{
		RefreshWords();
		RefreshRules();
		RefreshFillers();
		RefreshSuggestions();
	}

	private Border Pill(string text, Action remove, Action? edit = null)
	{
		Action remove2 = remove;
		Action edit2 = edit;
		TextBlock element = UiKit.Text(text, 13.0, null, muted: false, wrap: false);
		Button button = new Button
		{
			Content = "✕",
			Padding = new Thickness(4.0, 0.0, 4.0, 0.0),
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			BorderThickness = new Thickness(0.0),
			Background = Brushes.Transparent,
			ToolTip = Loc.T("Remove")
		};
		button.Click += delegate
		{
			remove2();
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(button);
		Border border = new Border
		{
			Child = stackPanel,
			BorderBrush = UiKit.Line,
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(12.0),
			Padding = new Thickness(10.0, 3.0, 4.0, 3.0),
			Margin = new Thickness(0.0, 0.0, 6.0, 6.0)
		};
		if (edit2 != null)
		{
			border.MouseLeftButtonUp += delegate
			{
				edit2();
			};
			border.Cursor = Cursors.Hand;
		}
		return border;
	}

	private void RefreshWords()
	{
		_wordsPanel.Children.Clear();
		VocabularySortMode m = (VocabularySortMode)Math.Max(0, _wordSort.SelectedIndex);
		foreach (VocabularyWord item in DictionaryService.SortWords(DictionaryService.Words, m).ToList())
		{
			Guid id = item.Id;
			_wordsPanel.Children.Add(Pill(item.Word, delegate
			{
				DictionaryService.RemoveWord(id);
			}));
		}
		if (_wordsPanel.Children.Count == 0)
		{
			_wordsPanel.Children.Add(UiKit.Muted("No vocabulary yet."));
		}
	}

	private void RefreshRules()
	{
		_rulesPanel.Children.Clear();
		ReplacementSortMode m = (ReplacementSortMode)Math.Max(0, _ruleSort.SelectedIndex);
		foreach (ReplacementRule item in DictionaryService.SortRules(DictionaryService.Rules, m).ToList())
		{
			Guid id = item.Id;
			ReplacementRule rule = item;
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 3.0, 0.0, 3.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			TextBlock element = UiKit.Text(item.Original);
			TextBlock element2 = UiKit.Text("  →  ", 14.0, null, muted: true);
			TextBlock element3 = UiKit.Text(item.Replacement, 13.0, FontWeights.SemiBold);
			Grid.SetColumn(element2, 1);
			Grid.SetColumn(element3, 2);
			StackPanel stackPanel = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			stackPanel.Children.Add(UiKit.Btn("Edit", delegate
			{
				EditRule(rule);
			}));
			stackPanel.Children.Add(UiKit.Btn("Delete", delegate
			{
				DictionaryService.RemoveRule(id);
			}));
			Grid.SetColumn(stackPanel, 3);
			grid.Children.Add(element);
			grid.Children.Add(element2);
			grid.Children.Add(element3);
			grid.Children.Add(stackPanel);
			_rulesPanel.Children.Add(grid);
		}
		if (_rulesPanel.Children.Count == 0)
		{
			_rulesPanel.Children.Add(UiKit.Muted("No replacement rules yet."));
		}
	}

	private void EditRule(ReplacementRule r)
	{
		ReplacementRule r2 = r;
		Window w = new Window
		{
			Title = Loc.T("Edit replacement"),
			Width = 420.0,
			Height = 210.0,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = Window.GetWindow(this),
			ResizeMode = ResizeMode.NoResize
		};
		ThemeService.Style(w);
		TextBox o = new TextBox
		{
			Text = r2.Original,
			Margin = new Thickness(0.0, 2.0, 0.0, 8.0),
			Padding = new Thickness(4.0)
		};
		TextBox i = new TextBox
		{
			Text = r2.Replacement,
			Margin = new Thickness(0.0, 2.0, 0.0, 8.0),
			Padding = new Thickness(4.0)
		};
		TextBlock err = UiKit.Text("", 13.0, null, muted: true);
		Button button = UiKit.Btn("Save", delegate
		{
			string text = DictionaryService.UpdateRule(r2.Id, o.Text, i.Text);
			if (text != null)
			{
				err.Text = Loc.T(text);
			}
			else
			{
				w.Close();
			}
		}, primary: true);
		w.Content = new StackPanel
		{
			Margin = new Thickness(16.0),
			Children = 
			{
				(UIElement)UiKit.Text("Original (variants separated by commas)"),
				(UIElement)o,
				(UIElement)UiKit.Text("Replacement"),
				(UIElement)i,
				(UIElement)err,
				(UIElement)UiKit.Row(button, UiKit.Btn("Cancel", w.Close))
			}
		};
		w.ShowDialog();
	}

	private void RefreshFillers()
	{
		_fillerPanel.Children.Clear();
		foreach (string item in FillerWordManager.Words.ToList())
		{
			string word = item;
			_fillerPanel.Children.Add(Pill(item, delegate
			{
				FillerWordManager.Remove(word);
				RefreshFillers();
			}));
		}
	}

	private void RefreshSuggestions()
	{
		_suggestPanel.Children.Clear();
		IReadOnlyList<AutoLearnProposal> proposals = AutoLearnService.Proposals;
		_suggestTab.Header = ((proposals.Count > 0) ? Loc.F("Suggestions ({0})", proposals.Count) : Loc.T("Suggestions"));
		foreach (AutoLearnProposal item in proposals.OrderByDescending((AutoLearnProposal x) => x.Date))
		{
			Guid id = item.Id;
			StackPanel stackPanel = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			stackPanel.Children.Add(UiKit.Text("\"" + item.Source + "\"", 14.0, null, muted: false, wrap: false));
			stackPanel.Children.Add(UiKit.Text("  →  ", 14.0, null, muted: true, wrap: false));
			stackPanel.Children.Add(UiKit.Text("\"" + item.Destination + "\"", 14.0, FontWeights.SemiBold, muted: false, wrap: false));
			StackPanel stackPanel2 = UiKit.Row(UiKit.Btn("Accept", delegate
			{
				string text = AutoLearnService.Accept(id);
				if (text != null)
				{
					_status.Text = Loc.T(text);
				}
			}, primary: true), UiKit.Btn("Dismiss", delegate
			{
				AutoLearnService.Dismiss(id);
			}));
			TextBlock textBlock = UiKit.Muted(item.Date.ToString("g") + ((item.App != null) ? ("  ·  " + item.App) : ""));
			_suggestPanel.Children.Add(UiKit.Card(UiKit.Stack(stackPanel, textBlock, stackPanel2)));
		}
		if (proposals.Count == 0)
		{
			_suggestPanel.Children.Add(UiKit.Muted("No suggestions yet. Correct a pasted word in an app and it may show up here."));
		}
	}
}
