using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

/// <summary>Dashboard: totals, time saved, streak, activity calendar, peak hours, model usage / performance (computed from history).</summary>
public class DashboardPage : UserControl
{
    readonly StackPanel _body = new();
    readonly ComboBox _range = new() { Width = 150 };
    static readonly (string, int)[] Ranges = { ("Last 7 days", 7), ("Last 30 days", 30), ("Last 90 days", 90), ("All time", 0) };

    public DashboardPage()
    {
        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(UiKit.Title("Dashboard"));
        foreach (var r in Ranges) _range.Items.Add(Loc.T(r.Item1));
        _range.SelectedIndex = 1;
        _range.SelectionChanged += (_, _) => Render();
        Grid.SetColumn(_range, 1);
        head.Children.Add(_range);
        root.Children.Add(head);
        root.Children.Add(new TextBlock { Height = 12 });
        root.Children.Add(_body);
        Content = UiKit.Scroll(root);
        Action changed = () => Dispatcher.BeginInvoke((Action)Render);
        App.Instance.History.Changed += changed;
        Unloaded += (_, _) => App.Instance.History.Changed -= changed;
        Render();
    }


    void Render()
    {
        _body.Children.Clear();
        int days = Ranges[Math.Max(0, _range.SelectedIndex)].Item2;
        var all = App.Instance.History.Items.ToList();
        var stats = DashboardStats.Compute(all, days > 0 ? DateTime.Today.AddDays(-(days - 1)) : null);
        var lifetime = DashboardStats.Compute(all);

        if (all.Count == 0)
        {
            _body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Nothing here yet"),
                UiKit.Muted("Dictate something and your statistics will show up here."))));
            return;
        }

        // hero tiles
        var tiles = new UniformGrid { Columns = 5, Margin = new Thickness(0, 0, 0, 12) };
        tiles.Children.Add(Tile("Words", stats.Words.ToString("N0"), Loc.F("Dictations: {0}", stats.Sessions)));
        tiles.Children.Add(Tile("Time saved", stats.HasData ? DashboardStats.FormatDuration(stats.TimeSavedSeconds) : "--", Loc.F("vs typing at {0:0} wpm", DashboardStats.TypingWpm)));
        tiles.Children.Add(Tile("Speaking pace", stats.AverageWpm > 0 ? Loc.F("{0:0} wpm", stats.AverageWpm) : "--", Loc.F("{0} of audio", DashboardStats.FormatDuration(stats.SpeakingSeconds))));
        tiles.Children.Add(Tile("Current streak", Loc.F("{0} d", lifetime.CurrentStreak), Loc.F("best {0} d", lifetime.BestStreak)));
        tiles.Children.Add(Tile("AI enhanced", stats.EnhancedCount.ToString(), stats.Sessions > 0 ? Loc.F("{0:0}% of dictations", 100.0 * stats.EnhancedCount / stats.Sessions) : ""));
        _body.Children.Add(tiles);

        _body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Activity"), UiKit.Muted("Words dictated per day, last 26 weeks"), Calendar(lifetime))));
        _body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Peak hours"), UiKit.Muted("When you dictate most"), PeakHours(stats))));
        _body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Model usage"), ModelUsage(stats))));
        _body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Model performance"),
            UiKit.Muted("Speed factor = audio length / processing time (higher is faster). Measured for recordings that stored timing."), Performance(stats))));
    }

    static UIElement Tile(string label, string value, string sub)
    {
        var sp = UiKit.Stack(UiKit.Text(Loc.T(label), 12, muted: true), UiKit.Text(value, 24, FontWeights.SemiBold), UiKit.Text(sub, 11, muted: true));
        var c = UiKit.Card(sp); c.Margin = new Thickness(0, 0, 8, 0);
        return c;
    }

    static UIElement Calendar(DashboardStats s)
    {
        const int weeks = 26, cell = 14, gap = 3;
        var canvas = new Canvas { Width = weeks * (cell + gap) + 30, Height = 7 * (cell + gap) + 18, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        var today = DateTime.Today;
        var start = today.AddDays(-(weeks * 7 - 1));
        start = start.AddDays(-(int)start.DayOfWeek); // sunday
        int max = Math.Max(1, s.WordsByDay.Values.DefaultIfEmpty(0).Max());
        for (int w = 0; w < weeks + 1; w++)
            for (int d = 0; d < 7; d++)
            {
                var day = start.AddDays(w * 7 + d);
                if (day > today) continue;
                s.WordsByDay.TryGetValue(day, out int words);
                var r = new Rectangle { Width = cell, Height = cell, RadiusX = 3, RadiusY = 3, ToolTip = Loc.F("{0:ddd, MMM d}: words: {1:N0}", day, words) };
                if (words == 0) r.Fill = UiKit.Frozen("#22808080");
                else
                {
                    double t = Math.Min(1, 0.25 + 0.75 * words / max);
                    r.Fill = new SolidColorBrush(Color.FromArgb((byte)(60 + 195 * t), 0x3D, 0x8B, 0xFD));
                }
                Canvas.SetLeft(r, w * (cell + gap) - (cell + gap) * 0); Canvas.SetTop(r, d * (cell + gap));
                canvas.Children.Add(r);
            }
        canvas.Width = (weeks + 1) * (cell + gap);
        return canvas;
    }

    static UIElement PeakHours(DashboardStats s)
    {
        const double bw = 22, gap = 6, h = 110;
        var canvas = new Canvas { Width = 24 * (bw + gap), Height = h + 22, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        int max = Math.Max(1, s.HourCounts.Max());
        for (int i = 0; i < 24; i++)
        {
            double bh = s.HourCounts[i] == 0 ? 2 : Math.Max(4, h * s.HourCounts[i] / max);
            var r = new Rectangle { Width = bw, Height = bh, RadiusX = 3, RadiusY = 3, Fill = s.HourCounts[i] == max ? UiKit.Accent : UiKit.Frozen("#883D8BFD"), ToolTip = Loc.F("{0:00}:00 - dictations: {1}", i, s.HourCounts[i]) };
            Canvas.SetLeft(r, i * (bw + gap)); Canvas.SetTop(r, h - bh);
            canvas.Children.Add(r);
            if (i % 3 == 0)
            {
                var t = UiKit.Text(i.ToString("00"), 10, muted: true, wrap: false);
                Canvas.SetLeft(t, i * (bw + gap) + 3); Canvas.SetTop(t, h + 4);
                canvas.Children.Add(t);
            }
        }
        return canvas;
    }

    static UIElement ModelUsage(DashboardStats s)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        foreach (var m in s.ModelUsage.Take(8))
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            g.Children.Add(UiKit.Text(m.Model, 12, wrap: false));
            var track = new Grid { Height = 10, Margin = new Thickness(0, 0, 8, 0) };
            track.Children.Add(new Border { Background = UiKit.Frozen("#22808080"), CornerRadius = new CornerRadius(5) });
            track.Children.Add(new Border { Background = UiKit.Accent, CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Left, Width = 0, Tag = m.Percent });
            track.SizeChanged += (_, e) => { if (track.Children[1] is Border b && b.Tag is double p) b.Width = Math.Max(4, e.NewSize.Width * p / 100); };
            Grid.SetColumn(track, 1);
            var lbl = UiKit.Text(Loc.F("{0} · {1:0}% · {2:N0}w", m.Count, m.Percent, m.Words), 11, muted: true, wrap: false);
            Grid.SetColumn(lbl, 2);
            g.Children.Add(track); g.Children.Add(lbl);
            sp.Children.Add(g);
        }
        if (s.ModelUsage.Count == 0) sp.Children.Add(UiKit.Muted("No data."));
        return sp;
    }

    static UIElement Performance(DashboardStats s)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        if (s.ModelPerformance.Count == 0) { sp.Children.Add(UiKit.Muted("No timing data yet.")); return sp; }
        double max = s.ModelPerformance.Max(p => p.SpeedFactor);
        foreach (var p in s.ModelPerformance)
        {
            var g = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            g.Children.Add(UiKit.Text(p.Model, 12, wrap: false));
            var track = new Grid { Height = 10, Margin = new Thickness(0, 0, 8, 0) };
            track.Children.Add(new Border { Background = UiKit.Frozen("#22808080"), CornerRadius = new CornerRadius(5) });
            var pct = p.SpeedFactor / max;
            track.Children.Add(new Border { Background = UiKit.Good, CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Left, Tag = pct });
            track.SizeChanged += (_, e) => { if (track.Children[1] is Border b && b.Tag is double q) b.Width = Math.Max(4, e.NewSize.Width * q); };
            Grid.SetColumn(track, 1);
            var lbl = UiKit.Text(Loc.F("{0:0.0}x · avg {1:0.0}s for {2:0.0}s", p.SpeedFactor, p.AvgTranscribeSeconds, p.AvgAudioSeconds), 11, muted: true, wrap: false);
            Grid.SetColumn(lbl, 2);
            g.Children.Add(track); g.Children.Add(lbl);
            sp.Children.Add(g);
        }
        return sp;
    }
}
