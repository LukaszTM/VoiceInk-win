using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace VoiceScr.Windows.Services;

public sealed class MediaController
{
	private const byte VK_MEDIA_PLAY_PAUSE = 179;

	private const uint KEYEVENTF_EXTENDEDKEY = 1u;

	private const uint KEYEVENTF_KEYUP = 2u;

	private int _session;

	private bool _pausedByUs;

	private string? _volDeviceId;

	private bool _mutedByUs;

	private float? _prevVolume;

	private float _setVolume;

	[DllImport("user32.dll")]
	private static extern void keybd_event(byte vk, byte scan, uint flags, nuint extra);

	public void Begin(AudioSettings s)
	{
		AudioSettings s2 = s;
		int session = ++_session;
		if (!s2.PauseMedia && s2.SystemAudio == "none")
		{
			return;
		}
		Task.Run(async delegate
		{
			await Task.Delay(220);
			if (session != _session)
			{
				return;
			}
			try
			{
				if (s2.PauseMedia && IsOtherAudioPlaying())
				{
					SendPlayPause();
					_pausedByUs = true;
				}
				if (s2.SystemAudio != "none")
				{
					ApplyVolume(s2);
				}
			}
			catch
			{
			}
		});
	}

	public void End(AudioSettings s)
	{
		AudioSettings s2 = s;
		int session = ++_session;
		if (!_pausedByUs && !_mutedByUs && !_prevVolume.HasValue)
		{
			return;
		}
		Task.Run(async delegate
		{
			if (s2.ResumeDelayMs > 0)
			{
				await Task.Delay(s2.ResumeDelayMs);
			}
			if (session != _session)
			{
				return;
			}
			try
			{
				RestoreVolume();
				if (_pausedByUs)
				{
					_pausedByUs = false;
					if (!IsOtherAudioPlaying())
					{
						SendPlayPause();
					}
				}
			}
			catch
			{
			}
		});
	}

	private static void SendPlayPause()
	{
		keybd_event(179, 0, 1u, UIntPtr.Zero);
		keybd_event(179, 0, 3u, UIntPtr.Zero);
	}

	private static bool IsOtherAudioPlaying()
	{
		try
		{
			using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
			using MMDevice mMDevice = mMDeviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
			AudioSessionManager audioSessionManager = mMDevice.AudioSessionManager;
			audioSessionManager.RefreshSessions();
			int processId = Environment.ProcessId;
			SessionCollection sessions = audioSessionManager.Sessions;
			for (int i = 0; i < sessions.Count; i++)
			{
				AudioSessionControl audioSessionControl = sessions[i];
				if (audioSessionControl.State == AudioSessionState.AudioSessionStateActive && !audioSessionControl.IsSystemSoundsSession && audioSessionControl.GetProcessID != processId && audioSessionControl.AudioMeterInformation.MasterPeakValue > 0.002f)
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private void ApplyVolume(AudioSettings s)
	{
		using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
		using MMDevice mMDevice = mMDeviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
		AudioEndpointVolume audioEndpointVolume = mMDevice.AudioEndpointVolume;
		_volDeviceId = mMDevice.ID;
		if (s.SystemAudio == "mute")
		{
			if (!audioEndpointVolume.Mute)
			{
				audioEndpointVolume.Mute = true;
				_mutedByUs = true;
			}
		}
		else if (s.SystemAudio == "lower")
		{
			float masterVolumeLevelScalar = audioEndpointVolume.MasterVolumeLevelScalar;
			float num = Math.Clamp((float)s.LowerToPercent / 100f, 0f, 1f);
			if (!(masterVolumeLevelScalar <= num))
			{
				_prevVolume = masterVolumeLevelScalar;
				_setVolume = num;
				audioEndpointVolume.MasterVolumeLevelScalar = num;
			}
		}
	}

	private void RestoreVolume()
	{
		if (!_mutedByUs && !_prevVolume.HasValue)
		{
			return;
		}
		using MMDeviceEnumerator mMDeviceEnumerator = new MMDeviceEnumerator();
		using MMDevice mMDevice = mMDeviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
		if (mMDevice.ID == _volDeviceId)
		{
			AudioEndpointVolume audioEndpointVolume = mMDevice.AudioEndpointVolume;
			if (_mutedByUs)
			{
				audioEndpointVolume.Mute = false;
			}
			if (_prevVolume.HasValue && Math.Abs(audioEndpointVolume.MasterVolumeLevelScalar - _setVolume) < 0.02f)
			{
				audioEndpointVolume.MasterVolumeLevelScalar = _prevVolume.Value;
			}
		}
		_mutedByUs = false;
		_prevVolume = null;
	}
}
