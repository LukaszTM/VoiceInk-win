using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

public class AudioImportPage : UserControl
{
	private readonly ObservableCollection<AudioQueueItem> _queue = new ObservableCollection<AudioQueueItem>();

	private readonly ListBox _list = new ListBox
	{
		MinHeight = 160.0
	};

	private readonly TextBox _result = new TextBox
	{
		TextWrapping = TextWrapping.Wrap,
		AcceptsReturn = true,
		IsReadOnly = true,
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		MinHeight = 200.0,
		Padding = new Thickness(6.0)
	};

	private readonly CheckBox _enhance = new CheckBox
	{
		Content = Loc.T("Enhance with AI")
	};

	private readonly CheckBox _save = new CheckBox
	{
		Content = Loc.T("Save to history")
	};

	private readonly Button _start;

	private readonly Button _cancel;

	private readonly TextBlock _info = UiKit.Muted("");

	private CancellationTokenSource? _cts;

	private bool _running;

	public AudioImportPage()
	{
		DataSettings ds = DataSettings.Current;
		_enhance.IsChecked = ds.ImportEnhance;
		_save.IsChecked = ds.ImportSaveHistory;
		_enhance.Click += delegate
		{
			ds.ImportEnhance = _enhance.IsChecked.GetValueOrDefault();
			DataSettings.Save();
		};
		_save.Click += delegate
		{
			ds.ImportSaveHistory = _save.IsChecked.GetValueOrDefault();
			DataSettings.Save();
		};
		_list.ItemsSource = _queue;
		_list.HorizontalContentAlignment = HorizontalAlignment.Stretch;
		_list.ItemTemplate = (DataTemplate)XamlReader.Parse("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Grid Margin='2,4'><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='160'/><ColumnDefinition Width='140'/></Grid.ColumnDefinitions><TextBlock Text='{Binding Name}' TextTrimming='CharacterEllipsis' VerticalAlignment='Center' ToolTip='{Binding Path}'/><ProgressBar Grid.Column='1' Minimum='0' Maximum='1' Height='8' Margin='8,0' Value='{Binding Progress}'/><TextBlock Grid.Column='2' Text='{Binding StatusText}' Opacity='0.7' FontSize='12' TextTrimming='CharacterEllipsis'/></Grid></DataTemplate>");
		_list.SelectionChanged += delegate
		{
			ShowResult();
		};
		_start = UiKit.Btn("Start", delegate
		{
			RunQueue();
		}, primary: true);
		_cancel = UiKit.Btn("Cancel", delegate
		{
			_cts?.Cancel();
		});
		_cancel.IsEnabled = false;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(24.0, 20.0, 24.0, 20.0)
		};
		stackPanel.Children.Add(UiKit.Title("Transcribe audio"));
		stackPanel.Children.Add(UiKit.Muted("Drop audio or video files here (mp3, m4a, wav, flac, mp4 ...). Files are transcribed one by one with the model selected in Models."));
		stackPanel.Children.Add(UiKit.Row(UiKit.Btn("Add files...", AddFiles), UiKit.Btn("Remove finished", RemoveFinished), _start, _cancel));
		stackPanel.Children.Add(UiKit.Row(_enhance, new FrameworkElement
		{
			Width = 16.0
		}, _save));
		stackPanel.Children.Add(_list);
		stackPanel.Children.Add(_info);
		stackPanel.Children.Add(new TextBlock
		{
			Height = 10.0
		});
		stackPanel.Children.Add(UiKit.Heading("Result"));
		stackPanel.Children.Add(_result);
		stackPanel.Children.Add(UiKit.Row(UiKit.Btn("Copy", delegate
		{
			UiKit.Copy(_result.Text);
		}), UiKit.Btn("Save .txt", delegate
		{
			Export(srt: false);
		}), UiKit.Btn("Save .srt", delegate
		{
			Export(srt: true);
		})));
		base.Content = UiKit.Scroll(stackPanel);
		base.AllowDrop = true;
		base.Drop += delegate(object _, DragEventArgs e)
		{
			if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
			{
				Enqueue(files);
			}
		};
	}

	private void AddFiles()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Multiselect = true,
			Filter = AudioFileTranscriptionService.FileFilter
		};
		if (openFileDialog.ShowDialog().GetValueOrDefault())
		{
			Enqueue(openFileDialog.FileNames);
		}
	}

	private void Enqueue(string[] files)
	{
		foreach (string f in files)
		{
			if (File.Exists(f) && !_queue.Any(delegate(AudioQueueItem q)
			{
				bool flag = q.Path.Equals(f, StringComparison.OrdinalIgnoreCase);
				if (flag)
				{
					string status = q.Status;
					bool flag2 = ((status == "Waiting" || status == "Failed") ? true : false);
					flag = flag2;
				}
				return flag;
			}))
			{
				_queue.Add(new AudioQueueItem
				{
					Path = f
				});
			}
		}
	}

	private void RemoveFinished()
	{
		foreach (AudioQueueItem item in _queue.Where(delegate(AudioQueueItem q)
		{
			switch (q.Status)
			{
			case "Done":
			case "Failed":
			case "Cancelled":
				return true;
			default:
				return false;
			}
		}).ToList())
		{
			_queue.Remove(item);
		}
	}

	private async Task RunQueue()
	{
		if (_running)
		{
			return;
		}
		_running = true;
		_start.IsEnabled = false;
		_cancel.IsEnabled = true;
		CancellationTokenSource cts = (_cts = new CancellationTokenSource());
		bool transcribing = false;
		try
		{
			foreach (AudioQueueItem item in _queue.Where(delegate(AudioQueueItem q)
			{
				switch (q.Status)
				{
				case "Waiting":
				case "Failed":
				case "Cancelled":
					return true;
				default:
					return false;
				}
			}).ToList())
			{
				if (cts.IsCancellationRequested)
				{
					item.Status = "Cancelled";
					continue;
				}
				item.Status = "Transcribing...";
				item.Progress = 0.0;
				_info.Text = Loc.F("Transcribing {0}...", item.Name);
				transcribing = true;
				Progress<double> progress = new Progress<double>(delegate(double p)
				{
					item.Progress = p;
				});
				try
				{
					AudioQueueItem audioQueueItem = item;
					audioQueueItem.Result = await AudioFileTranscriptionService.TranscribeFileAsync(item.Path, new AudioTranscriptionOptions
					{
						Enhance = _enhance.IsChecked.GetValueOrDefault(),
						SaveToHistory = _save.IsChecked.GetValueOrDefault()
					}, progress, cts.Token);
					item.Status = "Done";
					item.Progress = 1.0;
					if (_list.SelectedItem == null)
					{
						_list.SelectedItem = item;
					}
					else
					{
						ShowResult();
					}
				}
				catch (OperationCanceledException)
				{
					item.Status = "Cancelled";
				}
				catch (Exception ex2)
				{
					item.Status = "Failed";
					DataLog.Write("Import failed for " + item.Path + ": " + ex2.Message);
					_info.Text = item.Name + ": " + ex2.Message;
					transcribing = false;
				}
			}
			if (transcribing)
			{
				_info.Text = Loc.T("Finished.");
			}
		}
		finally
		{
			_running = false;
			_start.IsEnabled = true;
			_cancel.IsEnabled = false;
		}
	}

	private void ShowResult()
	{
		_result.Text = (_list.SelectedItem as AudioQueueItem)?.Result?.Text ?? "";
	}

	private void Export(bool srt)
	{
		AudioQueueItem audioQueueItem = _list.SelectedItem as AudioQueueItem;
		if (audioQueueItem?.Result == null)
		{
			UiKit.Info(Loc.T("Select a finished file first."));
			return;
		}
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = (srt ? (Loc.T("SubRip subtitles") + " (*.srt)|*.srt") : (Loc.T("Text") + " (*.txt)|*.txt")),
			FileName = Path.GetFileNameWithoutExtension(audioQueueItem.Path) + (srt ? ".srt" : ".txt")
		};
		if (saveFileDialog.ShowDialog().GetValueOrDefault())
		{
			File.WriteAllText(saveFileDialog.FileName, srt ? audioQueueItem.Result.ToSrt() : audioQueueItem.Result.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
	}
}
