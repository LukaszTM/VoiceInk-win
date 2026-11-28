using System;
using System.Collections.Generic;
using System.IO;
using NAudio.Wave;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class SoundManager
{
	private sealed class ArrayProvider : ISampleProvider
	{
		private readonly float[] _d;

		private readonly float _v;

		private int _p;

		public WaveFormat WaveFormat { get; }

		public ArrayProvider(float[] d, float v)
		{
			_d = d;
			_v = v;
			WaveFormat = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);
		}

		public int Read(Span<float> buffer)
		{
			int num = Math.Min(buffer.Length, _d.Length - _p);
			for (int i = 0; i < num; i++)
			{
				buffer[i] = _d[_p + i] * _v;
			}
			_p += num;
			return num;
		}
	}

	public static readonly (string Id, string Name)[] BuiltIns = new(string, string)[6]
	{
		("rise", "Rise"),
		("fall", "Fall"),
		("pop", "Pop"),
		("tick", "Tick"),
		("chime", "Chime"),
		("double", "Double beep")
	};

	private static readonly Dictionary<string, float[]> Cache = new Dictionary<string, float[]>();

	private static readonly List<IDisposable> Live = new List<IDisposable>();

	private const int Rate = 44100;

	public static string SoundsDir => Path.Combine(AppSettings.Dir, "Sounds");

	private static bool Enabled => App.Instance?.Settings.SoundFeedback ?? true;

	public static void PlayStart()
	{
		Play(AudioSettings.Current.StartSound);
	}

	public static void PlayStop()
	{
		Play(AudioSettings.Current.StopSound);
	}

	public static void PlayStartIfEnabled()
	{
		if (Enabled)
		{
			PlayStart();
		}
	}

	public static void PlayStopIfEnabled()
	{
		if (Enabled)
		{
			PlayStop();
		}
	}

	public static void Play(SoundChoice c)
	{
		if (c.Kind == "none")
		{
			return;
		}
		try
		{
			float num = (float)Math.Pow((double)Math.Clamp(AudioSettings.Current.SoundVolume, 0, 100) / 100.0, 2.0);
			IDisposable reader = null;
			ISampleProvider sampleProvider = (ISampleProvider)((!(c.Kind == "custom") || !File.Exists(c.Path)) ? ((object)new ArrayProvider(Synth((c.Kind == "builtin") ? c.Name : "rise"), num)) : ((object)(reader = new AudioFileReader(c.Path)
			{
				Volume = num
			})));
			WaveOutEvent wo = new WaveOutEvent();
			wo.Init(sampleProvider);
			lock (Live)
			{
				Live.Add(wo);
				if (reader != null)
				{
					Live.Add(reader);
				}
			}
			wo.PlaybackStopped += delegate
			{
				lock (Live)
				{
					Live.Remove(wo);
					if (reader != null)
					{
						Live.Remove(reader);
					}
				}
				try
				{
					wo.Dispose();
					reader?.Dispose();
				}
				catch
				{
				}
			};
			wo.Play();
		}
		catch
		{
		}
	}

	public static string Import(string path, string tag)
	{
		using (AudioFileReader audioFileReader = new AudioFileReader(path))
		{
			if (audioFileReader.TotalTime > TimeSpan.FromSeconds(15L))
			{
				throw new InvalidOperationException(Loc.T("Sound is longer than 15 seconds."));
			}
		}
		Directory.CreateDirectory(SoundsDir);
		string text = Path.Combine(SoundsDir, tag + Path.GetExtension(path));
		File.Copy(path, text, overwrite: true);
		return text;
	}

	private static float[] Synth(string id)
	{
		lock (Cache)
		{
			if (Cache.TryGetValue(id, out float[] value))
			{
				return value;
			}
			(double, int, int, double)[] array = id switch
			{
				"rise" => new(double, int, int, double)[2]
				{
					(659.25, 0, 110, 0.5),
					(880.0, 90, 160, 0.5)
				}, 
				"fall" => new(double, int, int, double)[2]
				{
					(880.0, 0, 110, 0.5),
					(587.33, 90, 170, 0.5)
				}, 
				"pop" => new(double, int, int, double)[2]
				{
					(420.0, 0, 70, 0.7),
					(840.0, 0, 50, 0.3)
				}, 
				"tick" => new(double, int, int, double)[1] { (1800.0, 0, 35, 0.6) }, 
				"chime" => new(double, int, int, double)[2]
				{
					(1046.5, 0, 350, 0.45),
					(1568.0, 0, 350, 0.25)
				}, 
				"double" => new(double, int, int, double)[2]
				{
					(784.0, 0, 70, 0.5),
					(784.0, 110, 70, 0.5)
				}, 
				_ => new(double, int, int, double)[1] { (660.0, 0, 120, 0.5) }, 
			};
			int num = 0;
			(double, int, int, double)[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				(double, int, int, double) tuple = array2[i];
				num = Math.Max(num, tuple.Item2 + tuple.Item3);
			}
			float[] array3 = new float[(num + 40) * 44100 / 1000];
			array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				(double, int, int, double) tuple2 = array2[i];
				int num2 = tuple2.Item2 * 44100 / 1000;
				int num3 = tuple2.Item3 * 44100 / 1000;
				for (int j = 0; j < num3 && num2 + j < array3.Length; j++)
				{
					double num4 = (double)j / 44100.0;
					double num5 = Math.Min(1.0, (double)j / 176.4) * Math.Exp(-5.0 * (double)j / (double)num3);
					array3[num2 + j] += (float)(Math.Sin(Math.PI * 2.0 * tuple2.Item1 * num4) * num5 * tuple2.Item4);
				}
			}
			Cache[id] = array3;
			return array3;
		}
	}
}
