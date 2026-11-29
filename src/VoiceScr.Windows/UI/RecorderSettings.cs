using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI;

/// <summary>Persisted to %APPDATA%\VoiceScr\recorder.json. Controls the mini recorder overlay.</summary>
public sealed class RecorderSettings
{
    /// <summary>bottom | top | cursor</summary>
    public string Position { get; set; } = "bottom";
    /// <summary>active (window being dictated into) | cursor | primary | index</summary>
    public string Screen { get; set; } = "active";
    public int ScreenIndex { get; set; } = 0;
    public int OffsetPx { get; set; } = 24;
    public bool ShowVisualizer { get; set; } = true;
    public bool ShowTimer { get; set; } = true;
    public bool ShowModeName { get; set; } = true;
    public bool ShowCancelButton { get; set; } = true;
    public int OpacityPercent { get; set; } = 94;
    /// <summary>Show the recognised text while still recording. Off by default on low-end computers.</summary>
    public bool LivePreview { get; set; } = !PerformanceTuning.LowEnd;

    static RecorderSettings? _cur;
    public static RecorderSettings Current => _cur ??= JsonStore.Load<RecorderSettings>("recorder");
    public void Save() { try { JsonStore.Save("recorder", this); } catch { } }
}
