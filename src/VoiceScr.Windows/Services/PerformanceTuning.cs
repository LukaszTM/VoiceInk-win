using System;
using System.Windows.Forms;

namespace VoiceScr.Windows.Services;

/// <summary>
/// Picks resource limits that keep VoiceScr responsive on low-end hardware, laptops in particular.
/// The pure decisions live in the overloads that take their inputs as arguments, so they can be tested without hardware.
/// </summary>
public static class PerformanceTuning
{
    /// <summary>True when the computer is running on battery.</summary>
    public static bool OnBattery
    {
        get
        {
            try { return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline; }
            catch { return false; }
        }
    }

    /// <summary>Installed memory in GB (0 when unknown).</summary>
    public static double TotalMemoryGb
    {
        get
        {
            try { return GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1073741824.0; }
            catch { return 0; }
        }
    }

    /// <summary>
    /// Threads for whisper.cpp. Logical cores are mostly hyper-threads, which do not speed whisper up but do
    /// starve the rest of the system, so about half of them are used: 2 to 8 on mains power, at most 4 on battery.
    /// Set VOICESCR_THREADS to force a value.
    /// </summary>
    public static int WhisperThreads => WhisperThreadsFor(Environment.ProcessorCount, OnBattery, EnvInt("VOICESCR_THREADS"));

    public static int WhisperThreadsFor(int logicalCores, bool onBattery, int forced = 0)
    {
        int logical = Math.Max(1, logicalCores);
        if (forced > 0) return Math.Min(forced, logical);
        if (logical <= 2) return logical;
        return Math.Clamp(logical / 2, 2, onBattery ? 4 : 8);
    }

    /// <summary>
    /// Minutes without dictation after which the local model is released from memory (0 = never).
    /// It is loaded again when the next recording starts. Set VOICESCR_UNLOAD_MINUTES to force a value.
    /// </summary>
    public static int IdleUnloadMinutes =>
        IdleUnloadMinutesFor(OnBattery, TotalMemoryGb, Environment.GetEnvironmentVariable("VOICESCR_UNLOAD_MINUTES"));

    public static int IdleUnloadMinutesFor(bool onBattery, double memoryGb, string? forced = null)
    {
        if (int.TryParse(forced, out var minutes) && minutes >= 0) return minutes;
        return onBattery || (memoryGb > 0 && memoryGb <= 8.5) ? 5 : 15;
    }

    /// <summary>A computer with few cores or little memory.</summary>
    public static bool LowEnd => IsLowEnd(Environment.ProcessorCount, TotalMemoryGb);

    public static bool IsLowEnd(int logicalCores, double memoryGb) => logicalCores <= 4 || (memoryGb > 0 && memoryGb <= 8.5);

    /// <summary>Milliseconds between recorder overlay frames: 30 fps normally, 15 fps on low-end hardware or on battery.</summary>
    public static int OverlayFrameMs => LowEnd || OnBattery ? 66 : 33;

    /// <summary>Delay before the speech model is warmed up after launch, so that on a slow computer the window appears first.</summary>
    public static int PrewarmDelayMs => LowEnd || OnBattery ? 6000 : 1000;

    /// <summary>Shortest pause between two live preview passes.</summary>
    public static int PreviewMinDelayMs => LowEnd || OnBattery ? 3000 : 1500;

    public static string Summary =>
        $"Whisper threads: {WhisperThreads}, unload model after: {IdleUnloadMinutes} min, on battery: {OnBattery}, low-end: {LowEnd}, RAM: {TotalMemoryGb:0.0} GB";

    static int EnvInt(string name) => int.TryParse(Environment.GetEnvironmentVariable(name), out var v) ? v : 0;
}
