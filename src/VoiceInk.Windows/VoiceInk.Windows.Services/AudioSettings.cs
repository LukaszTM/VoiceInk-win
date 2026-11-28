using System.Collections.Generic;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public sealed class AudioSettings
{
	private static AudioSettings? _cur;

	public string DeviceMode { get; set; } = "default";


	public string DeviceId { get; set; } = "";


	public string DeviceName { get; set; } = "";


	public List<AudioDevicePref> Priority { get; set; } = new List<AudioDevicePref>();


	public double InputGainDb { get; set; }

	public string Channel { get; set; } = "mix";


	public bool KeepMicWarm { get; set; }

	public int PreRollMs { get; set; } = 300;


	public bool PauseMedia { get; set; }

	public string SystemAudio { get; set; } = "none";


	public int LowerToPercent { get; set; } = 20;


	public int ResumeDelayMs { get; set; } = 300;


	public bool PreventSleep { get; set; } = true;


	public SoundChoice StartSound { get; set; } = new SoundChoice
	{
		Kind = "builtin",
		Name = "rise"
	};


	public SoundChoice StopSound { get; set; } = new SoundChoice
	{
		Kind = "builtin",
		Name = "fall"
	};


	public int SoundVolume { get; set; } = 60;


	public static AudioSettings Current => _cur ?? (_cur = JsonStore.Load<AudioSettings>("audio"));

	public static void Reload()
	{
		_cur = null;
	}

	public void Save()
	{
		try
		{
			JsonStore.Save("audio", this);
		}
		catch
		{
		}
	}
}
