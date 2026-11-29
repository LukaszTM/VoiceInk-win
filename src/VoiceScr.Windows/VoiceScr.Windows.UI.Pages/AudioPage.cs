using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Media;
using Microsoft.Win32;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

public class AudioPage : System.Windows.Controls.UserControl
{
	private readonly AudioService _audio = App.Instance.Audio;

	private readonly AudioSettings _s = AudioSettings.Current;

	private List<AudioDeviceInfo> _devices = new List<AudioDeviceInfo>();

	private readonly StackPanel _deviceHost = new StackPanel();

	private readonly System.Windows.Controls.ProgressBar _meter = new System.Windows.Controls.ProgressBar
	{
		Minimum = 0.0,
		Maximum = 1.0,
		Height = 10.0,
		Width = 240.0,
		Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
		VerticalAlignment = VerticalAlignment.Center
	};

	private readonly TextBlock _active = new TextBlock
	{
		Foreground = Brushes.Gray,
		FontSize = 12.0,
		Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
	};

	private System.Windows.Controls.Button? _testBtn;

	private readonly Action<float> _lvl;

	private readonly Action _devChanged;

	private readonly Action<string> _notice;

	public AudioPage()
	{
		_lvl = delegate(float l)
		{
			_meter.Value = l;
		};
		_devChanged = delegate
		{
			RebuildDevices();
		};
		_notice = delegate(string m)
		{
			string j = m;
			base.Dispatcher.BeginInvoke((Func<string>)(() => _active.Text = j));
		};
		base.Content = SaUi.Page(out StackPanel root);
		root.Children.Add(SaUi.Title("Audio & Sounds"));
		StackPanel stackPanel = SaUi.Section(root, "Input device", "Choose the microphone. Devices that are unplugged fall back automatically and are picked up again when reconnected.");
		string[] modes = new string[3] { "default", "custom", "priority" };
		stackPanel.Children.Add(SaUi.Row("Selection", SaUi.Combo(new string[3] { "System default", "Specific device", "Priority list" }, Math.Max(0, Array.IndexOf(modes, _s.DeviceMode)), delegate(int i)
		{
			_s.DeviceMode = modes[i];
			Commit();
			RebuildDevices();
		}, 180.0), SaUi.Btn("Refresh", RebuildDevices)));
		stackPanel.Children.Add(_deviceHost);
		stackPanel.Children.Add(_active);
		_testBtn = SaUi.Btn("Test microphone", ToggleTest, 130.0);
		stackPanel.Children.Add(SaUi.Row("Level", _meter, _testBtn));
		stackPanel.Children.Add(SaUi.SliderRow("Input gain", -12.0, 18.0, _s.InputGainDb, (double v) => ((v >= 0.0) ? "+" : "") + (int)v + " dB", delegate(double v)
		{
			_s.InputGainDb = v;
			Commit();
		}));
		string[] chans = new string[3] { "mix", "left", "right" };
		stackPanel.Children.Add(SaUi.Row("Channel", SaUi.Combo(new string[3] { "Mix all channels", "Left only", "Right only" }, Math.Max(0, Array.IndexOf(chans, _s.Channel)), delegate(int i)
		{
			_s.Channel = chans[i];
			Commit();
		}, 180.0)));
		stackPanel.Children.Add(SaUi.Check("Keep the microphone open for instant start (pre-roll buffer)", _s.KeepMicWarm, delegate(bool v)
		{
			_s.KeepMicWarm = v;
			Commit();
		}));
		stackPanel.Children.Add(SaUi.SliderRow("Pre-roll", 0.0, 1000.0, _s.PreRollMs, (double v) => (int)v + " ms", delegate(double v)
		{
			_s.PreRollMs = (int)v;
			Commit();
		}, 50.0));
		stackPanel.Children.Add(SaUi.Note("While the microphone is kept open Windows shows the microphone-in-use indicator permanently. Pre-roll prepends the last moments before you pressed the shortcut."));
		StackPanel stackPanel2 = SaUi.Section(root, "While recording", "Reduce interference from music and videos.");
		stackPanel2.Children.Add(SaUi.Check("Pause playing media (resumed afterwards)", _s.PauseMedia, delegate(bool v)
		{
			_s.PauseMedia = v;
			Commit();
		}));
		string[] sys = new string[3] { "none", "mute", "lower" };
		stackPanel2.Children.Add(SaUi.Row("System volume", SaUi.Combo(new string[3] { "Leave unchanged", "Mute", "Lower volume" }, Math.Max(0, Array.IndexOf(sys, _s.SystemAudio)), delegate(int i)
		{
			_s.SystemAudio = sys[i];
			Commit();
		}, 160.0)));
		stackPanel2.Children.Add(SaUi.SliderRow("Lower to", 0.0, 80.0, _s.LowerToPercent, (double v) => (int)v + " %", delegate(double v)
		{
			_s.LowerToPercent = (int)v;
			Commit();
		}, 5.0));
		stackPanel2.Children.Add(SaUi.SliderRow("Resume delay", 0.0, 2000.0, _s.ResumeDelayMs, (double v) => (int)v + " ms", delegate(double v)
		{
			_s.ResumeDelayMs = (int)v;
			Commit();
		}, 50.0));
		stackPanel2.Children.Add(SaUi.Check("Prevent the PC from sleeping while recording", _s.PreventSleep, delegate(bool v)
		{
			_s.PreventSleep = v;
			Commit();
		}));
		StackPanel stackPanel3 = SaUi.Section(root, "Sounds");
		stackPanel3.Children.Add(SaUi.Check("Play start / stop sounds", App.Instance.Settings.SoundFeedback, delegate(bool v)
		{
			App.Instance.Settings.SoundFeedback = v;
			App.Instance.Settings.Save();
		}));
		AddSoundRow(stackPanel3, "Start sound", _s.StartSound, "start");
		AddSoundRow(stackPanel3, "Stop sound", _s.StopSound, "stop");
		stackPanel3.Children.Add(SaUi.SliderRow("Volume", 0.0, 100.0, _s.SoundVolume, (double v) => (int)v + " %", delegate(double v)
		{
			_s.SoundVolume = (int)v;
			Commit();
		}, 5.0));
		BuildOverlaySection(root);
		RebuildDevices();
		base.Loaded += delegate
		{
			_audio.TestLevel -= _lvl;
			_audio.DevicesChanged -= _devChanged;
			_audio.Notice -= _notice;
			_audio.TestLevel += _lvl;
			_audio.DevicesChanged += _devChanged;
			_audio.Notice += _notice;
			RebuildDevices();
		};
		base.Unloaded += delegate
		{
			_audio.StopTest();
			_testBtn.Content = Loc.T("Test microphone");
			_meter.Value = 0.0;
			_audio.TestLevel -= _lvl;
			_audio.DevicesChanged -= _devChanged;
			_audio.Notice -= _notice;
		};
	}

