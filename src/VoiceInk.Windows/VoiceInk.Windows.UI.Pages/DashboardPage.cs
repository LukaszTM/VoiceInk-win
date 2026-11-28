using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public class DashboardPage : UserControl
{
	private readonly StackPanel _body = new StackPanel();

	private readonly ComboBox _range = new ComboBox
	{
		Width = 150.0
	};

	private static readonly (string, int)[] Ranges = new(string, int)[4]
	{
		("Last 7 days", 7),
		("Last 30 days", 30),
		("Last 90 days", 90),
		("All time", 0)
	};

	public DashboardPage()
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(24.0, 20.0, 24.0, 20.0)
		};
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition(),
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			},
			Children = { (UIElement)UiKit.Title("Dashboard") }
		};
		(string, int)[] ranges = Ranges;
		for (int i = 0; i < ranges.Length; i++)
		{
			(string, int) tuple = ranges[i];
			_range.Items.Add(Loc.T(tuple.Item1));
		}
		_range.SelectedIndex = 1;
		_range.SelectionChanged += delegate
		{
			Render();
		};
		Grid.SetColumn(_range, 1);
		grid.Children.Add(_range);
		stackPanel.Children.Add(grid);
		stackPanel.Children.Add(new TextBlock
		{
			Height = 12.0
		});
		stackPanel.Children.Add(_body);
		base.Content = UiKit.Scroll(stackPanel);
		Action changed = delegate
		{
			base.Dispatcher.BeginInvoke(new Action(Render));
		};
		App.Instance.History.Changed += changed;
		base.Unloaded += delegate
		{
			App.Instance.History.Changed -= changed;
		};
		Render();
	}

	private void Render()
	{
		_body.Children.Clear();
		int item = Ranges[Math.Max(0, _range.SelectedIndex)].Item2;
		List<HistoryEntry> list = App.Instance.History.Items.ToList();
		DashboardStats dashboardStats = DashboardStats.Compute(list, (item > 0) ? new DateTime?(DateTime.Today.AddDays(-(item - 1))) : null);
		DashboardStats dashboardStats2 = DashboardStats.Compute(list);
		if (list.Count == 0)
		{
			_body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Nothing here yet"), UiKit.Muted("Dictate something and your statistics will show up here."))));
			return;
		}
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 5,
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
		uniformGrid.Children.Add(Tile("Words", dashboardStats.Words.ToString("N0"), Loc.F("Dictations: {0}", dashboardStats.Sessions)));
		uniformGrid.Children.Add(Tile("Time saved", dashboardStats.HasData ? DashboardStats.FormatDuration(dashboardStats.TimeSavedSeconds) : "--", Loc.F("vs typing at {0:0} wpm", 40.0)));
		uniformGrid.Children.Add(Tile("Speaking pace", (dashboardStats.AverageWpm > 0.0) ? Loc.F("{0:0} wpm", dashboardStats.AverageWpm) : "--", Loc.F("{0} of audio", DashboardStats.FormatDuration(dashboardStats.SpeakingSeconds))));
		uniformGrid.Children.Add(Tile("Current streak", Loc.F("{0} d", dashboardStats2.CurrentStreak), Loc.F("best {0} d", dashboardStats2.BestStreak)));
		uniformGrid.Children.Add(Tile("AI enhanced", dashboardStats.EnhancedCount.ToString(), (dashboardStats.Sessions > 0) ? Loc.F("{0:0}% of dictations", 100.0 * (double)dashboardStats.EnhancedCount / (double)dashboardStats.Sessions) : ""));
		_body.Children.Add(uniformGrid);
		_body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Activity"), UiKit.Muted("Words dictated per day, last 26 weeks"), Calendar(dashboardStats2))));
		_body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Peak hours"), UiKit.Muted("When you dictate most"), PeakHours(dashboardStats))));
		_body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Model usage"), ModelUsage(dashboardStats))));
		_body.Children.Add(UiKit.Card(UiKit.Stack(UiKit.Heading("Model performance"), UiKit.Muted("Speed factor = audio length / processing time (higher is faster). Measured for recordings that stored timing."), Performance(dashboardStats))));
	}

	private static UIElement Tile(string label, string value, string sub)
	{
		Border border = UiKit.Card(UiKit.Stack(UiKit.Text(Loc.T(label), 12.0, null, muted: true), UiKit.Text(value, 24.0, FontWeights.SemiBold), UiKit.Text(sub, 11.0, null, muted: true)));
		border.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		return border;
	}

	private static UIElement Calendar(DashboardStats s)
	{
		Canvas canvas = new Canvas
		{
			Width = 472.0,
			Height = 137.0,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Left
		};
		DateTime today = DateTime.Today;
		DateTime dateTime = today.AddDays(-181.0);
		dateTime = dateTime.AddDays(0 - dateTime.DayOfWeek);
		int num = Math.Max(1, s.WordsByDay.Values.DefaultIfEmpty(0).Max());
		for (int i = 0; i < 27; i++)
		{
			for (int j = 0; j < 7; j++)
			{
				DateTime dateTime2 = dateTime.AddDays(i * 7 + j);
				if (!(dateTime2 > today))
				{
					s.WordsByDay.TryGetValue(dateTime2, out var value);
					Rectangle rectangle = new Rectangle();
					rectangle.Width = 14.0;
					rectangle.Height = 14.0;
					rectangle.RadiusX = 3.0;
					rectangle.RadiusY = 3.0;
					rectangle.ToolTip = Loc.F("{0:ddd, MMM d}: words: {1:N0}", dateTime2, value);
					Rectangle rectangle2 = rectangle;
					if (value == 0)
					{
						rectangle2.Fill = UiKit.Frozen("#22808080");
					}
					else
					{
						double num2 = Math.Min(1.0, 0.25 + 0.75 * (double)value / (double)num);
						rectangle2.Fill = new SolidColorBrush(Color.FromArgb((byte)(60.0 + 195.0 * num2), 61, 139, 253));
					}
					Canvas.SetLeft(rectangle2, i * 17);
					Canvas.SetTop(rectangle2, j * 17);
					canvas.Children.Add(rectangle2);
				}
			}
		}
		canvas.Width = 459.0;
		return canvas;
	}

	private static UIElement PeakHours(DashboardStats s)
	{
		Canvas canvas = new Canvas
		{
			Width = 672.0,
			Height = 132.0,
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Left
		};
		int num = Math.Max(1, s.HourCounts.Max());
		for (int i = 0; i < 24; i++)
		{
			double num2 = ((s.HourCounts[i] == 0) ? 2.0 : Math.Max(4.0, 110.0 * (double)s.HourCounts[i] / (double)num));
			Rectangle rectangle = new Rectangle();
			rectangle.Width = 22.0;
			rectangle.Height = num2;
			rectangle.RadiusX = 3.0;
			rectangle.RadiusY = 3.0;
			rectangle.Fill = ((s.HourCounts[i] == num) ? UiKit.Accent : UiKit.Frozen("#883D8BFD"));
			rectangle.ToolTip = Loc.F("{0:00}:00 - dictations: {1}", i, s.HourCounts[i]);
			Rectangle element = rectangle;
			Canvas.SetLeft(element, (double)i * 28.0);
			Canvas.SetTop(element, 110.0 - num2);
			canvas.Children.Add(element);
			if (i % 3 == 0)
			{
				TextBlock element2 = UiKit.Text(i.ToString("00"), 10.0, null, muted: true, wrap: false);
				Canvas.SetLeft(element2, (double)i * 28.0 + 3.0);
				Canvas.SetTop(element2, 114.0);
				canvas.Children.Add(element2);
			}
		}
		return canvas;
	}

	private static UIElement ModelUsage(DashboardStats s)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		foreach (ModelUsageRow item in s.ModelUsage.Take(8))
		{
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 3.0, 0.0, 3.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(190.0)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(130.0)
			});
			grid.Children.Add(UiKit.Text(item.Model, 12.0, null, muted: false, wrap: false));
			Grid track = new Grid
			{
				Height = 10.0,
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
			};
			track.Children.Add(new Border
			{
				Background = UiKit.Frozen("#22808080"),
				CornerRadius = new CornerRadius(5.0)
			});
			track.Children.Add(new Border
			{
				Background = UiKit.Accent,
				CornerRadius = new CornerRadius(5.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				Width = 0.0,
				Tag = item.Percent
			});
			track.SizeChanged += delegate(object _, SizeChangedEventArgs e)
			{
				if (track.Children[1] is Border { Tag: var tag } border && tag is double num)
				{
					border.Width = Math.Max(4.0, e.NewSize.Width * num / 100.0);
				}
			};
			Grid.SetColumn(track, 1);
			TextBlock element = UiKit.Text(Loc.F("{0} · {1:0}% · {2:N0}w", item.Count, item.Percent, item.Words), 11.0, null, muted: true, wrap: false);
			Grid.SetColumn(element, 2);
			grid.Children.Add(track);
			grid.Children.Add(element);
			stackPanel.Children.Add(grid);
		}
		if (s.ModelUsage.Count == 0)
		{
			stackPanel.Children.Add(UiKit.Muted("No data."));
		}
		return stackPanel;
	}

	private static UIElement Performance(DashboardStats s)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0)
		};
		if (s.ModelPerformance.Count == 0)
		{
			stackPanel.Children.Add(UiKit.Muted("No timing data yet."));
			return stackPanel;
		}
		double num = s.ModelPerformance.Max((ModelPerfRow p) => p.SpeedFactor);
		foreach (ModelPerfRow item in s.ModelPerformance)
		{
			Grid grid = new Grid
			{
				Margin = new Thickness(0.0, 3.0, 0.0, 3.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(190.0)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(190.0)
			});
			grid.Children.Add(UiKit.Text(item.Model, 12.0, null, muted: false, wrap: false));
			Grid track = new Grid
			{
				Height = 10.0,
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
			};
			track.Children.Add(new Border
			{
				Background = UiKit.Frozen("#22808080"),
				CornerRadius = new CornerRadius(5.0)
			});
			double num2 = item.SpeedFactor / num;
			track.Children.Add(new Border
			{
				Background = UiKit.Good,
				CornerRadius = new CornerRadius(5.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				Tag = num2
			});
			track.SizeChanged += delegate(object _, SizeChangedEventArgs e)
			{
				if (track.Children[1] is Border { Tag: var tag } border && tag is double num3)
				{
					border.Width = Math.Max(4.0, e.NewSize.Width * num3);
				}
			};
			Grid.SetColumn(track, 1);
			TextBlock element = UiKit.Text(Loc.F("{0:0.0}x · avg {1:0.0}s for {2:0.0}s", item.SpeedFactor, item.AvgTranscribeSeconds, item.AvgAudioSeconds), 11.0, null, muted: true, wrap: false);
			Grid.SetColumn(element, 2);
			grid.Children.Add(track);
			grid.Children.Add(element);
			stackPanel.Children.Add(grid);
		}
		return stackPanel;
	}
}
