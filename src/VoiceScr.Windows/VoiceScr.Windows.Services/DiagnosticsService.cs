using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using NAudio.Wave;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class DiagnosticsService
{
	public static string Collect()
	{
		StringBuilder stringBuilder = new StringBuilder();
		AssemblyName name = typeof(DiagnosticsService).Assembly.GetName();
		stringBuilder.AppendLine("VoiceScr for Windows diagnostics");
		stringBuilder.AppendLine("Generated: " + DateTime.Now.ToString("u"));
		stringBuilder.AppendLine("App version: " + name.Version);
		stringBuilder.AppendLine("OS: " + RuntimeInformation.OSDescription + " (" + RuntimeInformation.OSArchitecture.ToString() + ")");
		stringBuilder.AppendLine(".NET: " + RuntimeInformation.FrameworkDescription);
		stringBuilder.AppendLine("CPU cores: " + Environment.ProcessorCount);
		stringBuilder.AppendLine(PerformanceTuning.Summary);
		stringBuilder.AppendLine("Acceleration: " + AccelerationSettings.Current.Mode + ", " + TranscriptionService.LocalRuntimeNote + ", GPU failed: " + AccelerationSettings.Current.GpuFailed);
		try
		{
			stringBuilder.AppendLine("Total memory: " + GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1048576 + " MB");
		}
		catch
		{
		}
		try
		{
			AppSettings settings = App.Instance.Settings;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(34, 3, stringBuilder2);
			handler.AppendLiteral("Model: ");
			handler.AppendFormatted(settings.ModelName);
			handler.AppendLiteral(", language: ");
			handler.AppendFormatted(settings.Language);
			handler.AppendLiteral(", enhancement: ");
			handler.AppendFormatted(settings.EnhanceEnabled);
			stringBuilder3.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(29, 2, stringBuilder2);
			handler.AppendLiteral("History entries: ");
			handler.AppendFormatted(App.Instance.History.Items.Count);
			handler.AppendLiteral(", audio: ");
			handler.AppendFormatted(App.Instance.History.AudioBytes() / 1048576);
			handler.AppendLiteral(" MB");
			stringBuilder4.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(26, 2, stringBuilder2);
			handler.AppendLiteral("Dictionary: ");
			handler.AppendFormatted(DictionaryService.Words.Count);
			handler.AppendLiteral(" words, ");
			handler.AppendFormatted(DictionaryService.Rules.Count);
			handler.AppendLiteral(" rules");
			stringBuilder5.AppendLine(ref handler);
		}
		catch
		{
		}
		try
		{
			stringBuilder.AppendLine("Downloaded models: " + (Directory.Exists(ModelManager.Dir) ? string.Join(", ", Directory.GetFiles(ModelManager.Dir, "*.bin").Select(Path.GetFileNameWithoutExtension)) : "none"));
		}
		catch
		{
		}
		try
		{
			int deviceCount = WaveIn.DeviceCount;
			stringBuilder.AppendLine("Input devices: " + deviceCount);
			for (int i = 0; i < deviceCount; i++)
			{
				stringBuilder.AppendLine("  - " + WaveIn.GetCapabilities(i).ProductName);
			}
		}
		catch
		{
		}
		stringBuilder.AppendLine("Launch at login: " + StartupService.IsEnabled);
		stringBuilder.AppendLine("Theme: " + DataSettings.Current.Theme + (ThemeService.IsDark ? " (dark)" : " (light)"));
		stringBuilder.AppendLine("Data folder: " + AppSettings.Dir);
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("--- Recent log ---");
		stringBuilder.AppendLine(DataLog.ReadTail(80));
		return stringBuilder.ToString();
	}
}
