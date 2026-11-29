using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public sealed class AudioService : IDisposable
{
	private const uint ES_CONTINUOUS = 2147483648u;

	private const uint ES_SYSTEM_REQUIRED = 1u;

	private const uint ES_DISPLAY_REQUIRED = 2u;

	private readonly AudioRecorder _rec = new AudioRecorder();

	private readonly MediaController _media = new MediaController();

	private readonly Dispatcher _ui;

	private readonly object _lock = new object();

	private readonly List<float> _samples = new List<float>();

	private readonly List<float> _ring = new List<float>();

	private const int RingMax = 32000;

	private bool _recording;

	private bool _testing;

	private bool _sleepHeld;

	private long _lastLevelPost;

	private string? _activeDeviceId;

	public bool IsRecording => _recording;

	public bool IsTesting => _testing;

	public string? ActiveDeviceName { get; private set; }

	public event Action<float>? Level;

	public event Action<float>? TestLevel;

	public event Action? DevicesChanged;

	public event Action<string>? Notice;

	[DllImport("kernel32.dll")]
	private static extern uint SetThreadExecutionState(uint flags);

	public AudioService()
	{
		_ui = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
		_rec.Chunk += OnChunk;
		_rec.Level += OnLevel;
		_rec.Stopped += delegate(Exception? ex)
		{
			Exception ex2 = ex;
			_ui.BeginInvoke((Action)delegate
			{
				OnCaptureLost(ex2);
			});
		};
		AudioDevices.DevicesChanged += delegate
		{
			_ui.BeginInvoke(new Action(OnDevicesChanged));
		};
		AudioDevices.StartWatching();
		ApplySettings();
	}

	public void ApplySettings()
	{
		AudioSettings current = AudioSettings.Current;
		_rec.GainLinear = Math.Pow(10.0, current.InputGainDb / 20.0);
		_rec.Channel = current.Channel;
		if (_recording || _testing)
		{
			if (_rec.IsRunning)
			{
				RestartCapture(announce: false);
			}
			return;
		}
		if (current.KeepMicWarm)
		{
			try
			{
				StartCapture();
				return;
			}
			catch
			{
				return;
			}
		}
		_rec.Stop();
		lock (_lock)
		{
			_ring.Clear();
		}
	}

	private void StartCapture()
	{
		AudioSettings current = AudioSettings.Current;
		bool fellBack;
		MMDevice mMDevice = AudioDevices.Resolve(current, out fellBack);
		if (mMDevice == null)
		{
			throw new InvalidOperationException(Loc.T("No microphone found."));
		}
		if (_rec.IsRunning && _rec.DeviceId == mMDevice.ID)
		{
			mMDevice.Dispose();
			return;
		}
		if (fellBack)
		{
			this.Notice?.Invoke(Loc.F("Preferred microphone unavailable, using {0}", mMDevice.FriendlyName));
		}
		_rec.GainLinear = Math.Pow(10.0, current.InputGainDb / 20.0);
		_rec.Channel = current.Channel;
		string friendlyName = mMDevice.FriendlyName;
		_rec.Start(mMDevice);
		_activeDeviceId = _rec.DeviceId;
		ActiveDeviceName = friendlyName;
	}

	private void RestartCapture(bool announce)
	{
		try
		{
			_rec.Stop();
			string activeDeviceName = ActiveDeviceName;
			StartCapture();
			if (announce && activeDeviceName != ActiveDeviceName)
			{
				Raise(this.Notice, Loc.F("Switched microphone to {0}", ActiveDeviceName));
			}
		}
		catch (Exception ex)
		{
			Raise(this.Notice, Loc.T("Microphone unavailable: ") + ex.Message);
		}
	}

	private static void Raise(Action<string>? a, string m)
	{
		try
		{
			a?.Invoke(m);
		}
		catch
		{
		}
	}

	private void OnDevicesChanged()
	{
		this.DevicesChanged?.Invoke();
		if (!_rec.IsRunning)
		{
			return;
		}
		bool fellBack;
		using MMDevice mMDevice = AudioDevices.Resolve(AudioSettings.Current, out fellBack);
		if (mMDevice != null && mMDevice.ID != _rec.DeviceId)
		{
			RestartCapture(announce: true);
		}
	}

	private void OnCaptureLost(Exception? ex)
	{
		if (_recording || _testing || AudioSettings.Current.KeepMicWarm)
		{
			RestartCapture(announce: true);
		}
	}

	public void Start(ResolvedConfig cfg)
	{
		if (_recording)
		{
			return;
		}
		AudioSettings current = AudioSettings.Current;
		try
		{
			int num = (current.KeepMicWarm ? (Math.Clamp(current.PreRollMs, 0, 2000) * 16) : 0);
			lock (_lock)
			{
				_samples.Clear();
				if (num > 0 && _rec.IsRunning)
				{
					int num2 = Math.Min(num, _ring.Count);
					_samples.AddRange(_ring.GetRange(_ring.Count - num2, num2));
				}
			}
			if (!_rec.IsRunning)
			{
				StartCapture();
			}
			_recording = true;
			_testing = false;
			if (current.PreventSleep)
			{
				HoldAwake();
			}
			SoundManager.PlayStartIfEnabled();
			_media.Begin(current);
		}
		catch
		{
			_recording = false;
			ReleaseAwake();
			if (!current.KeepMicWarm)
			{
				_rec.Stop();
			}
			throw;
		}
	}

	/// <summary>Copy of the last <paramref name="maxSamples"/> samples of the recording in progress.</summary>
	public float[] Snapshot(int maxSamples)
	{
		if (!_recording)
		{
			return Array.Empty<float>();
		}
		lock (_lock)
		{
			int num = Math.Min(maxSamples, _samples.Count);
			return _samples.GetRange(_samples.Count - num, num).ToArray();
		}
	}

	public float[] Stop()
	{
		if (!_recording)
		{
			return Array.Empty<float>();
		}
		AudioSettings current = AudioSettings.Current;
		_recording = false;
		float[] result;
		lock (_lock)
		{
			result = _samples.ToArray();
			_samples.Clear();
		}
		if (!current.KeepMicWarm && !_testing)
		{
			_rec.Stop();
		}
		ReleaseAwake();
		SoundManager.PlayStopIfEnabled();
		_media.End(current);
		return result;
	}

	public void StartTest()
	{
		if (_recording)
		{
			return;
		}
		_testing = true;
		try
		{
			StartCapture();
		}
		catch
		{
			_testing = false;
			throw;
		}
	}

	public void StopTest()
	{
		if (_testing)
		{
			_testing = false;
			if (!_recording && !AudioSettings.Current.KeepMicWarm)
			{
				_rec.Stop();
			}
		}
	}

	private void OnChunk(float[] c)
	{
		lock (_lock)
		{
			if (_recording)
			{
				_samples.AddRange(c);
			}
			if (AudioSettings.Current.KeepMicWarm)
			{
				_ring.AddRange(c);
				if (_ring.Count > 32000)
				{
					_ring.RemoveRange(0, _ring.Count - 32000);
				}
			}
		}
	}

	private void OnLevel(float l)
	{
		bool rec = _recording;
		bool testing = _testing;
		if (!rec && !testing)
		{
			return;
		}
		long timestamp = Stopwatch.GetTimestamp();
		if ((timestamp - _lastLevelPost) * 1000 / Stopwatch.Frequency < 30)
		{
			return;
		}
		_lastLevelPost = timestamp;
		_ui.BeginInvoke((Action)delegate
		{
			if (rec)
			{
				this.Level?.Invoke(l);
			}
			else
			{
				this.TestLevel?.Invoke(l);
			}
		});
	}

	private void HoldAwake()
	{
		if (!_sleepHeld)
		{
			SetThreadExecutionState(2147483651u);
			_sleepHeld = true;
		}
	}

	private void ReleaseAwake()
	{
		if (_sleepHeld)
		{
			SetThreadExecutionState(2147483648u);
			_sleepHeld = false;
		}
	}

	public void Dispose()
	{
		_recording = false;
		_testing = false;
		ReleaseAwake();
		_rec.Dispose();
	}
}
