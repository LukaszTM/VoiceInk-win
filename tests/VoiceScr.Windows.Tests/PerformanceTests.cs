using VoiceScr.Windows.Services;
using Xunit;

namespace VoiceScr.Windows.Tests;

public class PerformanceTuningTests
{
    [Theory]
    [InlineData(1, false, 1)]
    [InlineData(2, false, 2)]
    [InlineData(4, false, 2)]
    [InlineData(8, false, 4)]
    [InlineData(16, false, 8)]
    [InlineData(32, false, 8)]   // capped at 8 on mains power
    [InlineData(16, true, 4)]    // at most 4 on battery
    [InlineData(6, true, 3)]
    public void WhisperThreads_UseAboutHalfOfTheCores(int cores, bool onBattery, int expected) =>
        Assert.Equal(expected, PerformanceTuning.WhisperThreadsFor(cores, onBattery));

    [Theory]
    [InlineData(8, 6, 6)]
    [InlineData(4, 12, 4)]    // never more than the logical cores
    [InlineData(8, 0, 4)]     // 0 means "not forced"
    public void WhisperThreads_ForcedValueWins(int cores, int forced, int expected) =>
        Assert.Equal(expected, PerformanceTuning.WhisperThreadsFor(cores, false, forced));

    [Theory]
    [InlineData(false, 16.0, 15)]
    [InlineData(true, 16.0, 5)]     // battery
    [InlineData(false, 8.0, 5)]     // 8 GB or less
    [InlineData(false, 0.0, 15)]    // memory unknown
    public void IdleUnload_IsShorterOnBatteryAndLowMemory(bool onBattery, double gb, int expected) =>
        Assert.Equal(expected, PerformanceTuning.IdleUnloadMinutesFor(onBattery, gb));

    [Theory]
    [InlineData("0", 0)]       // never unload
    [InlineData("30", 30)]
    [InlineData("-3", 15)]     // invalid: ignored
    [InlineData("abc", 15)]
    [InlineData(null, 15)]
    public void IdleUnload_EnvironmentValueOverrides(string? forced, int expected) =>
        Assert.Equal(expected, PerformanceTuning.IdleUnloadMinutesFor(false, 16.0, forced));

    [Theory]
    [InlineData(4, 32.0, true)]
    [InlineData(8, 8.0, true)]
    [InlineData(8, 16.0, false)]
    [InlineData(12, 0.0, false)]   // unknown memory does not make a computer "weak"
    public void LowEnd_FewCoresOrLittleMemory(int cores, double gb, bool expected) =>
        Assert.Equal(expected, PerformanceTuning.IsLowEnd(cores, gb));
}

public class AccelerationTests
{
    [Theory]
    [InlineData("cpu", false, null, "cpu")]
    [InlineData("cpu", true, "gpu", "cpu")]
    [InlineData("gpu", false, null, "gpu")]
    [InlineData("gpu", true, "cpu", "gpu")]      // the user asked for the graphics card explicitly
    [InlineData("auto", true, null, "cpu")]      // the graphics card failed before
    [InlineData("auto", false, "gpu", "gpu")]
    [InlineData("auto", false, "cpu", "cpu")]
    [InlineData("auto", false, null, null)]      // not measured yet
    public void Decide_PicksTheDevice(string mode, bool gpuFailed, string? measured, string? expected) =>
        Assert.Equal(expected, Acceleration.Decide(mode, gpuFailed, measured));

    [Theory]
    [InlineData(1.0, 2.0, true)]
    [InlineData(1.7, 2.0, true)]
    [InlineData(1.9, 2.0, false)]    // not clearly faster (within 10%)
    [InlineData(2.0, 2.0, false)]
    [InlineData(3.0, 2.0, false)]
    public void GpuWins_OnlyWhenClearlyFaster(double gpu, double cpu, bool expected) =>
        Assert.Equal(expected, Acceleration.GpuWins(gpu, cpu));
}

public class LivePreviewTests
{
    [Fact]
    public void Tail_ShortTextIsKept() => Assert.Equal("hello world", LivePreview.Tail("  hello world "));

    [Fact]
    public void Tail_NullAndEmptyGiveEmpty()
    {
        Assert.Equal("", LivePreview.Tail(null));
        Assert.Equal("", LivePreview.Tail("   "));
    }

    [Fact]
    public void Tail_LongTextKeepsTheEndFromAWordBoundary()
    {
        var text = string.Join(" ", Enumerable.Range(1, 100).Select(i => "word" + i));
        var tail = LivePreview.Tail(text);
        Assert.StartsWith("…", tail);
        Assert.True(tail.Length <= LivePreview.MaxChars + 1);
        Assert.EndsWith("word100", tail);
        var kept = tail.Substring(1);
        Assert.EndsWith(kept, text);
        Assert.Equal(' ', text[text.Length - kept.Length - 1]);   // starts at a whole word
    }

    [Fact]
    public void Tail_TextWithoutSpacesIsCutAtTheLimit()
    {
        var tail = LivePreview.Tail(new string('a', 500));
        Assert.Equal(LivePreview.MaxChars + 1, tail.Length);
    }

    [Theory]
    [InlineData(100, 1500, 1500)]      // fast pass: not below the minimum
    [InlineData(2000, 1500, 4000)]     // the CPU idles as long as the pass took
    [InlineData(20000, 1500, 12000)]   // capped
    public void NextDelay_LeavesTheCpuIdle(double passMs, int minDelay, int expected) =>
        Assert.Equal(expected, LivePreview.NextDelayMs(passMs, minDelay));
}
