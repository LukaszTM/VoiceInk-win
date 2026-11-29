using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.UI;

public sealed class RecorderSettings
{
	private static RecorderSettings? _cur;

	public string Position { get; set; } = "bottom";


	public string Screen { get; set; } = "active";


	public int ScreenIndex { get; set; }

	public int OffsetPx { get; set; } = 24;


	public bool ShowVisualizer { get; set; } = true;


	public bool ShowTimer { get; set; } = true;


	public bool ShowModeName { get; set; } = true;


	public bool ShowCancelButton { get; set; } = true;


	public int OpacityPercent { get; set; } = 94;


	/// <summary>Show the recognised text while still recording. Off by default on low-end computers.</summary>
	public bool LivePreview { get; set; } = !VoiceScr.Windows.Services.PerformanceTuning.LowEnd;


	public static RecorderSettings Current => _cur ?? (_cur = JsonStore.Load<RecorderSettings>("recorder"));

	public void Save()
	{
		try
		{
			JsonStore.Save("recorder", this);
		}
		catch
		{
		}
	}
}
