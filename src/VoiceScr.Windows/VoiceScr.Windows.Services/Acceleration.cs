using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using VoiceScr.Windows.Core;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace VoiceScr.Windows.Services;

/// <summary>Stored choice between the graphics card and the processor for local models.</summary>
public sealed class AccelerationSettings
{
	private static AccelerationSettings? _cur;

	/// <summary>"auto" (measure and use the faster one), "gpu" or "cpu".</summary>
	public string Mode { get; set; } = "auto";

	/// <summary>Result of the measurement per model file: "gpu" or "cpu".</summary>
	public Dictionary<string, string> Measured { get; set; } = new Dictionary<string, string>();

	/// <summary>Measured seconds per model file, for the status line: "gpu;cpu".</summary>
	public Dictionary<string, string> Timings { get; set; } = new Dictionary<string, string>();

	/// <summary>Set when the app did not survive an attempt to use the graphics card.</summary>
	public bool GpuFailed { get; set; }

	public static AccelerationSettings Current => _cur ?? (_cur = JsonStore.Load<AccelerationSettings>("acceleration"));

	public void Save()
	{
		try
		{
			JsonStore.Save("acceleration", this);
		}
		catch
		{
		}
	}
}

/// <summary>
/// Decides whether whisper.cpp runs on the graphics card (Vulkan) or on the
/// processor. Integrated graphics are sometimes faster and sometimes slower
/// than the processor, and old drivers can crash, so "auto" measures both once
/// per model and falls back to the processor after a failed attempt.
/// </summary>
public static class Acceleration
{
	private static bool _cpuLibraryForced;

	private static bool _gpuProven;

	private static string MarkerPath => Path.Combine(AppSettings.Dir, "gpu-probe.pending");

	public static bool GpuRuntimeLoaded
	{
		get
		{
			RuntimeLibrary? loadedLibrary = RuntimeOptions.LoadedLibrary;
			return loadedLibrary == RuntimeLibrary.Vulkan || loadedLibrary == RuntimeLibrary.Cuda || loadedLibrary == RuntimeLibrary.Cuda12;
		}
	}

	/// <summary>True when the graphics card was requested but only the processor library is loaded until restart.</summary>
	public static bool RestartNeeded => _cpuLibraryForced && !WantsCpu;

	private static bool WantsCpu
	{
		get
		{
			AccelerationSettings current = AccelerationSettings.Current;
			return current.Mode == "cpu" || (current.Mode != "gpu" && current.GpuFailed);
		}
	}

	/// <summary>Call once at startup, before the first model is loaded.</summary>
	public static void Init()
	{
		try
		{
			AccelerationSettings current = AccelerationSettings.Current;
			if (File.Exists(MarkerPath))
			{
				// The previous run started using the graphics card and never finished: crash or hang.
				current.GpuFailed = true;
				current.Mode = "auto";
				current.Save();
				File.Delete(MarkerPath);
			}
			if (WantsCpu)
			{
				RuntimeOptions.RuntimeLibraryOrder = new List<RuntimeLibrary>
				{
					RuntimeLibrary.Cpu,
					RuntimeLibrary.CpuNoAvx
				};
				_cpuLibraryForced = true;
			}
		}
		catch
		{
		}
	}

	public static void SetMode(string mode)
	{
		AccelerationSettings current = AccelerationSettings.Current;
		current.Mode = mode;
		if (mode == "gpu")
		{
			current.GpuFailed = false;
		}
		current.Save();
		// Not on the UI thread: a measurement in progress holds the model for several seconds.
		Task.Run(delegate
		{
			TranscriptionService.UnloadLocal();
		});
	}

	/// <summary>Forget measurements, e.g. after a driver update.</summary>
	public static void ResetMeasurements()
	{
		AccelerationSettings current = AccelerationSettings.Current;
		current.Measured.Clear();
		current.Timings.Clear();
		current.GpuFailed = false;
		current.Save();
		// Not on the UI thread: a measurement in progress holds the model for several seconds.
		Task.Run(delegate
		{
			TranscriptionService.UnloadLocal();
		});
	}

