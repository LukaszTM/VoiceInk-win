using System;
using System.Collections.Generic;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace VoiceScr.Windows.Services;

public sealed class AudioRecorder : IDisposable
{
	private WasapiCapture? _cap;

	private MMDevice? _dev;

	private readonly object _lock = new object();

	private int _srcRate;

	private int _channels;

	private int _bits;

	private bool _float;

	private double _ratio;

	private double _pos;

	private double _cellEnd;

	private double _acc;

	private readonly List<float> _out = new List<float>(4096);

	public double GainLinear { get; set; } = 1.0;


	public string Channel { get; set; } = "mix";


	public bool IsRunning => _cap != null;

	public string? DeviceId { get; private set; }

	public event Action<float[]>? Chunk;

	public event Action<float>? Level;

	public event Action<Exception?>? Stopped;

	public void Start(MMDevice device)
	{
		Stop();
		WasapiCapture wasapiCapture = new WasapiCapture(device, useEventSync: false, 50);
		WaveFormat waveFormat = wasapiCapture.WaveFormat;
		_srcRate = waveFormat.SampleRate;
		_channels = Math.Max(1, waveFormat.Channels);
		_bits = waveFormat.BitsPerSample;
		_float = waveFormat.Encoding == WaveFormatEncoding.IeeeFloat || (waveFormat is WaveFormatExtensible waveFormatExtensible && waveFormatExtensible.SubFormat == AudioMediaSubtypes.MEDIASUBTYPE_IEEE_FLOAT);
		_ratio = (double)_srcRate / 16000.0;
		_pos = 0.0;
		_cellEnd = _ratio;
		_acc = 0.0;
		DeviceId = device.ID;
		_dev = device;
		wasapiCapture.DataAvailable += OnData;
		wasapiCapture.RecordingStopped += delegate(object? s, StoppedEventArgs e)
		{
			if (s == _cap)
			{
				_cap = null;
				try
				{
					_dev?.Dispose();
				}
				catch
				{
				}
				_dev = null;
				this.Stopped?.Invoke(e.Exception ?? new InvalidOperationException("Audio device stopped"));
			}
		};
		_cap = wasapiCapture;
		try
		{
			wasapiCapture.StartRecording();
		}
		catch
		{
			_cap = null;
			try
			{
				wasapiCapture.Dispose();
			}
			catch
			{
			}
			try
			{
				_dev?.Dispose();
			}
			catch
			{
			}
			_dev = null;
			throw;
		}
	}

	public void Stop()
	{
		WasapiCapture cap = _cap;
		_cap = null;
		if (cap != null)
		{
			try
			{
				cap.DataAvailable -= OnData;
				cap.StopRecording();
			}
			catch
			{
			}
			try
			{
				cap.Dispose();
			}
			catch
			{
			}
			try
			{
				_dev?.Dispose();
			}
			catch
			{
			}
			_dev = null;
		}
	}

	private float ReadSample(byte[] b, int offset)
	{
		if (_float)
		{
			return BitConverter.ToSingle(b, offset);
		}
		return _bits switch
		{
			16 => (float)BitConverter.ToInt16(b, offset) / 32768f, 
			24 => (float)(((b[offset] << 8) | (b[offset + 1] << 16) | (b[offset + 2] << 24)) >> 8) / 8388608f, 
			32 => (float)BitConverter.ToInt32(b, offset) / 2.1474836E+09f, 
			8 => (float)(b[offset] - 128) / 128f, 
			_ => 0f, 
		};
	}

	private void OnData(object? sender, WaveInEventArgs e)
	{
		try
		{
			int num = Math.Max(1, _bits / 8);
			int num2 = num * _channels;
			int num3 = e.BytesRecorded / num2;
			if (num3 <= 0)
			{
				return;
			}
			double gainLinear = GainLinear;
			string channel = Channel;
			double num4 = 0.0;
			_out.Clear();
			for (int i = 0; i < num3; i++)
			{
				int num5 = i * num2;
				float num6;
				if (_channels == 1)
				{
					num6 = ReadSample(e.Buffer, num5);
				}
				else if (channel == "left")
				{
					num6 = ReadSample(e.Buffer, num5);
				}
				else if (channel == "right")
				{
					num6 = ReadSample(e.Buffer, num5 + num);
				}
				else
				{
					float num7 = 0f;
					for (int j = 0; j < _channels; j++)
					{
						num7 += ReadSample(e.Buffer, num5 + j * num);
					}
					num6 = num7 / (float)_channels;
				}
				num6 = (float)Math.Clamp((double)num6 * gainLinear, -1.0, 1.0);
				double num8 = _pos;
				double num9 = _pos + 1.0;
				while (num8 < num9 - 1E-12)
				{
					double num10 = Math.Min(num9, _cellEnd);
					_acc += (double)num6 * (num10 - num8);
					num8 = num10;
					if (num10 >= _cellEnd - 1E-12)
					{
						float num11 = (float)(_acc / _ratio);
						_out.Add(num11);
						num4 += (double)(num11 * num11);
						_acc = 0.0;
						_cellEnd += _ratio;
					}
				}
				_pos = num9;
			}
			if (_pos > 1000000000.0)
			{
				_cellEnd -= _pos;
				_pos = 0.0;
			}
			if (_out.Count != 0)
			{
				float[] array = _out.ToArray();
				double num12 = Math.Sqrt(num4 / (double)array.Length);
				double num13 = ((num12 > 1E-06) ? (20.0 * Math.Log10(num12)) : (-90.0));
				this.Level?.Invoke((float)Math.Clamp((num13 + 48.0) / 48.0, 0.0, 1.0));
				this.Chunk?.Invoke(array);
			}
		}
		catch
		{
		}
	}

	public void Dispose()
	{
		Stop();
	}
}
