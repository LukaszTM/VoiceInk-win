using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using Microsoft.Win32;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

public class HistoryPage : UserControl
{
	private readonly HistoryStore _store = App.Instance.History;

	private readonly ICollectionView _view;

	private readonly TextBox _search = new TextBox
	{
		Padding = new Thickness(4.0),
		Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
	};

	private readonly ListBox _list = new ListBox
	{
		SelectionMode = SelectionMode.Extended,
		HorizontalContentAlignment = HorizontalAlignment.Stretch
	};

	private readonly TextBlock _count = UiKit.Muted("");

	private readonly StackPanel _detail = new StackPanel();

	private readonly TextBlock _meta = UiKit.Muted("");

	private readonly TextBox _final = new TextBox
	{
		TextWrapping = TextWrapping.Wrap,
		AcceptsReturn = true,
		IsReadOnly = true,
		MinHeight = 90.0,
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		Padding = new Thickness(6.0)
	};

	private readonly TextBox _raw = new TextBox
	{
		TextWrapping = TextWrapping.Wrap,
		AcceptsReturn = true,
		IsReadOnly = true,
		MinHeight = 70.0,
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		Padding = new Thickness(6.0)
	};

	private readonly TextBlock _busy = UiKit.Muted("");

	private readonly HistoryAudioPlayer _player = new HistoryAudioPlayer();

	private readonly Button _retranscribe;

	private readonly Button _reenhance;

	private CancellationTokenSource? _cts;

	private HistoryEntry? Current
	{
		get
		{
			if (_list.SelectedItems.Count != 1)
			{
				return _list.SelectedItem as HistoryEntry;
			}
			return _list.SelectedItem as HistoryEntry;
		}
	}

