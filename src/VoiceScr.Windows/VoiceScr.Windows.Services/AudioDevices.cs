using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NAudio.CoreAudioApi;

namespace VoiceScr.Windows.Services;

public static class AudioDevices
{
	private static readonly MMDeviceEnumerator Enumerator = new MMDeviceEnumerator();

	private static Timer? _poll;

	private static string _sig = "";

	public static event Action? DevicesChanged;

	public static void StartWatching()
	{
		if (_poll != null)
		{
			return;
		}
		_sig = Signature();
		_poll = new Timer(delegate
		{
			string text = Signature();
			if (text == _sig)
			{
				return;
			}
			_sig = text;
			try
			{
				AudioDevices.DevicesChanged?.Invoke();
			}
			catch
			{
			}
		}, null, 1500, 1500);
	}

	private static string Signature()
	{
		return string.Join("|", from d in ListCapture()
			select (d.IsDefault ? "*" : "") + d.Id);
	}

	public static List<AudioDeviceInfo> ListCapture()
	{
		List<AudioDeviceInfo> list = new List<AudioDeviceInfo>();
		try
		{
			string text = null;
			try
			{
				using MMDevice mMDevice = Enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console);
				text = mMDevice.ID;
			}
			catch
			{
			}
			foreach (MMDevice item in Enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
			{
				using (item)
				{
					list.Add(new AudioDeviceInfo(item.ID, item.FriendlyName, item.ID == text));
				}
			}
		}
		catch
		{
		}
		return list;
	}

	public static MMDevice? Default()
	{
		try
		{
			return Enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Console);
		}
		catch
		{
			return null;
		}
	}

	public static MMDevice? ById(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}
		try
		{
			MMDevice device = Enumerator.GetDevice(id);
			if (device.State == DeviceState.Active)
			{
				return device;
			}
			device.Dispose();
		}
		catch
		{
		}
		return null;
	}

	public static MMDevice? Resolve(AudioSettings s, out bool fellBack)
	{
		fellBack = false;
		MMDevice mMDevice = null;
		string deviceMode = s.DeviceMode;
		if (!(deviceMode == "custom"))
		{
			if (deviceMode == "priority")
			{
				foreach (AudioDevicePref item in s.Priority)
				{
					mMDevice = ById(item.Id);
					if (mMDevice != null)
					{
						break;
					}
				}
				if (mMDevice == null)
				{
					fellBack = s.Priority.Count > 0;
				}
			}
		}
		else
		{
			mMDevice = ById(s.DeviceId);
			if (mMDevice == null)
			{
				fellBack = true;
			}
		}
		return mMDevice ?? Default();
	}
}
