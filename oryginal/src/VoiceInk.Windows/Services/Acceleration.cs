using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;
using Whisper.net;
using Whisper.net.LibraryLoader;

namespace VoiceInk.Windows.Services;

/// <summary>Stored choice between the graphics card and the processor for local models.</summary>
public sealed class AccelerationSettings
{
    static AccelerationSettings? _cur;

    /// <summary>"auto" (measure and use the faster one), "gpu" or "cpu".</summary>
    public string Mode { get; set; } = "auto";

    /// <summary>Result of the measurement per model file: "gpu" or "cpu".</summary>
    public Dictionary<string, string> Measured { get; set; } = new();

    /// <summary>Measured seconds per model file, for the status line: "gpu;cpu".</summary>
    public Dictionary<string, string> Timings { get; set; } = new();

    /// <summary>Set when the app did not survive an attempt to use the graphics card.</summary>
    public bool GpuFailed { get; set; }

    public static AccelerationSettings Current => _cur ??= JsonStore.Load<AccelerationSettings>("acceleration");

    public void Save()
    {
        try { JsonStore.Save("acceleration", this); } catch { }
    }
}

/// <summary>
/// Decides whether whisper.cpp runs on the graphics card (Vulkan) or on the processor. Integrated graphics are
/// sometimes faster and sometimes slower than the processor, and old drivers can crash, so "auto" measures both
/// once per model and falls back to the processor after a failed attempt.
/// </summary>
public static class Acceleration
{
    /// <summary>The graphics card has to win by more than this share, otherwise the processor is the safer choice.</summary>
    const double GpuMargin = 0.9;

    static bool _cpuLibraryForced;
    static bool _gpuProven;

    static string MarkerPath => Path.Combine(AppSettings.Dir, "gpu-probe.pending");

    public static bool GpuRuntimeLoaded
    {
        get
        {
            var lib = RuntimeOptions.LoadedLibrary;
            return lib == RuntimeLibrary.Vulkan || lib == RuntimeLibrary.Cuda || lib == RuntimeLibrary.Cuda12;
        }
    }

    /// <summary>True when the graphics card was requested but only the processor library is loaded until restart.</summary>
    public static bool RestartNeeded => _cpuLibraryForced && !WantsCpu;

    static bool WantsCpu => WantsCpuFor(AccelerationSettings.Current.Mode, AccelerationSettings.Current.GpuFailed);

    /// <summary>The processor is used when it is chosen, or when "auto" saw the graphics card fail.</summary>
    public static bool WantsCpuFor(string mode, bool gpuFailed) => mode == "cpu" || (mode != "gpu" && gpuFailed);

    /// <summary>Which device a model is loaded on without measuring: "cpu", "gpu", or null when it still has to be measured.</summary>
    public static string? Decide(string mode, bool gpuFailed, string? measured)
    {
        if (WantsCpuFor(mode, gpuFailed)) return "cpu";
        if (mode == "gpu") return "gpu";
        return measured;
    }

    /// <summary>True when the graphics card was clearly faster than the processor.</summary>
    public static bool GpuWins(double gpuSeconds, double cpuSeconds) => gpuSeconds < cpuSeconds * GpuMargin;

    /// <summary>Call once at startup, before the first model is loaded.</summary>
    public static void Init()
    {
        try
        {
            var s = AccelerationSettings.Current;
            if (File.Exists(MarkerPath))
            {
                // The previous run started using the graphics card and never finished: crash or hang.
                s.GpuFailed = true;
                s.Mode = "auto";
                s.Save();
                File.Delete(MarkerPath);
            }
            if (WantsCpu)
            {
                RuntimeOptions.RuntimeLibraryOrder = new List<RuntimeLibrary> { RuntimeLibrary.Cpu, RuntimeLibrary.CpuNoAvx };
                _cpuLibraryForced = true;
            }
        }
        catch { }
    }

    public static void SetMode(string mode)
    {
        var s = AccelerationSettings.Current;
        s.Mode = mode;
        if (mode == "gpu") s.GpuFailed = false;
        s.Save();
        // Not on the UI thread: a measurement in progress holds the model for several seconds.
        Task.Run(TranscriptionService.UnloadLocal);
    }