	private void Commit()
	{
		_s.Save();
		_audio.ApplySettings();
	}

	private void ToggleTest()
	{
		if (_audio.IsTesting)
		{
			_audio.StopTest();
			_testBtn.Content = Loc.T("Test microphone");
			_meter.Value = 0.0;
			return;
		}
		try
		{
			_audio.StartTest();
			_testBtn.Content = Loc.T("Stop test");
		}
		catch (Exception ex)
		{
			_active.Text = Loc.T("Cannot open microphone: ") + ex.Message;
		}
	}

	private void RebuildDevices()
	{
		_devices = AudioDevices.ListCapture();
		_deviceHost.Children.Clear();
		if (_s.DeviceMode == "custom")
		{
			List<string> list = _devices.Select((AudioDeviceInfo d) => d.Name + (d.IsDefault ? Loc.T(" (default)") : "")).ToList();
			int num = _devices.FindIndex((AudioDeviceInfo d) => d.Id == _s.DeviceId);
			if (num < 0 && _s.DeviceId != "")
			{
				list.Add(((_s.DeviceName == "") ? Loc.T("Saved device") : _s.DeviceName) + Loc.T(" (unavailable)"));
				num = list.Count - 1;
			}
			_deviceHost.Children.Add(SaUi.Row("Device", SaUi.Combo(list, num, delegate(int i)
			{
				if (i < _devices.Count)
				{
					_s.DeviceId = _devices[i].Id;
					_s.DeviceName = _devices[i].Name;
					Commit();
				}
			}, 340.0)));
		}
		else if (_s.DeviceMode == "priority")
		{
			_deviceHost.Children.Add(SaUi.Note("The first connected device in this list is used; otherwise the system default."));
			for (int k = 0; k < _s.Priority.Count; k++)
			{
				int j = k;
				AudioDevicePref p2 = _s.Priority[k];
				bool flag = _devices.Any((AudioDeviceInfo d) => d.Id == p2.Id);
				StackPanel stackPanel = new StackPanel
				{
					Orientation = System.Windows.Controls.Orientation.Horizontal,
					Margin = new Thickness(0.0, 2.0, 0.0, 2.0)
				};
				stackPanel.Children.Add(new TextBlock
				{
					Text = $"{k + 1}.",
					Width = 24.0,
					VerticalAlignment = VerticalAlignment.Center
				});
				stackPanel.Children.Add(new TextBlock
				{
					Text = p2.Name + (flag ? "" : Loc.T("  (not connected)")),
					Width = 320.0,
					VerticalAlignment = VerticalAlignment.Center,
					Foreground = (flag ? SystemColors.ControlTextBrush : Brushes.Gray),
					TextTrimming = TextTrimming.CharacterEllipsis
				});
				stackPanel.Children.Add(SaUi.Btn("▲", delegate
				{
					Move(j, -1);
				}, 30.0));
				stackPanel.Children.Add(SaUi.Btn("▼", delegate
				{
					Move(j, 1);
				}, 30.0));
				stackPanel.Children.Add(SaUi.Btn("Remove", delegate
				{
					_s.Priority.RemoveAt(j);
					Commit();
					RebuildDevices();
				}));
				_deviceHost.Children.Add(stackPanel);
			}
			List<AudioDeviceInfo> addable = _devices.Where((AudioDeviceInfo d) => _s.Priority.All((AudioDevicePref p) => p.Id != d.Id)).ToList();
			if (addable.Count > 0)
			{
				System.Windows.Controls.ComboBox combo = SaUi.Combo(addable.Select((AudioDeviceInfo d) => d.Name).ToList(), 0, delegate
				{
				}, 320.0);
				_deviceHost.Children.Add(SaUi.Row("Add device", combo, SaUi.Btn("Add", delegate
				{
					if (combo.SelectedIndex >= 0)
					{
						AudioDeviceInfo audioDeviceInfo2 = addable[combo.SelectedIndex];
						_s.Priority.Add(new AudioDevicePref
						{
							Id = audioDeviceInfo2.Id,
							Name = audioDeviceInfo2.Name
						});
						Commit();
						RebuildDevices();
					}
				})));
			}
		}
		AudioDeviceInfo audioDeviceInfo = _devices.FirstOrDefault((AudioDeviceInfo d) => d.IsDefault);
		_active.Text = ((_audio.ActiveDeviceName != null) ? Loc.F("Active: {0}", _audio.ActiveDeviceName) : ((audioDeviceInfo != null) ? Loc.F("System default: {0}", audioDeviceInfo.Name) : Loc.T("No microphone detected")));
	}

