using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using NAudio.Wave;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI;

public sealed class OnboardingWindow : Window
{
	private readonly ContentControl _host = new ContentControl();

	private readonly System.Windows.Controls.Button _back;

	private readonly System.Windows.Controls.Button _next;

	private int _step;

	private const int Steps = 5;

	private System.Windows.Controls.ListBox? _models;

	private System.Windows.Controls.ProgressBar? _dlBar;

	private TextBlock? _dlText;

	private System.Windows.Controls.Button? _dlBtn;

	private CancellationTokenSource? _dlCts;

	private WaveInEvent? _mic;

	private System.Windows.Controls.ProgressBar? _level;

	private TextBlock? _micText;

	private System.Windows.Controls.Button? _micBtn;

	private string? SelectedModel => (_models?.SelectedItem as ListBoxItem)?.Tag as string;

	public static bool ShouldShow()
	{
		return !DataSettings.Current.OnboardingDone;
	}

	public OnboardingWindow()
	{
		base.Title = Loc.T("Welcome to VoiceScr");
		base.Width = 560.0;
		base.Height = 460.0;
		base.ResizeMode = ResizeMode.NoResize;
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		ThemeService.Style(this);
		_back = UiKit.Btn(Loc.T("Back"), delegate
		{
			Go(_step - 1);
		});
		_next = UiKit.Btn(Loc.T("Next"), delegate
		{
			Go(_step + 1);
		}, primary: true);
		System.Windows.Controls.Button element = UiKit.Btn(Loc.T("Skip"), Finish);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(24.0, 8.0, 24.0, 16.0),
			LastChildFill = false
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal
		};
		stackPanel.Children.Add(element);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal
		};
		stackPanel2.Children.Add(_back);
		stackPanel2.Children.Add(_next);
		DockPanel.SetDock(stackPanel, Dock.Left);
		DockPanel.SetDock(stackPanel2, Dock.Right);
		dockPanel.Children.Add(stackPanel);
		dockPanel.Children.Add(stackPanel2);
		Grid grid = new Grid
		{
			RowDefinitions = 
			{
				new RowDefinition(),
				new RowDefinition
				{
					Height = GridLength.Auto
				}
			},
			Children = { (UIElement)_host }
		};
		Grid.SetRow(dockPanel, 1);
		grid.Children.Add(dockPanel);
		base.Content = grid;
		base.Closed += delegate
		{
			StopMic();
			_dlCts?.Cancel();
			DataSettings.Current.OnboardingDone = true;
			DataSettings.Save();
		};
		Go(0);
	}

	private void Go(int step)
	{
		if (step >= 5)
		{
			Finish();
		}
		else if (step >= 0)
		{
			StopMic();
			_step = step;
			ContentControl host = _host;
			host.Content = step switch
			{
				0 => Welcome(), 
				1 => ModelStep(), 
				2 => MicStep(), 
				3 => ShortcutStep(), 
				_ => DoneStep(), 
			};
			_back.IsEnabled = step > 0;
			_next.Content = ((step == 4) ? Loc.T("Start using VoiceScr") : Loc.T("Next"));
		}
	}

	private void Finish()
	{
		Close();
	}

	private StackPanel Page(string title, params UIElement[] children)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(28.0, 24.0, 28.0, 0.0)
		};
		stackPanel.Children.Add(UiKit.Text(Loc.F("Step {0} of {1}", _step + 1, 5), 11.0, null, muted: true));
		stackPanel.Children.Add(UiKit.Text(title, 24.0, FontWeights.SemiBold));
		stackPanel.Children.Add(new TextBlock
		{
			Height = 10.0
		});
		foreach (UIElement element in children)
		{
			stackPanel.Children.Add(element);
		}
		return stackPanel;
	}

	private UIElement Welcome()
	{
		return Page(Loc.T("Welcome to VoiceScr"), UiKit.Text(Loc.T("Dictate into any app. Hold a key, speak, release, and your words are typed for you. Everything is transcribed on this computer with an offline speech model.")), new TextBlock
		{
			Height = 10.0
		}, UiKit.Text(Loc.T("This short guide will help you download a speech model, check your microphone and learn the shortcut.")));
	}

	private UIElement ModelStep()
	{
		_models = new System.Windows.Controls.ListBox
		{
			Height = 190.0
		};
		WhisperModelInfo[] models = ModelManager.Models;
		foreach (WhisperModelInfo whisperModelInfo in models)
		{
			TextBlock content = UiKit.Text($"{whisperModelInfo.Display}  ({whisperModelInfo.Size})  -  {whisperModelInfo.Description}" + (ModelManager.IsDownloaded(whisperModelInfo.Name) ? Loc.T("   [downloaded]") : ""), 13.0, null, muted: false, wrap: false);
			_models.Items.Add(new ListBoxItem
			{
				Content = content,
				Tag = whisperModelInfo.Name,
				Padding = new Thickness(6.0)
			});
		}
		string cur = App.Instance.Settings.ModelName;
		int num = Array.FindIndex(ModelManager.Models, (WhisperModelInfo m) => m.Name == cur);
		_models.SelectedIndex = ((num >= 0) ? num : Array.FindIndex(ModelManager.Models, (WhisperModelInfo m) => m.Name == "ggml-base"));
		_dlBar = new System.Windows.Controls.ProgressBar
		{
			Height = 8.0,
			Minimum = 0.0,
			Maximum = 1.0,
			Margin = new Thickness(0.0, 8.0, 0.0, 4.0)
		};
		_dlText = UiKit.Muted(Loc.T("Base is a good start. You can download more models later."));
		_dlBtn = UiKit.Btn(Loc.T("Download and use"), delegate
		{
			DownloadAsync();
		}, primary: true);
		_models.SelectionChanged += delegate
		{
			UpdateModelButton();
		};
		UpdateModelButton();
		return Page(Loc.T("Choose a speech model"), _models, _dlBar, _dlText, UiKit.Row(_dlBtn));
	}

	private void UpdateModelButton()
	{
		string selectedModel = SelectedModel;
		if (selectedModel != null && _dlBtn != null)
		{
			_dlBtn.Content = (ModelManager.IsDownloaded(selectedModel) ? Loc.T("Use this model") : Loc.T("Download and use"));
		}
	}

	private async Task DownloadAsync()
	{
		string i = SelectedModel;
		if (i == null || _dlBtn == null || _dlBar == null || _dlText == null)
		{
			return;
		}
		try
		{
			if (!ModelManager.IsDownloaded(i))
			{
				_dlBtn.IsEnabled = false;
				_next.IsEnabled = false;
				_back.IsEnabled = false;
				_dlCts = new CancellationTokenSource();
				_dlText.Text = Loc.T("Downloading...");
				await ModelManager.DownloadAsync(i, new Progress<double>(delegate(double p)
				{
					_dlBar.Value = p;
					_dlText.Text = Loc.F("Downloading... {0}%", (p * 100.0).ToString("0"));
				}), _dlCts.Token);
			}
			App.Instance.Settings.ModelName = i;
			App.Instance.Settings.Save();
			_dlText.Text = Loc.T("Ready. This model is now selected.");
			_dlBar.Value = 1.0;
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex2)
		{
			_dlText.Text = Loc.T("Download failed: ") + ex2.Message;
			DataLog.Write("Onboarding download: " + ex2.Message);
		}
		finally
		{
			_dlBtn.IsEnabled = true;
			_next.IsEnabled = true;
			_back.IsEnabled = _step > 0;
			UpdateModelButton();
		}
	}

	private UIElement MicStep()
	{
		int num = 0;
		try
		{
			num = WaveIn.DeviceCount;
		}
		catch
		{
		}
		_level = new System.Windows.Controls.ProgressBar
		{
			Height = 14.0,
			Minimum = 0.0,
			Maximum = 1.0,
			Margin = new Thickness(0.0, 10.0, 0.0, 6.0)
		};
		_micText = UiKit.Muted((num == 0) ? Loc.T("No microphone was found. Connect one and try again.") : (Loc.T("Default microphone: ") + WaveIn.GetCapabilities(0).ProductName));
		_micBtn = UiKit.Btn(Loc.T("Start test"), ToggleMic, primary: true);
		_micBtn.IsEnabled = num > 0;
		return Page(Loc.T("Test your microphone"), UiKit.Text(Loc.T("Press Start test and say a few words. The bar should move when you speak.")), _level, _micText, UiKit.Row(_micBtn));
	}

	private void ToggleMic()
	{
		if (_mic != null)
		{
			StopMic();
			return;
		}
		try
		{
			_mic = new WaveInEvent
			{
				WaveFormat = new WaveFormat(16000, 16, 1),
				BufferMilliseconds = 60
			};
			_mic.DataAvailable += delegate(object? _, WaveInEventArgs e)
			{
				double num = 0.0;
				int num2 = e.BytesRecorded / 2;
				for (int i = 0; i < num2; i++)
				{
					short num3 = BitConverter.ToInt16(e.Buffer, i * 2);
					num += (double)num3 * (double)num3;
				}
				double rms = ((num2 > 0) ? (Math.Sqrt(num / (double)num2) / 32768.0) : 0.0);
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					if (_level != null)
					{
						_level.Value = Math.Min(1.0, rms * 8.0);
					}
				});
			};
			_mic.StartRecording();
			_micBtn.Content = Loc.T("Stop test");
			_micText.Text = Loc.T("Listening...");
		}
		catch (Exception ex)
		{
			_micText.Text = Loc.T("Cannot open the microphone: ") + ex.Message;
			StopMic();
		}
	}

	private void StopMic()
	{
		try
		{
			_mic?.StopRecording();
			_mic?.Dispose();
		}
		catch
		{
		}
		_mic = null;
		if (_micBtn != null)
		{
			_micBtn.Content = Loc.T("Start test");
		}
		if (_level != null)
		{
			_level.Value = 0.0;
		}
	}

	private UIElement ShortcutStep()
	{
		AppSettings settings = App.Instance.Settings;
		string text;
		try
		{
			text = ((Keys)settings.HotkeyVk).ToString();
		}
		catch
		{
			text = Loc.T("the shortcut key");
		}
		string text2 = (settings.HotkeyHold ? Loc.F("Hold {0}, speak, then release. For longer texts tap {0} once, speak freely, and tap it again to finish.", text) : Loc.F("Press {0} to start, speak, then press it again to stop.", text));
		return Page(Loc.T("Your shortcut"), UiKit.Text(text2, 16.0, FontWeights.SemiBold), new TextBlock
		{
			Height = 10.0
		}, UiKit.Text(Loc.T("VoiceScr pastes the text where your cursor is. You can change the shortcut, add modes and turn on AI enhancement from the Shortcuts, Modes and Enhancement pages.")));
	}

	private UIElement DoneStep()
	{
		return Page(Loc.T("You are all set"), UiKit.Text(Loc.T("VoiceScr lives in the system tray. Open it any time from the tray icon. Statistics, history and your dictionary are available in the main window.")));
	}
}