	public HistoryPage()
	{
		_view = CollectionViewSource.GetDefaultView(_store.Items);
		_view.Filter = (object o) => o is HistoryEntry e && Matches(e);
		_list.ItemsSource = _view;
		_list.ItemTemplate = (DataTemplate)XamlReader.Parse("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><StackPanel Margin='2,4'><TextBlock Text='{Binding Preview}' TextTrimming='CharacterEllipsis' TextWrapping='Wrap' MaxHeight='38'/><TextBlock FontSize='11' Opacity='0.6'><Run Text='{Binding TimeText, Mode=OneWay}'/><Run Text='  ·  '/><Run Text='{Binding WordsLabel, Mode=OneTime}'/></TextBlock></StackPanel></DataTemplate>");
		_list.SelectionChanged += delegate
		{
			ShowSelected();
		};
		_search.TextChanged += delegate
		{
			_view.Refresh();
			UpdateCount();
		};
		_retranscribe = UiKit.Btn("Transcribe again", delegate
		{
			RunAsync(Retranscribe);
		});
		_reenhance = UiKit.Btn("Re-enhance", delegate
		{
			RunAsync(ReEnhance);
		});
		Grid grid = new Grid
		{
			Margin = new Thickness(24.0, 20.0, 24.0, 16.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(340.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(16.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		Grid grid2 = new Grid
		{
			RowDefinitions = 
			{
				new RowDefinition
				{
					Height = GridLength.Auto
				},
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
			Children = { (UIElement)UiKit.Title("History") }
		};
		StackPanel element = UiKit.Stack(new TextBlock
		{
			Height = 6.0
		}, _search);
		Grid.SetRow(element, 1);
		grid2.Children.Add(element);
		Grid.SetRow(_list, 2);
		grid2.Children.Add(_list);
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		wrapPanel.Children.Add(UiKit.Btn("Export CSV", ExportCsv));
		wrapPanel.Children.Add(UiKit.Btn("Delete selected", DeleteSelected));
		wrapPanel.Children.Add(UiKit.Btn("Clear all", ClearAll));
		wrapPanel.Children.Add(UiKit.Btn("Cleanup...", ShowCleanup));
		StackPanel element2 = UiKit.Stack(_count, wrapPanel);
		Grid.SetRow(element2, 3);
		grid2.Children.Add(element2);
		grid.Children.Add(grid2);
		_detail.Children.Add(_meta);
		_detail.Children.Add(new TextBlock
		{
			Height = 8.0
		});
		_detail.Children.Add(UiKit.Heading("Final text"));
		_detail.Children.Add(_final);
		_detail.Children.Add(UiKit.Row(UiKit.Btn("Copy", delegate
		{
			UiKit.Copy(_final.Text);
		}, primary: true), UiKit.Btn("Delete", DeleteSelected)));
		_detail.Children.Add(UiKit.Heading("Original transcript"));
		_detail.Children.Add(_raw);
		_detail.Children.Add(UiKit.Row(UiKit.Btn("Copy original", delegate
		{
			UiKit.Copy(_raw.Text);
		}), _retranscribe, _reenhance));
		_detail.Children.Add(_busy);
		_detail.Children.Add(new TextBlock
		{
			Height = 8.0
		});
		_detail.Children.Add(UiKit.Heading("Recording"));
		_detail.Children.Add(_player.Root);
		ScrollViewer element3 = UiKit.Scroll(_detail);
		Grid.SetColumn(element3, 2);
		grid.Children.Add(element3);
		base.Content = grid;
		Action changed = delegate
		{
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				_view.Refresh();
				UpdateCount();
			});
		};
		_store.Changed += changed;
		base.Unloaded += delegate
		{
			_store.Changed -= changed;
			_player.Stop();
		};
		UpdateCount();
		ShowSelected();
	}

	private bool Matches(HistoryEntry e)
	{
		string text = _search.Text.Trim();
		if (text.Length == 0)
		{
			return true;
		}
		if (!e.Text.Contains(text, StringComparison.CurrentCultureIgnoreCase) && !e.Raw.Contains(text, StringComparison.CurrentCultureIgnoreCase) && !e.ModelId.Contains(text, StringComparison.CurrentCultureIgnoreCase))
		{
			return e.ModeName.Contains(text, StringComparison.CurrentCultureIgnoreCase);
		}
		return true;
	}

	private void UpdateCount()
	{
		_count.Text = Loc.F("{0} of {1} recordings  ·  words: {2:N0}", _view.Cast<object>().Count(), _store.Items.Count, _store.TotalWords);
	}

	private void ShowSelected()
	{
		HistoryEntry current = Current;
		_player.Stop();
		_detail.IsEnabled = current != null;
		if (current == null)
		{
			_meta.Text = Loc.T("Select a recording to see details.");
			_final.Text = "";
			_raw.Text = "";
			_player.Load(null);
			return;
		}
		TextBlock meta = _meta;
		string text = Loc.F("{0:f}  ·  audio: {1:0.0}s  ·  words: {2}  ·  model: {3}  ·  mode: {4}  ·  language: {5}", current.Time, current.Seconds, current.Words, Fallback(current.ModelId), Fallback(current.ModeName), Fallback(current.Language));
		string obj = (current.Enhanced ? ("  ·  " + Loc.T("AI enhanced")) : "");
		object obj2;
		if (!current.Source.StartsWith("import:"))
		{
			obj2 = "";
		}
		else
		{
			string source = current.Source;
			obj2 = "  ·  " + source.Substring(7, source.Length - 7);
		}
		meta.Text = text + obj + (string?)obj2;
		_final.Text = current.Text;
		_raw.Text = current.Raw;
		_player.Load(current.HasAudio ? current.AudioPath : null);
		_retranscribe.IsEnabled = current.HasAudio;
		_reenhance.IsEnabled = !string.IsNullOrWhiteSpace(current.Raw);
		_busy.Text = "";
	}

	private static string Fallback(string s)
	{
		if (!string.IsNullOrEmpty(s))
		{
			return s;
		}
		return "-";
	}

	private async Task RunAsync(Func<HistoryEntry, CancellationToken, Task> job)
	{
		HistoryEntry current = Current;
		if (current == null)
		{
			return;
		}
		_cts?.Cancel();
		CancellationTokenSource cancellationTokenSource = (_cts = new CancellationTokenSource());
		try
		{
			await job(current, cancellationTokenSource.Token);
		}
		catch (OperationCanceledException)
		{
			_busy.Text = Loc.T("Cancelled.");
		}
		catch (Exception ex2)
		{
			_busy.Text = "";
			UiKit.Error(ex2.Message);
		}
	}

	private async Task Retranscribe(HistoryEntry e, CancellationToken ct)
	{
		float[] array = HistoryStore.LoadSamples(e);
		if (array == null)
		{
			UiKit.Info(Loc.T("The recording is no longer available."));
			return;
		}
		AppSettings settings = App.Instance.Settings;
		ResolvedConfig cfg = new ResolvedConfig
		{
			ModelId = settings.ModelName,
			Language = (string.IsNullOrEmpty(e.Language) ? settings.Language : e.Language),
			ModeName = e.ModeName
		};
		_busy.Text = Loc.F("Transcribing with {0}...", cfg.ModelId);
		Stopwatch sw = Stopwatch.StartNew();
		string text = await TranscriptionService.TranscribeAsync(array, cfg, DictionaryService.Vocabulary, ct);
		string text2 = DictionaryService.Apply(text);
		if (string.IsNullOrWhiteSpace(text2))
		{
			_busy.Text = Loc.T("No speech detected.");
			return;
		}
		e.Raw = text;
		e.Text = text2;
		e.Enhanced = false;
		e.ModelId = cfg.ModelId;
		e.TranscriptionSeconds = sw.Elapsed.TotalSeconds;
		_store.Update(e);
		_busy.Text = Loc.T("Done.");
		ShowSelected();
	}

	private async Task ReEnhance(HistoryEntry e, CancellationToken ct)
	{
		AppSettings settings = App.Instance.Settings;
		ResolvedConfig cfg = new ResolvedConfig
		{
			ModelId = e.ModelId,
			Language = e.Language,
			EnhanceEnabled = true,
			PromptId = settings.ActivePromptId,
			AiModel = settings.ApiModel,
			ModeName = e.ModeName
		};
		_busy.Text = Loc.T("Enhancing...");
		DateTime t0 = DateTime.Now;
		string text = await EnhancementService.EnhanceAsync(DictionaryService.Apply(e.Raw), cfg, new DictationContext(), ct);
		if (string.IsNullOrWhiteSpace(text))
		{
			_busy.Text = Loc.T("The AI returned no text.");
			return;
		}
		e.Text = text.Trim();
		e.Enhanced = true;
		e.EnhancementModel = cfg.AiModel;
		e.EnhancementSeconds = (DateTime.Now - t0).TotalSeconds;
		_store.Update(e);
		_busy.Text = Loc.T("Done.");
		ShowSelected();
	}

	private void DeleteSelected()
	{
		List<HistoryEntry> list = _list.SelectedItems.Cast<HistoryEntry>().ToList();
		if (list.Count != 0 && UiKit.Confirm(Loc.F("Delete {0} recording(s) and their audio?", list.Count)))
		{
			_player.Stop();
			_store.RemoveMany(list);
		}
	}

	private void ClearAll()
	{
		if (_store.Items.Count != 0 && UiKit.Confirm("Delete the entire history, including saved audio?"))
		{
			_player.Stop();
			_store.Clear();
		}
	}

	private void ExportCsv()
	{
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = Loc.T("CSV") + " (*.csv)|*.csv",
			FileName = "VoiceScr-transcription.csv"
		};
		if (saveFileDialog.ShowDialog().GetValueOrDefault())
		{
			List<HistoryEntry> list = _view.Cast<HistoryEntry>().ToList();
			HistoryStore.ExportCsv(saveFileDialog.FileName, list);
			UiKit.Info(Loc.F("Exported {0} recording(s).", list.Count));
		}
	}

	private void ShowCleanup()
	{
		DataSettings ds = DataSettings.Current;
		Window w = new Window
		{
			Title = Loc.T("History cleanup"),
			Width = 440.0,
			Height = 330.0,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = Window.GetWindow(this),
			ResizeMode = ResizeMode.NoResize
		};
		ThemeService.Style(w);
		CheckBox save = new CheckBox
		{
			Content = Loc.T("Save audio of each recording"),
			IsChecked = ds.SaveAudio,
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		};
		TextBox tDays = new TextBox
		{
			Text = ds.TranscriptRetentionDays.ToString(),
			Width = 60.0,
			Padding = new Thickness(3.0)
		};
		TextBox aDays = new TextBox
		{
			Text = ds.AudioRetentionDays.ToString(),
			Width = 60.0,
			Padding = new Thickness(3.0)
		};
		TextBox max = new TextBox
		{
			Text = ds.MaxHistoryEntries.ToString(),
			Width = 60.0,
			Padding = new Thickness(3.0)
		};
		TextBlock element = UiKit.Muted(Loc.F("Audio on disk: {0:0.0} MB. Use 0 to keep forever.", (double)_store.AudioBytes() / 1048576.0));
		Button button = UiKit.Btn("Save and clean up now", delegate
		{
			ds.SaveAudio = save.IsChecked.GetValueOrDefault();
			ds.TranscriptRetentionDays = Math.Max(0, int.TryParse(tDays.Text, out var result) ? result : 0);
			ds.AudioRetentionDays = Math.Max(0, int.TryParse(aDays.Text, out var result2) ? result2 : 0);
			ds.MaxHistoryEntries = Math.Max(50, int.TryParse(max.Text, out var result3) ? result3 : 5000);
			DataSettings.Save();
			int num = _store.Sweep();
			w.Close();
			UiKit.Info((num > 0) ? Loc.F("Removed {0} old recording(s).", num) : Loc.T("Settings saved."));
		}, primary: true);
		w.Content = new StackPanel
		{
			Margin = new Thickness(16.0),
			Children = 
			{
				(UIElement)save,
				(UIElement)UiKit.Row(UiKit.Text("Delete transcripts older than (days): "), tDays),
				(UIElement)UiKit.Row(UiKit.Text("Delete audio older than (days): "), aDays),
				(UIElement)UiKit.Row(UiKit.Text("Maximum recordings kept: "), max),
				(UIElement)element,
				(UIElement)new TextBlock
				{
					Height = 10.0
				},
				(UIElement)UiKit.Row(button, UiKit.Btn("Cancel", w.Close))
			}
		};
		w.ShowDialog();
	}
}
