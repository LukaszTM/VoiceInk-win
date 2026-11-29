using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using VoiceScr.Windows.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.UI;

public sealed class OverlayWindow : Window
{
	private const int GWL_EXSTYLE = -20;

	private const int WS_EX_NOACTIVATE = 134217728;

	private const int WS_EX_TOOLWINDOW = 128;

	private const int WM_MOUSEACTIVATE = 33;

	private const int MA_NOACTIVATE = 3;

	private static readonly nint HWND_TOPMOST = new IntPtr(-1);

	private const uint SWP_NOSIZE = 1u;

	private const uint SWP_NOACTIVATE = 16u;

	private const uint SWP_SHOWWINDOW = 64u;

	private const int BarCount = 20;

	private readonly TextBlock _label = new TextBlock
	{
		Foreground = System.Windows.Media.Brushes.White,
		FontSize = 13.0,
		VerticalAlignment = VerticalAlignment.Center,
		Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
		MaxWidth = 180.0,
		TextTrimming = TextTrimming.CharacterEllipsis
	};

	private readonly Ellipse _dot = new Ellipse
	{
		Width = 10.0,
		Height = 10.0,
		Fill = System.Windows.Media.Brushes.Tomato,
		VerticalAlignment = VerticalAlignment.Center,
		Margin = new Thickness(10.0, 0.0, 0.0, 0.0)
	};