	private void Move(int i, int d)
	{
		int num = i + d;
		if (num >= 0 && num < _s.Priority.Count)
		{
			List<AudioDevicePref> priority = _s.Priority;
			List<AudioDevicePref> priority2 = _s.Priority;
			int index = num;
			AudioDevicePref value = _s.Priority[num];
			AudioDevicePref value2 = _s.Priority[i];
			priority[i] = value;
			priority2[index] = value2;
			Commit();
			RebuildDevices();
		}
	}

	private void AddSoundRow(System.Windows.Controls.Panel parent, string label, SoundChoice c, string tag)
	{
		SoundChoice c2 = c;
		string tag2 = tag;
		List<string> names = new List<string> { Loc.T("None") };
		names.AddRange(SoundManager.BuiltIns.Select(((string Id, string Name) b) => Loc.T(b.Name)));
		names.Add(Loc.T("Custom file..."));
		TextBlock fileLbl = new TextBlock
		{
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = Brushes.Gray,
			MaxWidth = 200.0,
			TextTrimming = TextTrimming.CharacterEllipsis,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
		};
		System.Windows.Controls.ComboBox combo = null;
		combo = SaUi.Combo(names, Index(), delegate(int i)
		{
			if (i == 0)
			{
				c2.Kind = "none";
			}
			else if (i == names.Count - 1)
			{
				Microsoft.Win32.OpenFileDialog openFileDialog = new Microsoft.Win32.OpenFileDialog
				{
					Filter = Loc.T("Audio files") + "|*.wav;*.mp3;*.m4a;*.aac;*.wma;*.aiff;*.flac|" + Loc.T("All files") + "|*.*"
				};
				if (openFileDialog.ShowDialog().GetValueOrDefault())
				{
					try
					{
						c2.Path = SoundManager.Import(openFileDialog.FileName, tag2 + "-sound");
						c2.Kind = "custom";
					}
					catch (Exception ex)
					{
						System.Windows.MessageBox.Show(Loc.T("Cannot use this file: ") + ex.Message, "VoiceScr");
					}
				}
				combo.SelectedIndex = Index();
			}
			else
			{
				c2.Kind = "builtin";
				c2.Name = SoundManager.BuiltIns[i - 1].Id;
			}
			ShowFile();
			Commit();
		}, 150.0);
		ShowFile();
		parent.Children.Add(SaUi.Row(label, combo, SaUi.Btn("Preview", delegate
		{
			SoundManager.Play(c2);
		}), fileLbl));
		int Index()
		{
			if (!(c2.Kind == "none"))
			{
				if (!(c2.Kind == "custom"))
				{
					return 1 + Math.Max(0, Array.FindIndex(SoundManager.BuiltIns, ((string Id, string Name) b) => b.Id == c2.Name));
				}
				return names.Count - 1;
			}
			return 0;
		}
		void ShowFile()
		{
			fileLbl.Text = ((c2.Kind == "custom") ? Path.GetFileName(c2.Path) : "");
		}
	}

