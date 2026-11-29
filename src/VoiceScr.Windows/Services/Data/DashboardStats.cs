using System;
using System.Collections.Generic;
using System.Linq;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public record ModelUsageRow(string Model, int Count, int Words, double Percent);
public record ModelPerfRow(string Model, int Samples, double AvgAudioSeconds, double AvgTranscribeSeconds, double SpeedFactor);

/// <summary>Dashboard statistics computed from history (port of DashboardStatsModels / TimeSaving).</summary>
public class DashboardStats
{
    public const double TypingWpm = 40;

    public int Sessions, Words;
    public double SpeakingSeconds;
    public double TimeSavedSeconds;
    public double AverageWpm;
    public int CurrentStreak, BestStreak, ActiveDays;
    public Dictionary<DateTime, int> WordsByDay = new();
    public int[] HourCounts = new int[24];
    public List<ModelUsageRow> ModelUsage = new();
    public List<ModelPerfRow> ModelPerformance = new();
    public int EnhancedCount;

    public bool HasData => Sessions > 0;

    public static double TimeSaved(int words, double duration) => Math.Max(words / TypingWpm * 60 - duration, 0);

    public static DashboardStats Compute(IEnumerable<HistoryEntry> items, DateTime? since = null)
    {
        var list = items.Where(i => since == null || i.Time >= since).ToList();
        var s = new DashboardStats { Sessions = list.Count };
        foreach (var e in list)
        {
            int w = e.Words;
            s.Words += w; s.SpeakingSeconds += e.Seconds;
            var day = e.Time.Date;
            s.WordsByDay[day] = s.WordsByDay.GetValueOrDefault(day) + w;
            s.HourCounts[e.Time.Hour]++;
            if (e.Enhanced) s.EnhancedCount++;
        }
        s.TimeSavedSeconds = TimeSaved(s.Words, s.SpeakingSeconds);
        s.AverageWpm = s.SpeakingSeconds > 1 ? s.Words / (s.SpeakingSeconds / 60) : 0;
        s.ActiveDays = s.WordsByDay.Count;

        // streaks (consecutive days with at least one dictation)
        var days = s.WordsByDay.Keys.OrderBy(d => d).ToList();
        int run = 0, best = 0; DateTime? prev = null;
        foreach (var d in days)
        {
            run = prev.HasValue && (d - prev.Value).Days == 1 ? run + 1 : 1;
            best = Math.Max(best, run); prev = d;
        }
        s.BestStreak = best;
        var cur = DateTime.Today;
        if (!s.WordsByDay.ContainsKey(cur)) cur = cur.AddDays(-1);
        int streak = 0;
        while (s.WordsByDay.ContainsKey(cur)) { streak++; cur = cur.AddDays(-1); }
        s.CurrentStreak = streak;

        s.ModelUsage = list.GroupBy(e => string.IsNullOrEmpty(e.ModelId) ? "unknown" : e.ModelId)
            .Select(g => new ModelUsageRow(g.Key, g.Count(), g.Sum(x => x.Words), list.Count == 0 ? 0 : 100.0 * g.Count() / list.Count))
            .OrderByDescending(r => r.Count).ToList();
        s.ModelPerformance = list.Where(e => e.TranscriptionSeconds > 0 && e.Seconds > 0)
            .GroupBy(e => string.IsNullOrEmpty(e.ModelId) ? "unknown" : e.ModelId)
            .Select(g => new ModelPerfRow(g.Key, g.Count(), g.Average(x => x.Seconds), g.Average(x => x.TranscriptionSeconds),
                g.Sum(x => x.Seconds) / Math.Max(0.001, g.Sum(x => x.TranscriptionSeconds))))
            .OrderByDescending(r => r.SpeedFactor).ToList();
        return s;
    }

    public static string FormatDuration(double seconds)
    {
        if (seconds < 60) return Loc.F("{0:0}s", seconds);
        var ts = TimeSpan.FromSeconds(seconds);
        if (ts.TotalHours < 1) return Loc.F("{0}m {1}s", ts.Minutes, ts.Seconds);
        if (ts.TotalDays < 1) return Loc.F("{0}h {1}m", (int)ts.TotalHours, ts.Minutes);
        return Loc.F("{0}d {1}h", (int)ts.TotalDays, ts.Hours);
    }
}
