using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace VoiceScr.Windows.Services;

public class AudioTranscriptionResult
{
	public string Path { get; set; } = "";


	public double DurationSeconds { get; set; }

	public string Raw { get; set; } = "";


	public string Text { get; set; } = "";


	public bool Enhanced { get; set; }

	public List<TranscriptSegment> Segments { get; } = new List<TranscriptSegment>();


	public double TranscriptionSeconds { get; set; }

	public string ToSrt()
	{
		StringBuilder stringBuilder = new StringBuilder();
		int num = 1;
		foreach (TranscriptSegment item in Segments.Where((TranscriptSegment s) => s.Text.Trim().Length > 0))
		{
			stringBuilder.Append(num++).Append('\n').Append(Ts(item.Start))
				.Append(" --> ")
				.Append(Ts(item.End))
				.Append('\n')
				.Append(item.Text.Trim())
				.Append("\n\n");
		}
		return stringBuilder.ToString();
	}

	private static string Ts(double t)
	{
		TimeSpan timeSpan = TimeSpan.FromSeconds(Math.Max(0.0, t));
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return string.Format(invariantCulture, "{0:00}:{1:00}:{2:00},{3:000}", (int)timeSpan.TotalHours, timeSpan.Minutes, timeSpan.Seconds, timeSpan.Milliseconds);
	}
}
