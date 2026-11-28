using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NAudio.Wave;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public sealed class HistoryAudioPlayer
{
	private readonly Button _play;

	private readonly Button _stop;

	private readonly Slider _pos = new Slider
	{
		Minimum = 0.0,
		Maximum = 1.0,
		Width = 320.0,
		Margin = new Thickness(8.0, 0.0, 8.0, 0.0),
		VerticalAlignment = VerticalAlignment.Center
	};

	private readonly TextBlock _time = UiKit.Muted("0:00 / 0:00");

	private readonly TextBlock _none = UiKit.Muted("No audio saved for this recording.");

	private readonly DispatcherTimer _timer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(200L, 0L)
	};

	private WaveOutEvent? _out;

	private AudioFileReader? _reader;

	private bool _seeking;

	private string? _path;

	public StackPanel Root { get; } = new StackPanel
	{
		Orientation = Orientation.Vertical
	};


	public HistoryAudioPlayer()
	{
		_play = UiKit.Btn("Play", Toggle, primary: true);
		_stop = UiKit.Btn("Stop", Stop);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
		};
		stackPanel.Children.Add(_play);
		stackPanel.Children.Add(_stop);
		stackPanel.Children.Add(_pos);
		stackPanel.Children.Add(_time);
		Root.Children.Add(stackPanel);
		Root.Children.Add(_none);
		_timer.Tick += delegate
		{
			Tick();
		};
		_pos.PreviewMouseLeftButtonDown += delegate
		{
			_seeking = true;
		};
		_pos.PreviewMouseLeftButtonUp += delegate
		{
			if (_reader != null)
			{
				_reader.CurrentTime = TimeSpan.FromSeconds(_pos.Value);
			}
			_seeking = false;
		};
	}

	public void Load(string? path)
	{
		Stop();
		_path = path;
		Root.Children[0].Visibility = ((path == null) ? Visibility.Collapsed : Visibility.Visible);
		_none.Visibility = ((path != null) ? Visibility.Collapsed : Visibility.Visible);
		if (path == null)
		{
			return;
		}
		try
		{
			using AudioFileReader audioFileReader = new AudioFileReader(path);
			_pos.Maximum = Math.Max(0.1, audioFileReader.TotalTime.TotalSeconds);
			_time.Text = "0:00 / " + Fmt(audioFileReader.TotalTime.TotalSeconds);
		}
		catch
		{
		}
	}

	private void Toggle()
	{
		if (_path == null)
		{
			return;
		}
		try
		{
			if (_out != null && _out.PlaybackState == PlaybackState.Playing)
			{
				_out.Pause();
				_play.Content = Loc.T("Play");
				return;
			}
			if (_out != null && _out.PlaybackState == PlaybackState.Paused)
			{
				_out.Play();
				_play.Content = Loc.T("Pause");
				return;
			}
			_reader = new AudioFileReader(_path);
			_out = new WaveOutEvent();
			_out.Init(_reader);
			_out.PlaybackStopped += delegate
			{
				Root.Dispatcher.BeginInvoke((Action)delegate
				{
					if (_reader != null && _reader.CurrentTime >= _reader.TotalTime - TimeSpan.FromMilliseconds(300L, 0L))
					{
						Stop();
					}
				});
			};
			_out.Play();
			_play.Content = Loc.T("Pause");
			_timer.Start();
		}
		catch (Exception ex)
		{
			UiKit.Error(Loc.F("Cannot play audio: {0}", ex.Message));
			Stop();
		}
	}

	private void Tick()
	{
		if (_reader != null)
		{
			double totalSeconds = _reader.CurrentTime.TotalSeconds;
			if (!_seeking)
			{
				_pos.Value = Math.Min(_pos.Maximum, totalSeconds);
			}
			_time.Text = Fmt(totalSeconds) + " / " + Fmt(_reader.TotalTime.TotalSeconds);
		}
	}

	public void Stop()
	{
		_timer.Stop();
		try
		{
			_out?.Stop();
		}
		catch
		{
		}
		_out?.Dispose();
		_out = null;
		_reader?.Dispose();
		_reader = null;
		_play.Content = Loc.T("Play");
		_pos.Value = 0.0;
	}

	private static string Fmt(double s)
	{
		return $"{(int)s / 60}:{(int)s % 60:00}";
	}
}
