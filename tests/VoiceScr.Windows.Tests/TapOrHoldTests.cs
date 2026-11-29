using VoiceScr.Windows.Services;
using Xunit;
using Release = VoiceScr.Windows.Services.ShortcutService.TapOrHoldRelease;

namespace VoiceScr.Windows.Tests;

public class TapOrHoldTests
{
    const int Threshold = 350;

    [Theory]
    [InlineData(100L, Release.Nothing)]          // short tap: the recording keeps running
    [InlineData(349L, Release.Nothing)]
    [InlineData(350L, Release.StopRecording)]    // held long enough: push to talk ends
    [InlineData(5000L, Release.StopRecording)]
    public void Release_DependsOnHowLongTheKeyWasHeld(long heldMs, Release expected) =>
        Assert.Equal(expected, ShortcutService.ReleaseOfTapOrHold(false, false, heldMs, Threshold));

    [Theory]
    [InlineData(10L)]
    [InlineData(5000L)]
    public void Release_AfterThePressThatStoppedARecording_IsIgnored(long heldMs) =>
        Assert.Equal(Release.Nothing, ShortcutService.ReleaseOfTapOrHold(true, false, heldMs, Threshold));

    [Theory]
    [InlineData(10L)]      // Right Ctrl + C pressed quickly
    [InlineData(5000L)]
    public void Release_AfterAKeyCombination_DropsTheRecording(long heldMs) =>
        Assert.Equal(Release.DropRecording, ShortcutService.ReleaseOfTapOrHold(false, true, heldMs, Threshold));

    [Fact]
    public void Release_StopPressWinsOverCombination() =>
        Assert.Equal(Release.Nothing, ShortcutService.ReleaseOfTapOrHold(true, true, 200, Threshold));

    [Fact]
    public void Release_UsesTheConfiguredThreshold()
    {
        Assert.Equal(Release.Nothing, ShortcutService.ReleaseOfTapOrHold(false, false, 400, 600));
        Assert.Equal(Release.StopRecording, ShortcutService.ReleaseOfTapOrHold(false, false, 400, 300));
    }

    [Theory]
    [InlineData(true, RecordingMode.Hybrid)]
    [InlineData(false, RecordingMode.Toggle)]
    public void LegacySetting_BecomesTheMainShortcutMode(bool hold, RecordingMode expected) =>
        Assert.Equal(expected, ShortcutService.ModeFromLegacy(hold));

    [Theory]
    [InlineData(RecordingMode.PushToTalk, RecordingMode.Hybrid)]   // the old default is switched
    [InlineData(RecordingMode.Toggle, RecordingMode.Toggle)]       // a deliberate choice is kept
    [InlineData(RecordingMode.Hybrid, RecordingMode.Hybrid)]
    public void OldDefault_IsSwitchedToTapOrHold(RecordingMode before, RecordingMode expected) =>
        Assert.Equal(expected, ShortcutService.ToTapOrHold(before));

    [Fact]
    public void NewSettings_DoNotCountAsMigrated()
    {
        var settings = new ShortcutSettings();
        Assert.False(settings.TapOrHoldApplied);
        Assert.Equal(350, settings.HybridThresholdMs);
    }
}
