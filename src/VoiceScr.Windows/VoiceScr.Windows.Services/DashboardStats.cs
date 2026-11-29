using System;
using System.Collections.Generic;
using System.Linq;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public class DashboardStats
{
	public const double TypingWpm = 40.0;

	public int Sessions;

	public int Words;

	public double SpeakingSeconds;

	public double TimeSavedSeconds;

	public double AverageWpm;

	public int CurrentStreak;

	public int BestStreak;

	public int ActiveDays;

	public Dictionary<DateTime, int> WordsByDay = new Dictionary<DateTime, int>();

	public int[] HourCounts = new int[24];

	public List<ModelUsageRow> ModelUsage = new List<ModelUsageRow>();

	public List<ModelPerfRow> ModelPerformance = new List<ModelPerfRow>();

	public int EnhancedCount;

	public bool HasData => Sessions > 0;

	public static double TimeSaved(int words, double duration)
	{
		return Math.Max((double)words / 40.0 * 60.0 - duration, 0.0);
	}

	public static DashboardStats Compute(IEnumerable<HistoryEntry> items, DateTime? since = null)
	{
		List<HistoryEntry> list = items.Where(delegate(HistoryEntry i)
		{
			if (since.HasValue)
			{
				DateTime time = i.Time;
				DateTime? dateTime2 = since;
				return time >= dateTime2;
			}
			return true;
		}).ToList();
		DashboardStats dashboardStats = new DashboardStats
		{
			Sessions = list.Count
		};
		foreach (HistoryEntry item in list)
		{
			int words = item.Words;
			dashboardStats.Words += words;
			dashboardStats.SpeakingSeconds += item.Seconds;
			DateTime date = item.Time.Date;
			dashboardStats.WordsByDay[date] = dashboardStats.WordsByDay.GetValueOrDefault(date) + words;
			dashboardStats.HourCounts[item.Time.Hour]++;
			if (item.Enhanced)
			{
				dashboardStats.EnhancedCount++;
			}
		}
		dashboardStats.TimeSavedSeconds = TimeSaved(dashboardStats.Words, dashboardStats.SpeakingSeconds);
		dashboardStats.AverageWpm = ((dashboardStats.SpeakingSeconds > 1.0) ? ((double)dashboardStats.Words / (dashboardStats.SpeakingSeconds / 60.0)) : 0.0);
		dashboardStats.ActiveDays = dashboardStats.WordsByDay.Count;
		List<DateTime> list2 = dashboardStats.WordsByDay.Keys.OrderBy((DateTime d) => d).ToList();
		int num = 0;
		int num2 = 0;
		DateTime? dateTime = null;
		foreach (DateTime item2 in list2)
		{
			num = ((!dateTime.HasValue || (item2 - dateTime.Value).Days != 1) ? 1 : (num + 1));
			num2 = Math.Max(num2, num);
			dateTime = item2;
		}
		dashboardStats.BestStreak = num2;
		DateTime key = DateTime.Today;
		if (!dashboardStats.WordsByDay.ContainsKey(key))
		{
			key = key.AddDays(-1.0);
		}
		int num3 = 0;
		while (dashboardStats.WordsByDay.ContainsKey(key))
		{
			num3++;
			key = key.AddDays(-1.0);
		}
		dashboardStats.CurrentStreak = num3;
		dashboardStats.ModelUsage = (from e in list
			group e by (!string.IsNullOrEmpty(e.ModelId)) ? e.ModelId : "unknown" into g
			select new ModelUsageRow(g.Key, g.Count(), g.Sum((HistoryEntry x) => x.Words), (list.Count == 0) ? 0.0 : (100.0 * (double)g.Count() / (double)list.Count)) into r
			orderby r.Count descending
			select r).ToList();
		dashboardStats.ModelPerformance = (from e in list
			where e.TranscriptionSeconds > 0.0 && e.Seconds > 0.0
			group e by (!string.IsNullOrEmpty(e.ModelId)) ? e.ModelId : "unknown" into g
			select new ModelPerfRow(g.Key, g.Count(), g.Average((HistoryEntry x) => x.Seconds), g.Average((HistoryEntry x) => x.TranscriptionSeconds), g.Sum((HistoryEntry x) => x.Seconds) / Math.Max(0.001, g.Sum((HistoryEntry x) => x.TranscriptionSeconds))) into r
			orderby r.SpeedFactor descending
			select r).ToList();
		return dashboardStats;
	}

	public static string FormatDuration(double seconds)
	{
		if (seconds < 60.0)
		{
			return Loc.F("{0:0}s", seconds);
		}
		TimeSpan timeSpan = TimeSpan.FromSeconds(seconds);
		if (timeSpan.TotalHours < 1.0)
		{
			return Loc.F("{0}m {1}s", timeSpan.Minutes, timeSpan.Seconds);
		}
		if (timeSpan.TotalDays < 1.0)
		{
			return Loc.F("{0}h {1}m", (int)timeSpan.TotalHours, timeSpan.Minutes);
		}
		return Loc.F("{0}d {1}h", (int)timeSpan.TotalDays, timeSpan.Hours);
	}
}