	private readonly TextBlock _timer = new TextBlock
	{
		Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(190, 190, 195)),
		FontSize = 12.0,
		FontFamily = new System.Windows.Media.FontFamily("Consolas"),
		VerticalAlignment = VerticalAlignment.Center,
		Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
		MinWidth = 34.0,
		Text = "0:00"
	};

	private readonly Border _cancel = new Border
	{
		Width = 22.0,
		Height = 22.0,
		CornerRadius = new CornerRadius(11.0),
		Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(60, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
		Cursor = System.Windows.Input.Cursors.Hand,
		VerticalAlignment = VerticalAlignment.Center,
		ToolTip = Loc.T("Cancel (Esc)")
	};

	private readonly Canvas _bars = new Canvas
	{
		Width = 100.0,
		Height = 24.0,
		VerticalAlignment = VerticalAlignment.Center,
		Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
		ClipToBounds = true
	};

	private readonly System.Windows.Shapes.Rectangle[] _rects = new System.Windows.Shapes.Rectangle[20];

	private readonly float[] _hist = new float[20];

	private readonly DispatcherTimer _tick = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(33L, 0L)
	};

	private readonly Stopwatch _clock = new Stopwatch();

	private readonly Stopwatch _anim = Stopwatch.StartNew();

	private readonly Border _pill;

	private readonly StackPanel _root = new StackPanel
	{
		Orientation = System.Windows.Controls.Orientation.Vertical
	};

	private readonly TextBlock _previewText = new TextBlock
	{
		Foreground = System.Windows.Media.Brushes.White,
		FontSize = 13.0,
		TextWrapping = TextWrapping.Wrap,
		MaxWidth = 420.0
	};

	private readonly Border _previewBox = new Border
	{
		Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(232, 28, 28, 30)),
		CornerRadius = new CornerRadius(12.0),
		Padding = new Thickness(12.0, 8.0, 12.0, 8.0),
		HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
		Visibility = Visibility.Collapsed,
		IsHitTestVisible = false
	};

	/// <summary>Longest tail of the live preview that is shown.</summary>
	private const int PreviewChars = 180;

	private float _target;

	private float _smooth;

	private bool _meter;

	private int _showVersion;

	public static OverlayWindow? Instance { get; private set; }

	public event Action? CancelRequested;

	[DllImport("user32.dll")]
	private static extern int GetWindowLong(nint h, int i);

	[DllImport("user32.dll")]
	private static extern int SetWindowLong(nint h, int i, int v);

	[DllImport("user32.dll")]
	private static extern bool SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint flags);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	public OverlayWindow()
	{
		Instance = this;
		base.WindowStyle = WindowStyle.None;
		base.AllowsTransparency = true;
		base.Background = System.Windows.Media.Brushes.Transparent;
		base.Topmost = true;
		base.ShowInTaskbar = false;
		base.ShowActivated = false;
		base.Focusable = false;
		base.ResizeMode = ResizeMode.NoResize;
		base.SizeToContent = SizeToContent.WidthAndHeight;
		TextBlock child = new TextBlock
		{
			Text = "✕",
			Foreground = System.Windows.Media.Brushes.White,
			FontSize = 11.0,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		_cancel.Child = child;
		_cancel.MouseEnter += delegate
		{
			_cancel.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(110, byte.MaxValue, 90, 90));
		};
		_cancel.MouseLeave += delegate
		{
			_cancel.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(60, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		};
		_cancel.MouseLeftButtonUp += delegate(object _, MouseButtonEventArgs e)
		{
			e.Handled = true;
			OnCancelClicked();
		};
		for (int i = 0; i < 20; i++)
		{
			System.Windows.Shapes.Rectangle rectangle = new System.Windows.Shapes.Rectangle
			{
				Width = 3.0,
				Height = 3.0,
				RadiusX = 1.5,
				RadiusY = 1.5,
				Fill = System.Windows.Media.Brushes.White
			};
			Canvas.SetLeft(rectangle, i * 5);
			Canvas.SetTop(rectangle, 10.5);
			_rects[i] = rectangle;
			_bars.Children.Add(rectangle);
		}
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal
		};
		stackPanel.Children.Add(_cancel);
		stackPanel.Children.Add(_dot);
		stackPanel.Children.Add(_label);
		stackPanel.Children.Add(_bars);
		stackPanel.Children.Add(_timer);
		_pill = new Border
		{
			Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(240, 28, 28, 30)),
			BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(50, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(20.0),
			Padding = new Thickness(8.0, 6.0, 16.0, 6.0),
			Child = stackPanel,
			Effect = (PerformanceTuning.LowEnd ? null : new DropShadowEffect
			{
				BlurRadius = 14.0,
				Opacity = 0.45,
				ShadowDepth = 2.0
			}),
			Margin = new Thickness(14.0)
		};
		_pill.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
		_previewBox.Child = _previewText;
		_root.Children.Add(_previewBox);
		_root.Children.Add(_pill);
		base.Content = _root;
		_tick.Tick += delegate
		{
			Tick();
		};
		base.SourceInitialized += delegate
		{
			nint handle = new WindowInteropHelper(this).Handle;
			SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x8000000 | 0x80);
			HwndSource.FromHwnd(handle)?.AddHook(WndProc);
		};
	}

	private static nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		if (msg == 33)
		{
			handled = true;
			return 3;
		}
		return IntPtr.Zero;
	}

	private void OnCancelClicked()
	{
		this.CancelRequested?.Invoke();
		try
		{
			App.Instance.Pipeline.Cancel();
		}
		catch
		{
		}
	}

	public void ShowState(string text, System.Windows.Media.Brush dot, bool meter)
	{
		RecorderSettings current = RecorderSettings.Current;
		_label.Text = text;
		_label.Visibility = ((meter && !current.ShowModeName) ? Visibility.Collapsed : Visibility.Visible);
		_dot.Fill = dot;
		_cancel.Visibility = ((!current.ShowCancelButton) ? Visibility.Collapsed : Visibility.Visible);
		_bars.Visibility = ((!current.ShowVisualizer && meter) ? Visibility.Collapsed : Visibility.Visible);
		_timer.Visibility = ((!meter || !current.ShowTimer) ? Visibility.Collapsed : Visibility.Visible);
		_pill.Opacity = (double)Math.Clamp(current.OpacityPercent, 40, 100) / 100.0;
		if (!meter || !_meter)
		{
			ClearPreview();
		}
		ArrangePreview(current.Position == "top" || current.Position == "cursor");
		if (meter && !_meter)
		{
			_clock.Restart();
			Array.Clear(_hist);
			_smooth = 0f;
		}
		_meter = meter;
		System.Windows.Shapes.Rectangle[] rects = _rects;
		for (int i = 0; i < rects.Length; i++)
		{
			rects[i].Fill = (meter ? System.Windows.Media.Brushes.White : dot);
		}
		bool isVisible = base.IsVisible;
		int v = ++_showVersion;
		if (!isVisible)
		{
			base.Opacity = 0.0;
			Show();
		}
		Place();
		base.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)delegate
		{
			if (v == _showVersion)
			{
				Place();
			}
		});
		BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(120L, 0L)));
		if (!_tick.IsEnabled)
		{
			_tick.Interval = TimeSpan.FromMilliseconds(PerformanceTuning.OverlayFrameMs);
			_anim.Restart();
			_tick.Start();
		}
		Tick();
	}

	/// <summary>Shows the text recognised so far under (or above) the pill while recording.</summary>
	public void SetPreview(string text)
	{
		if (!_meter || !base.IsVisible)
		{
			return;
		}
		text = (text ?? "").Trim();
		if (text.Length == 0)
		{
			return;
		}
		if (text.Length > PreviewChars)
		{
			int num = text.IndexOf(' ', text.Length - PreviewChars);
			text = "\u2026" + text.Substring((num >= 0) ? (num + 1) : (text.Length - PreviewChars));
		}
		_previewText.Text = text;
		_previewBox.Visibility = Visibility.Visible;
		if (RecorderSettings.Current.Position == "cursor")
		{
			// Placed at the mouse when recording started; do not chase the cursor on every update.
			return;
		}
		int v = _showVersion;
		base.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)delegate
		{
			if (v == _showVersion)
			{
				Place();
			}
		});
	}

	private void ClearPreview()
	{
		_previewText.Text = "";
		_previewBox.Visibility = Visibility.Collapsed;
	}

	/// <summary>Keeps the pill where it was: the preview grows away from the screen edge.</summary>
	private void ArrangePreview(bool below)
	{
		int num = (below ? 1 : 0);
		if (_root.Children.IndexOf(_previewBox) != num)
		{
			_root.Children.Remove(_previewBox);
			_root.Children.Insert(num, _previewBox);
		}
		_previewBox.Margin = (below ? new Thickness(14.0, -6.0, 14.0, 14.0) : new Thickness(14.0, 14.0, 14.0, -6.0));
	}

	public void SetLevel(float level)
	{
		_target = Math.Clamp(level, 0f, 1f);
	}

	public void HideOverlay()
	{
		int v = ++_showVersion;
		_meter = false;
		_clock.Reset();
		if (!base.IsVisible)
		{
			_tick.Stop();
			return;
		}
		DoubleAnimation doubleAnimation = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(140L, 0L));
		doubleAnimation.Completed += delegate
		{
			if (v == _showVersion)
			{
				_tick.Stop();
				Hide();
			}
		};
		BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
	}

	public void Preview()
	{
		ShowState(Loc.T("Preview"), System.Windows.Media.Brushes.Tomato, meter: true);
		if (RecorderSettings.Current.LivePreview)
		{
			SetPreview(Loc.T("The text you dictate appears here while you speak."));
		}
		Stopwatch sw = Stopwatch.StartNew();
		DispatcherTimer t = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(40L, 0L)
		};
		t.Tick += delegate
		{
			double totalSeconds = sw.Elapsed.TotalSeconds;
			SetLevel((float)(0.45 + 0.4 * Math.Sin(totalSeconds * 7.0) * Math.Sin(totalSeconds * 2.3)));
			if (totalSeconds > 3.0)
			{
				t.Stop();
				HideOverlay();
			}
		};
		t.Start();
	}

	private void Tick()
	{
		if (_meter)
		{
			_smooth += (_target - _smooth) * 0.55f;
			_target *= 0.85f;
			Array.Copy(_hist, 1, _hist, 0, 19);
			_hist[19] = _smooth;
			TimeSpan elapsed = _clock.Elapsed;
			_timer.Text = $"{(int)elapsed.TotalMinutes}:{elapsed.Seconds:00}";
			_dot.Opacity = 0.65 + 0.35 * Math.Sin(_anim.Elapsed.TotalSeconds * 5.0);
		}
		else
		{
			_dot.Opacity = 1.0;
		}
		double totalSeconds = _anim.Elapsed.TotalSeconds;
		for (int i = 0; i < 20; i++)
		{
			double value = ((!_meter) ? (3.0 + 7.0 * (0.5 + 0.5 * Math.Sin((double)i * 0.55 - totalSeconds * 6.0))) : (3.0 + (double)(_hist[i] * 21f) * (0.75 + 0.25 * Math.Sin((double)i * 1.7 + totalSeconds * 9.0))));
			value = Math.Clamp(value, 3.0, 24.0);
			_rects[i].Height = value;
			Canvas.SetTop(_rects[i], (24.0 - value) / 2.0);
		}
	}

	private void Place()
	{
		try
		{
			RecorderSettings current = RecorderSettings.Current;
			UpdateLayout();
			nint h = new WindowInteropHelper(this).EnsureHandle();
			double dpiScaleX = VisualTreeHelper.GetDpi(this).DpiScaleX;
			int num = (int)Math.Ceiling(base.ActualWidth * dpiScaleX);
			int num2 = (int)Math.Ceiling(base.ActualHeight * dpiScaleX);
			System.Drawing.Point position = System.Windows.Forms.Cursor.Position;
			System.Drawing.Rectangle workingArea = (current.Screen switch
			{
				"cursor" => Screen.FromPoint(position), 
				"primary" => Screen.PrimaryScreen ?? Screen.AllScreens[0], 
				"index" => Screen.AllScreens[Math.Clamp(current.ScreenIndex, 0, Screen.AllScreens.Length - 1)], 
				_ => ScreenOfForeground() ?? Screen.FromPoint(position), 
			}).WorkingArea;
			int num3 = (int)((double)current.OffsetPx * dpiScaleX);
			string position2 = current.Position;
			int value;
			int num4;
			if (!(position2 == "top"))
			{
				if (position2 == "cursor")
				{
					value = position.X - num / 2;
					num4 = position.Y + (int)(22.0 * dpiScaleX);
					if (num4 + num2 > workingArea.Bottom)
					{
						num4 = position.Y - num2 - (int)(22.0 * dpiScaleX);
					}
				}
				else
				{
					value = workingArea.Left + (workingArea.Width - num) / 2;
					num4 = workingArea.Bottom - num2 - num3 + (int)(14.0 * dpiScaleX);
				}
			}
			else
			{
				value = workingArea.Left + (workingArea.Width - num) / 2;
				num4 = workingArea.Top + num3 - (int)(14.0 * dpiScaleX);
			}
			value = Math.Clamp(value, workingArea.Left, Math.Max(workingArea.Left, workingArea.Right - num));
			num4 = Math.Clamp(num4, workingArea.Top, Math.Max(workingArea.Top, workingArea.Bottom - num2));
			SetWindowPos(h, HWND_TOPMOST, value, num4, 0, 0, 17u);
		}
		catch
		{
		}
	}

	private static Screen? ScreenOfForeground()
	{
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow != IntPtr.Zero)
		{
			return Screen.FromHandle(foregroundWindow);
		}
		return null;
	}
}