    /// <summary>Forget measurements, e.g. after a driver update.</summary>
    public static void ResetMeasurements()
    {
        var s = AccelerationSettings.Current;
        s.Measured.Clear();
        s.Timings.Clear();
        s.GpuFailed = false;
        s.Save();
        Task.Run(TranscriptionService.UnloadLocal);
    }

    public static string Status(string? modelId)
    {
        var s = AccelerationSettings.Current;
        if (RestartNeeded) return Loc.T("Restart VoiceScr to use the graphics card.");
        if (s.Mode != "gpu" && s.GpuFailed)
            return Loc.T("The graphics card failed last time, so the processor is used. Choose Graphics card to try again.");
        if (s.Mode == "cpu") return Loc.T("Using the processor.");
        if (RuntimeOptions.LoadedLibrary.HasValue && !GpuRuntimeLoaded)
            return Loc.T("No usable graphics card driver (Vulkan) was found, so the processor is used.");
        if (s.Mode == "gpu") return Loc.T("Using the graphics card.");

        var key = Path.GetFileName(ModelManager.PathFor(string.IsNullOrEmpty(modelId) ? "ggml-base" : modelId));
        if (s.Measured.TryGetValue(key, out var device) && s.Timings.TryGetValue(key, out var timing))
        {
            var parts = timing.Split(';');
            return Loc.F(device == "gpu"
                ? "Measured for the default model: graphics card {0} s, processor {1} s. Using the graphics card."
                : "Measured for the default model: graphics card {0} s, processor {1} s. Using the processor.",
                parts[0], parts.Length > 1 ? parts[1] : "?");
        }
        return Loc.T("The graphics card and the processor are compared the first time a model is loaded.");
    }

    /// <summary>Loads the model on the device chosen by the settings, measuring first when needed.</summary>
    public static async Task<WhisperFactory> CreateFactoryAsync(string path)
    {
        var s = AccelerationSettings.Current;
        if (WantsCpu || _cpuLibraryForced) return Load(path, gpu: false);

        var key = Path.GetFileName(path);
        s.Measured.TryGetValue(key, out var measuredDevice);
        var decided = Decide(s.Mode, s.GpuFailed, measuredDevice);
        if (decided == "cpu") return Load(path, gpu: false);

        bool measure = decided == null;
        if (_gpuProven && !measure) return Load(path, gpu: true);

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
                // Only the processor library could be loaded: nothing to compare.
                if (!GpuRuntimeLoaded) return gpu;
                await ProbeAsync(gpu);              // the first pass compiles shaders and is not representative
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
            var fallback = Load(path, gpu: false);
            s.GpuFailed = true;
            s.Save();
            return fallback;
        }
        finally
        {
            try { File.Delete(MarkerPath); } catch { }
        }

        if (!measure) return gpu;

        gpu.Dispose();
        var cpu = Load(path, gpu: false);
        double cpuSecs;
        try
        {
            await ProbeAsync(cpu);
            cpuSecs = await ProbeAsync(cpu);
        }
        catch { return cpu; }

        bool useGpu = GpuWins(gpuSecs, cpuSecs);
        s.Measured[key] = useGpu ? "gpu" : "cpu";
        s.Timings[key] = gpuSecs.ToString("0.0") + ";" + cpuSecs.ToString("0.0");
        s.Save();
        if (!useGpu) return cpu;
        cpu.Dispose();
        return Load(path, gpu: true);
    }

    static WhisperFactory Load(string path, bool gpu) =>
        WhisperFactory.FromPath(path, new WhisperFactoryOptions { UseGpu = gpu });

    /// <summary>Seconds needed to transcribe two seconds of faint noise.</summary>
    static async Task<double> ProbeAsync(WhisperFactory factory)
    {
        var rnd = new Random(1);
        var noise = new float[16000 * 2];
        for (int i = 0; i < noise.Length; i++) noise[i] = (float)(rnd.NextDouble() - 0.5) * 0.02f;
        using var processor = factory.CreateBuilder().WithLanguage("en").WithThreads(PerformanceTuning.WhisperThreads).Build();
        var sw = Stopwatch.StartNew();
        await foreach (var _ in processor.ProcessAsync(noise, CancellationToken.None)) { }
        return sw.Elapsed.TotalSeconds;
    }
}
