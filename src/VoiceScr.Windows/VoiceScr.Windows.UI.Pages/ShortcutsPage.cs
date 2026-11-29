using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

public class ShortcutsPage : UserControl
{
	private readonly ShortcutService _svc = App.Instance.Shortcuts;

	private readonly TextBlock _status = new TextBlock
	{
		Foreground = Brushes.OrangeRed,
		TextWrapping = TextWrapping.Wrap,
		Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
	};

	private readonly TextBlock _last = new TextBlock
	{
		Foreground = Brushes.Gray,
		FontSize = 12.0,
		Margin = new Thickness(0.0, 4.0, 0.0, 0.0),
		Text = Loc.T("Last trigger: -")
	};

	private Action<ShortcutAction, bool>? _trig;

	public ShortcutsPage()
	{
		base.Content = SaUi.Page(out StackPanel root);
		Build(root);
		_trig = delegate(ShortcutAction a, bool d)
		{
			base.Dispatcher.BeginInvoke((Func<string>)(() => _last.Text = Loc.F("Last trigger: {0} ({1})", ShortcutActions.DisplayName(a), d ? Loc.T("pressed") : Loc.T("released"))));
		};
		_svc.Triggered += _trig;
		base.Unloaded += delegate
		{
			if (_trig != null)
			{
				_svc.Triggered -= _trig;
			}
			_trig = null;
		};
		base.Loaded += delegate
		{
			if (_trig == null)
			{
				_trig = delegate(ShortcutAction a, bool d)
				{
					base.Dispatcher.BeginInvoke((Func<string>)(() => _last.Text = Loc.F("Last trigger: {0} ({1})", ShortcutActions.DisplayName(a), d ? Loc.T("pressed") : Loc.T("released"))));
				};
				_svc.Triggered += _trig;
			}
		};
	}

