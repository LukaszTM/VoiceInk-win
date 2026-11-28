using System;
using System.IO;
using NAudio.Wave;

namespace VoiceInk.Windows.Services;

public static class AudioUtil
{
	public const int SampleRate = 16000;

	public static byte[] ToWav(float[] samples)
	{
		using MemoryStream memoryStream = new MemoryStream();
		using (WaveFileWriter waveFileWriter = new WaveFileWriter(memoryStream, new WaveFormat(16000, 16, 1)))
		{
			byte[] array = new byte[samples.Length * 2];
			for (int i = 0; i < samples.Length; i++)
			{
				short num = (short)Math.Clamp(samples[i] * 32767f, -32768f, 32767f);
				array[2 * i] = (byte)((uint)num & 0xFFu);
				array[2 * i + 1] = (byte)((uint)(num >> 8) & 0xFFu);
			}
			waveFileWriter.Write(array, 0, array.Length);
		}
		return memoryStream.ToArray();
	}

	public static byte[] ToPcm16(float[] samples)
	{
		byte[] array = new byte[samples.Length * 2];
		for (int i = 0; i < samples.Length; i++)
		{
			short num = (short)Math.Clamp(samples[i] * 32767f, -32768f, 32767f);
			array[2 * i] = (byte)((uint)num & 0xFFu);
			array[2 * i + 1] = (byte)((uint)(num >> 8) & 0xFFu);
		}
		return array;
	}

	public static float[] TrimSilence(float[] x, int padLeadMs = 250, int padTailMs = 350)
	{
		int num = 320;
		int num2 = x.Length / num;
		if (num2 < 10)
		{
			return x;
		}
		float[] array = new float[num2];
		for (int i = 0; i < num2; i++)
		{
			double num3 = 0.0;
			int num4 = i * num;
			for (int j = 0; j < num; j++)
			{
				num3 += (double)(x[num4 + j] * x[num4 + j]);
			}
			array[i] = (float)Math.Sqrt(num3 / (double)num);
		}
		float[] obj = (float[])array.Clone();
		Array.Sort(obj);
		float num5 = obj[num2 / 10];
		float num6 = obj[(int)((double)num2 * 0.95)];
		float num7 = Math.Max(0.006f, Math.Max(num5 * 3f, num6 * 0.06f));
		int num8 = -1;
		int num9 = -1;
		for (int k = 0; k < num2; k++)
		{
			if (array[k] > num7)
			{
				if (num8 < 0)
				{
					num8 = k;
				}
				num9 = k;
			}
		}
		if (num8 < 0)
		{
			return x;
		}
		int num10 = Math.Max(0, num8 * num - 16000 * padLeadMs / 1000);
		int num11 = Math.Min(x.Length, (num9 + 1) * num + 16000 * padTailMs / 1000);
		if (num11 - num10 >= x.Length - 3200)
		{
			return x;
		}
		float[] array2 = new float[num11 - num10];
		Array.Copy(x, num10, array2, 0, array2.Length);
		return array2;
	}
}