	private void BuildOverlaySection(System.Windows.Controls.Panel root)
	{
		RecorderSettings r = RecorderSettings.Current;
		StackPanel stackPanel = SaUi.Section(root, "Recorder overlay", "The small pill shown while recording and processing. It never takes keyboard focus.");
		string[] pos = new string[3] { "bottom", "top", "cursor" };
		stackPanel.Children.Add(SaUi.Row("Position", SaUi.Combo(new string[3] { "Bottom of screen", "Top of screen", "Near mouse cursor" }, Math.Max(0, Array.IndexOf(pos, r.Position)), delegate(int i)
		{
			r.Position = pos[i];
			r.Save();
		}, 180.0)));
		List<string> list = new List<string>
		{
			Loc.T("Screen of the active window"),
			Loc.T("Screen with the mouse cursor"),
			Loc.T("Primary screen")
		};
		Screen[] allScreens = Screen.AllScreens;
		for (int j = 0; j < allScreens.Length; j++)
		{
			list.Add(Loc.F("Display {0}", j + 1) + (allScreens[j].Primary ? Loc.T(" (primary)") : "") + $" - {allScreens[j].Bounds.Width}x{allScreens[j].Bounds.Height}");
		}
		int selected = r.Screen switch
		{
			"cursor" => 1, 
			"primary" => 2, 
			"index" => 3 + Math.Clamp(r.ScreenIndex, 0, allScreens.Length - 1), 
			_ => 0, 
		};
		stackPanel.Children.Add(SaUi.Row("Screen", SaUi.Combo(list, selected, delegate(int i)
		{
			switch (i)
			{
			case 0:
				r.Screen = "active";
				break;
			case 1:
				r.Screen = "cursor";
				break;
			case 2:
				r.Screen = "primary";
				break;
			default:
				r.Screen = "index";
				r.ScreenIndex = i - 3;
				break;
			}
			r.Save();
		}, 300.0)));
		stackPanel.Children.Add(SaUi.SliderRow("Distance from edge", 0.0, 200.0, r.OffsetPx, (double v) => (int)v + " px", delegate(double v)
		{
			r.OffsetPx = (int)v;
			r.Save();
		}, 4.0));
		stackPanel.Children.Add(SaUi.SliderRow("Opacity", 40.0, 100.0, r.OpacityPercent, (double v) => (int)v + " %", delegate(double v)
		{
			r.OpacityPercent = (int)v;
			r.Save();
		}, 2.0));
		stackPanel.Children.Add(SaUi.Check("Show audio visualizer", r.ShowVisualizer, delegate(bool v)
		{
			r.ShowVisualizer = v;
			r.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("Show timer", r.ShowTimer, delegate(bool v)
		{
			r.ShowTimer = v;
			r.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("Show mode name", r.ShowModeName, delegate(bool v)
		{
			r.ShowModeName = v;
			r.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("Show cancel button", r.ShowCancelButton, delegate(bool v)
		{
			r.ShowCancelButton = v;
			r.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("Show live text preview while recording (local models; uses more CPU)", r.LivePreview, delegate(bool v)
		{
			r.LivePreview = v;
			r.Save();
		}));
		stackPanel.Children.Add(SaUi.Row("", SaUi.Btn("Preview overlay", delegate
		{
			OverlayWindow.Instance?.Preview();
		}, 130.0)));
	}
}