	private void Build(StackPanel root)
	{
		StackPanel root2 = root;
		root2.Children.Clear();
		root2.Children.Add(SaUi.Title("Shortcuts"));
		root2.Children.Add(_status);
		StackPanel stackPanel = SaUi.Section(root2, "Recording", "Keys, key combinations, modifier-only keys (e.g. Right Ctrl) and mouse buttons (middle / side buttons) all work. Click a field, then press the shortcut.");
		AddRecordingRow(stackPanel, ShortcutAction.Primary);
		AddRecordingRow(stackPanel, ShortcutAction.Secondary);
		stackPanel.Children.Add(SaUi.Note("Toggle: press to start, press again to stop.  Push to talk: records while held.  Tap or hold: hold for a short phrase, or tap to dictate hands-free and tap again to finish (for longer texts)."));
		stackPanel.Children.Add(SaUi.SliderRow("Tap or hold: hold threshold", 150.0, 1000.0, _svc.Settings.HybridThresholdMs, (double v) => (int)v + " ms", delegate(double v)
		{
			_svc.SetHybridThreshold((int)v);
		}, 25.0));
		StackPanel stackPanel2 = SaUi.Section(root2, "Actions");
		ShortcutAction[] array = new ShortcutAction[3]
		{
			ShortcutAction.Cancel,
			ShortcutAction.PasteLast,
			ShortcutAction.RetryLast
		};
		foreach (ShortcutAction a in array)
		{
			AddSimpleRow(stackPanel2, a);
		}
		stackPanel2.Children.Add(SaUi.Note("Cancel only reacts while a recording or transcription is in progress, so Esc keeps working normally otherwise."));
		StackPanel stackPanel3 = SaUi.Section(root2, "Mode shortcuts", "Switch the active mode instantly. Numbers follow the order of the Modes page.");
		Expander expander = new Expander
		{
			Header = Loc.T("Show mode shortcuts (1 - 10)")
		};
		StackPanel parent = (StackPanel)(expander.Content = new StackPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		});
		for (int j = 0; j < 10; j++)
		{
			AddSimpleRow(parent, (ShortcutAction)(5 + j));
		}
		stackPanel3.Children.Add(expander);
		StackPanel stackPanel4 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		stackPanel4.Children.Add(SaUi.Btn("Reset to defaults", delegate
		{
			_svc.ResetToDefaults();
			_status.Text = "";
			Build(root2);
		}, 130.0));
		root2.Children.Add(stackPanel4);
		root2.Children.Add(_last);
		root2.Children.Add(new Border
		{
			Height = 22.0
		});
		BuildPasteSection(root2);
	}

	private void AddRecordingRow(Panel parent, ShortcutAction a)
	{
		ShortcutRecorderControl shortcutRecorderControl = new ShortcutRecorderControl(_svc, a);
		shortcutRecorderControl.Message += delegate(string m)
		{
			_status.Text = m;
		};
		ShortcutBinding shortcutBinding = _svc.Get(a);
		ComboBox comboBox = SaUi.Combo(new string[3] { "Toggle", "Push to talk", "Tap or hold" }, (int)shortcutBinding.Mode, delegate(int i)
		{
			_svc.SetRecordingMode(a, (RecordingMode)i);
		}, 190.0);
		parent.Children.Add(SaUi.Row(ShortcutActions.DisplayName(a), shortcutRecorderControl, SaUi.Btn("Clear", shortcutRecorderControl.Clear), comboBox));
	}

	private void AddSimpleRow(Panel parent, ShortcutAction a)
	{
		ShortcutRecorderControl shortcutRecorderControl = new ShortcutRecorderControl(_svc, a);
		shortcutRecorderControl.Message += delegate(string m)
		{
			_status.Text = m;
		};
		parent.Children.Add(SaUi.Row(ShortcutActions.DisplayName(a), shortcutRecorderControl, SaUi.Btn("Clear", shortcutRecorderControl.Clear)));
	}

	private void BuildPasteSection(Panel root)
	{
		PasteSettings s = PasteSettings.Current;
		AppSettings app = App.Instance.Settings;
		StackPanel stackPanel = SaUi.Section(root, "Pasting", "How the transcription is delivered to the focused app.");
		string[] methods = new string[3] { "auto", "clipboard", "typing" };
		stackPanel.Children.Add(SaUi.Row("Method", SaUi.Combo(new string[3] { "Use the mode's setting", "Clipboard (Ctrl+V)", "Direct typing" }, Math.Max(0, Array.IndexOf(methods, s.Method)), delegate(int i)
		{
			s.Method = methods[i];
			s.Save();
		}, 220.0)));
		stackPanel.Children.Add(SaUi.Check("Restore previous clipboard after pasting", app.RestoreClipboard, delegate(bool v)
		{
			app.RestoreClipboard = v;
			app.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("Keep dictated text out of Windows clipboard history", s.ExcludeFromClipboardHistory, delegate(bool v)
		{
			s.ExcludeFromClipboardHistory = v;
			s.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("Use Ctrl+Shift+V in terminals (Windows Terminal, cmd, PowerShell, ...)", s.CtrlShiftVInTerminals, delegate(bool v)
		{
			s.CtrlShiftVInTerminals = v;
			s.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("Smart punctuation (fix spacing / doubled periods / casing around the caret)", s.SmartPunctuation, delegate(bool v)
		{
			s.SmartPunctuation = v;
			s.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("Capitalize the first letter at the start of a sentence", s.AutoCapitalize, delegate(bool v)
		{
			s.AutoCapitalize = v;
			s.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("Add a trailing space", s.TrailingSpace, delegate(bool v)
		{
			s.TrailingSpace = v;
			s.Save();
		}));
		stackPanel.Children.Add(SaUi.Check("When typing, send line breaks as Shift+Enter", s.NewlineAsShiftEnter, delegate(bool v)
		{
			s.NewlineAsShiftEnter = v;
			s.Save();
		}));
		stackPanel.Children.Add(SaUi.Note("Smart punctuation and capitalization read the text around the caret through Windows UI Automation; apps that do not expose it (most browsers) are left unchanged. If the focused window is elevated or the desktop, the text is copied to the clipboard instead of being typed. Auto-send (Enter / Ctrl+Enter / Shift+Enter) is configured per mode."));
	}
}
