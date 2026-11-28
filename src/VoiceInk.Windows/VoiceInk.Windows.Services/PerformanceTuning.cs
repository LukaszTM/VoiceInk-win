using System;
using System.Windows.Forms;

namespace VoiceInk.Windows.Services;

/// <summary>
/// Picks resource limits that keep VoiceInk responsive on low-end hardware,
/// laptops in particular.
/// </summary>
public static class PerformanceTuning
{
	/// <summary>True when the computer is running on battery.</summary>
	public static bool OnBattery
	{
		get
		{
			try
			{
				return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;
			}
			catch
			{
				return false;
			}
		}
	}

	/// <summary>Installed memory in GB (0 when unknown).</summary>
	public static double TotalMemoryGb
	{
		get
		{
			try
			{
				return (double)GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1073741824.0;
			}
			catch
			{
				return 0.0;
			}
		}
	}

	/// <summary>
	/// Threads for whisper.cpp. Logical cores are mostly hyper-threads, which
	/// do not speed whisper up but do starve the rest of the system, so about
	/// half of them are used: 2 to 8 on mains power and at most 4 on battery.
	/// Set VOICEINK_THREADS to force a value.
	/// </summary>
	public static int WhisperThreads
	{
		get
		{
			int logical = Math.Max(1, Environment.ProcessorCount);
			int forced = EnvInt("VOICEINK_THREADS");
			if (forced > 0)
			{
				return Math.Min(forced, logical);
			}
			if (logical <= 2)
			{
				return logical;
			}
			return Math.Clamp(logical / 2, 2, OnBattery ? 4 : 8);
		}
	}

	/// <summary>
	/// Minutes without dictation after which the local model is released from
	/// memory (0 = never). It is loaded again when the next recording starts.
	/// Set VOICEINK_UNLOAD_MINUTES to force a value.
	/// </summary>
	public static int IdleUnloadMinutes
	{
		get
		{
			string? raw = Environment.GetEnvironmentVariable("VOICEINK_UNLOAD_MINUTES");
			if (int.TryParse(raw, out var forced) && forced >= 0)
			{
				return forced;
			}
			double gb = TotalMemoryGb;
			return (OnBattery || (gb > 0.0 && gb <= 8.5)) ? 5 : 15;
		}
	}

	public static string Summary => $"Whisper threads: {WhisperThreads}, unload model after: {IdleUnloadMinutes} min, on battery: {OnBattery}, RAM: {TotalMemoryGb:0.0} GB";

	private static int EnvInt(string name)
	{
		return int.TryParse(Environment.GetEnvironmentVariable(name), out var value) ? value : 0;
	}
}