	public static string Status(string? modelId)
	{
		AccelerationSettings current = AccelerationSettings.Current;
		if (RestartNeeded)
		{
			return Loc.T("Restart VoiceScr to use the graphics card.");
		}
		if (current.Mode != "gpu" && current.GpuFailed)
		{
			return Loc.T("The graphics card failed last time, so the processor is used. Choose Graphics card to try again.");
		}
		if (current.Mode == "cpu")
		{
			return Loc.T("Using the processor.");
		}
		if (RuntimeOptions.LoadedLibrary.HasValue && !GpuRuntimeLoaded)
		{
			return Loc.T("No usable graphics card driver (Vulkan) was found, so the processor is used.");
		}
		if (current.Mode == "gpu")
		{
			return Loc.T("Using the graphics card.");
		}
		string key = Path.GetFileName(ModelManager.PathFor(string.IsNullOrEmpty(modelId) ? "ggml-base" : modelId));
		if (current.Measured.TryGetValue(key, out string value) && current.Timings.TryGetValue(key, out string value2))
		{
			string[] array = value2.Split(';');
			return Loc.F((value == "gpu") ? "Measured for the default model: graphics card {0} s, processor {1} s. Using the graphics card." : "Measured for the default model: graphics card {0} s, processor {1} s. Using the processor.", array[0], (array.Length > 1) ? array[1] : "?");
		}
		return Loc.T("The graphics card and the processor are compared the first time a model is loaded.");
	}

	/// <summary>Loads the model on the device chosen by the settings, measuring first when needed.</summary>
	public static async Task<WhisperFactory> CreateFactoryAsync(string path)
	{
		AccelerationSettings s = AccelerationSettings.Current;
		if (WantsCpu || _cpuLibraryForced)
		{
			return Load(path, gpu: false);
		}
		string key = Path.GetFileName(path);
		if (s.Mode != "gpu" && s.Measured.TryGetValue(key, out string value) && value == "cpu")
		{
			return Load(path, gpu: false);
		}
		bool measure = s.Mode != "gpu" && !s.Measured.ContainsKey(key);
		if (_gpuProven && !measure)
		{
			return Load(path, gpu: true);
		}
		// First use of the graphics card in this run: leave a marker so a crash or hang is noticed next time.
		WhisperFactory gpu;
		double gpuSecs;
		try
		{
			Directory.CreateDirectory(AppSettings.Dir);
			File.WriteAllText(MarkerPath, key);
			gpu = Load(path, gpu: true);
			try
			{
				if (!GpuRuntimeLoaded)
				{
					// Only the processor library could be loaded; nothing to compare.
					return gpu;
				}
				await ProbeAsync(gpu);
				gpuSecs = await ProbeAsync(gpu);
				_gpuProven = true;
			}
			catch
			{
				gpu.Dispose();
				throw;
			}
		}
		catch
		{
			// Blame the graphics card only if the same model does load on the processor.
			WhisperFactory result = Load(path, gpu: false);
			s.GpuFailed = true;
			s.Save();
			return result;
		}
		finally
		{
			try
			{
				File.Delete(MarkerPath);
			}
			catch
			{
			}
		}
		if (!measure)
		{
			return gpu;
		}
		gpu.Dispose();
		WhisperFactory cpu = Load(path, gpu: false);
		double cpuSecs;
		try
		{
			await ProbeAsync(cpu);
			cpuSecs = await ProbeAsync(cpu);
		}
		catch
		{
			return cpu;
		}
		// The graphics card has to win clearly; otherwise the processor is the safer choice.
		bool useGpu = gpuSecs < cpuSecs * 0.9;
		s.Measured[key] = (useGpu ? "gpu" : "cpu");
		s.Timings[key] = gpuSecs.ToString("0.0") + ";" + cpuSecs.ToString("0.0");
		s.Save();
		if (!useGpu)
		{
			return cpu;
		}
		cpu.Dispose();
		return Load(path, gpu: true);
	}

	private static WhisperFactory Load(string path, bool gpu)
	{
		WhisperFactoryOptions options = new WhisperFactoryOptions();
		options.UseGpu = gpu;
		return WhisperFactory.FromPath(path, options);
	}

	/// <summary>Seconds needed to transcribe two seconds of faint noise.</summary>
	private static async Task<double> ProbeAsync(WhisperFactory factory)
	{
		Random random = new Random(1);
		float[] array = new float[32000];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = (float)(random.NextDouble() - 0.5) * 0.02f;
		}
		using WhisperProcessor processor = factory.CreateBuilder().WithLanguage("en").WithThreads(PerformanceTuning.WhisperThreads)
			.Build();
		Stopwatch sw = Stopwatch.StartNew();
		await foreach (SegmentData item in processor.ProcessAsync(array, CancellationToken.None))
		{
			_ = item;
		}
		return sw.Elapsed.TotalSeconds;
	}
}
