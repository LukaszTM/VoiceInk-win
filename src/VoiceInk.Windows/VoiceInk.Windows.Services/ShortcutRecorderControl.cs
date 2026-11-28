using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public sealed class ShortcutRecorderControl : Button
{
	private readonly ShortcutService _svc;

	private readonly ShortcutAction _action;

	private bool _recording;

	public event Action<string>? Message;

	public ShortcutRecorderControl(ShortcutService svc, ShortcutAction action)
	{
		_svc = svc;
		_action = action;
		base.MinWidth = 190.0;
		base.Padding = new Thickness(10.0, 5.0, 10.0, 5.0);
		base.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		base.HorizontalContentAlignment = HorizontalAlignment.Center;
		SetResourceReference(FrameworkElement.StyleProperty, typeof(Button));
		base.Click += delegate
		{
			Begin();
		};
		base.LostKeyboardFocus += delegate
		{
			if (_recording)
			{
				_svc.CancelCapture();
			}
		};
		base.Unloaded += delegate
		{
			if (_recording)
			{
				_svc.CancelCapture();
			}
			_svc.Changed -= Refresh;
		};
		base.Loaded += delegate
		{
			_svc.Changed -= Refresh;
			_svc.Changed += Refresh;
			Refresh();
		};
		Refresh();
	}

	public void Refresh()
	{
		if (!_recording)
		{
			Shortcut shortcut = _svc.Get(_action).Shortcut;
			base.Content = ((shortcut == null) ? Loc.T("Not set - click to record") : shortcut.DisplayString);
			base.FontWeight = ((shortcut == null) ? FontWeights.Normal : FontWeights.SemiBold);
			if (shortcut == null)
			{
				base.Foreground = Brushes.Gray;
			}
			else
			{
				SetResourceReference(Control.ForegroundProperty, SystemColors.ControlTextBrushKey);
			}
		}
	}

	private void Begin()
	{
		if (_recording)
		{
			_svc.CancelCapture();
			return;
		}
		_recording = true;
		base.Content = Loc.T("Press shortcut... (Esc to cancel)");
		base.Foreground = Brushes.OrangeRed;
		_svc.BeginCapture(_action, delegate(Shortcut? s)
		{
			_recording = false;
			if (s != null)
			{
				string conflictWith;
				ShortcutError shortcutError = _svc.TrySet(_action, s, out conflictWith);
				this.Message?.Invoke((shortcutError == ShortcutError.None) ? "" : ShortcutValidator.Describe(shortcutError, conflictWith));
			}
			Refresh();
		});
	}

	public void Clear()
	{
		_svc.TrySet(_action, null, out string _);
		this.Message?.Invoke("");
		Refresh();
	}
}
