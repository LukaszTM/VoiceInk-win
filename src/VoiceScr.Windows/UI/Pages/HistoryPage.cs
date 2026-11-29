using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

/// <summary>History: search, detail panel, audio player, copy, delete, retranscribe, re-enhance, CSV export, retention settings.</summary>
public class HistoryPage : UserControl
{
    readonly HistoryStore _store = App.Instance.History;
    readonly ICollectionView _view;
    readonly TextBox _search = new() { Padding = new Thickness(4), Margin = new Thickness(0, 0, 0, 8) };
    readonly ListBox _list = new() { SelectionMode = SelectionMode.Extended, HorizontalContentAlignment = HorizontalAlignment.Stretch };
    readonly TextBlock _count = UiKit.Muted("");
    readonly StackPanel _detail = new();
    readonly TextBlock _meta = UiKit.Muted("");
    readonly TextBox _final = new() { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, IsReadOnly = true, MinHeight = 90, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(6) };
    readonly TextBox _raw = new() { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, IsReadOnly = true, MinHeight = 70, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(6) };
    readonly TextBlock _busy = UiKit.Muted("");
    readonly HistoryAudioPlayer _player = new();
    readonly Button _retranscribe, _reenhance;
    CancellationTokenSource? _cts;

    public HistoryPage()
    {
        _view = CollectionViewSource.GetDefaultView(_store.Items);
        _view.Filter = o => o is HistoryEntry e && Matches(e);
        _list.ItemsSource = _view;
        _list.ItemTemplate = (DataTemplate)XamlReader.Parse(
            "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><StackPanel Margin='2,4'>" +
            "<TextBlock Text='{Binding Preview}' TextTrimming='CharacterEllipsis' TextWrapping='Wrap' MaxHeight='38'/>" +
            "<TextBlock FontSize='11' Opacity='0.6'><Run Text='{Binding TimeText, Mode=OneWay}'/><Run Text='  ·  '/><Run Text='{Binding WordsLabel, Mode=OneTime}'/></TextBlock>" +
            "</StackPanel></DataTemplate>");
        _list.SelectionChanged += (_, _) => ShowSelected();
        _search.TextChanged += (_, _) => { _view.Refresh(); UpdateCount(); };

        _retranscribe = UiKit.Btn("Transcribe again", () => _ = RunAsync(Retranscribe));
        _reenhance = UiKit.Btn("Re-enhance", () => _ = RunAsync(ReEnhance));

        var grid = new Grid { Margin = new Thickness(24, 20, 24, 16) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());

        // left column
        var left = new Grid();
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        left.RowDefinitions.Add(new RowDefinition());
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        left.Children.Add(UiKit.Title("History"));
        var searchRow = UiKit.Stack(new TextBlock { Height = 6 }, _search);
        Grid.SetRow(searchRow, 1); left.Children.Add(searchRow);
        Grid.SetRow(_list, 2); left.Children.Add(_list);
        var toolbar = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        toolbar.Children.Add(UiKit.Btn("Export CSV", ExportCsv));
        toolbar.Children.Add(UiKit.Btn("Delete selected", DeleteSelected));
        toolbar.Children.Add(UiKit.Btn("Clear all", ClearAll));
        toolbar.Children.Add(UiKit.Btn("Cleanup...", ShowCleanup));
        var bottom = UiKit.Stack(_count, toolbar);
        Grid.SetRow(bottom, 3); left.Children.Add(bottom);
        grid.Children.Add(left);

        // right column
        _detail.Children.Add(_meta);
        _detail.Children.Add(new TextBlock { Height = 8 });
        _detail.Children.Add(UiKit.Heading("Final text"));
        _detail.Children.Add(_final);
        _detail.Children.Add(UiKit.Row(UiKit.Btn("Copy", () => UiKit.Copy(_final.Text), true), UiKit.Btn("Delete", DeleteSelected)));
        _detail.Children.Add(UiKit.Heading("Original transcript"));
        _detail.Children.Add(_raw);
        _detail.Children.Add(UiKit.Row(UiKit.Btn("Copy original", () => UiKit.Copy(_raw.Text)), _retranscribe, _reenhance));
        _detail.Children.Add(_busy);
        _detail.Children.Add(new TextBlock { Height = 8 });
        _detail.Children.Add(UiKit.Heading("Recording"));
        _detail.Children.Add(_player.Root);
        var sv = UiKit.Scroll(_detail);
        Grid.SetColumn(sv, 2);
        grid.Children.Add(sv);
        Content = grid;

        Action changed = () => Dispatcher.BeginInvoke((Action)(() => { _view.Refresh(); UpdateCount(); }));
        _store.Changed += changed;
        Unloaded += (_, _) => { _store.Changed -= changed; _player.Stop(); };
        UpdateCount();
        ShowSelected();
    }

    bool Matches(HistoryEntry e)
    {
        var q = _search.Text.Trim();
        if (q.Length == 0) return true;
        return e.Text.Contains(q, StringComparison.CurrentCultureIgnoreCase) || e.Raw.Contains(q, StringComparison.CurrentCultureIgnoreCase)
            || e.ModelId.Contains(q, StringComparison.CurrentCultureIgnoreCase) || e.ModeName.Contains(q, StringComparison.CurrentCultureIgnoreCase);
    }

    void UpdateCount() => _count.Text = Loc.F("{0} of {1} recordings  ·  words: {2:N0}", _view.Cast<object>().Count(), _store.Items.Count, _store.TotalWords);

    HistoryEntry? Current => _list.SelectedItems.Count == 1 ? _list.SelectedItem as HistoryEntry : _list.SelectedItem as HistoryEntry;

    void ShowSelected()
    {
        var e = Current;
        _player.Stop();
        _detail.IsEnabled = e != null;
        if (e == null) { _meta.Text = Loc.T("Select a recording to see details."); _final.Text = ""; _raw.Text = ""; _player.Load(null); return; }
        _meta.Text = Loc.F("{0:f}  ·  audio: {1:0.0}s  ·  words: {2}  ·  model: {3}  ·  mode: {4}  ·  language: {5}", e.Time, e.Seconds, e.Words, Fallback(e.ModelId), Fallback(e.ModeName), Fallback(e.Language))
            + (e.Enhanced ? "  ·  " + Loc.T("AI enhanced") : "") + (e.Source.StartsWith("import:") ? "  ·  " + e.Source[7..] : "");
        _final.Text = e.Text;
        _raw.Text = e.Raw;
        _player.Load(e.HasAudio ? e.AudioPath : null);
        _retranscribe.IsEnabled = e.HasAudio;
        _reenhance.IsEnabled = !string.IsNullOrWhiteSpace(e.Raw);
        _busy.Text = "";
    }

    static string Fallback(string s) => string.IsNullOrEmpty(s) ? "-" : s;

    async Task RunAsync(Func<HistoryEntry, CancellationToken, Task> job)
    {
        var e = Current; if (e == null) return;
        _cts?.Cancel(); var cts = _cts = new CancellationTokenSource();
        try { await job(e, cts.Token); }
        catch (OperationCanceledException) { _busy.Text = Loc.T("Cancelled."); }
        catch (Exception ex) { _busy.Text = ""; UiKit.Error(ex.Message); }
    }

    async Task Retranscribe(HistoryEntry e, CancellationToken ct)
    {
        var samples = HistoryStore.LoadSamples(e);
        if (samples == null) { UiKit.Info(Loc.T("The recording is no longer available.")); return; }
        var s = App.Instance.Settings;
        var cfg = new ResolvedConfig { ModelId = s.ModelName, Language = string.IsNullOrEmpty(e.Language) ? s.Language : e.Language, ModeName = e.ModeName };
        _busy.Text = Loc.F("Transcribing with {0}...", cfg.ModelId);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var raw = await TranscriptionService.TranscribeAsync(samples, cfg, DictionaryService.Vocabulary, ct);
        var text = DictionaryService.Apply(raw);
        if (string.IsNullOrWhiteSpace(text)) { _busy.Text = Loc.T("No speech detected."); return; }
        e.Raw = raw; e.Text = text; e.Enhanced = false; e.ModelId = cfg.ModelId; e.TranscriptionSeconds = sw.Elapsed.TotalSeconds;
        _store.Update(e);
        _busy.Text = Loc.T("Done.");
        ShowSelected();
    }

    async Task ReEnhance(HistoryEntry e, CancellationToken ct)
    {
        var s = App.Instance.Settings;
        var cfg = new ResolvedConfig { ModelId = e.ModelId, Language = e.Language, EnhanceEnabled = true, PromptId = s.ActivePromptId, AiModel = s.ApiModel, ModeName = e.ModeName };
        _busy.Text = Loc.T("Enhancing...");
        var t0 = DateTime.Now;
        var source = DictionaryService.Apply(e.Raw);
        var text = await EnhancementService.EnhanceAsync(source, cfg, new DictationContext(), ct);
        if (string.IsNullOrWhiteSpace(text)) { _busy.Text = Loc.T("The AI returned no text."); return; }
        e.Text = text.Trim(); e.Enhanced = true; e.EnhancementModel = cfg.AiModel; e.EnhancementSeconds = (DateTime.Now - t0).TotalSeconds;
        _store.Update(e);
        _busy.Text = Loc.T("Done.");
        ShowSelected();
    }

    void DeleteSelected()
    {
        var sel = _list.SelectedItems.Cast<HistoryEntry>().ToList();
        if (sel.Count == 0) return;
        if (!UiKit.Confirm(Loc.F("Delete {0} recording(s) and their audio?", sel.Count))) return;
        _player.Stop();
        _store.RemoveMany(sel);
    }

    void ClearAll()
    {
        if (_store.Items.Count == 0) return;
        if (!UiKit.Confirm("Delete the entire history, including saved audio?")) return;
        _player.Stop();
        _store.Clear();
    }

    void ExportCsv()
    {
        var d = new SaveFileDialog { Filter = Loc.T("CSV") + " (*.csv)|*.csv", FileName = "VoiceScr-transcription.csv" };
        if (d.ShowDialog() != true) return;
        var rows = _view.Cast<HistoryEntry>().ToList();
        HistoryStore.ExportCsv(d.FileName, rows);
        UiKit.Info(Loc.F("Exported {0} recording(s).", rows.Count));
    }

    void ShowCleanup()
    {
        var ds = DataSettings.Current;
        var w = new Window { Title = Loc.T("History cleanup"), Width = 440, Height = 330, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Window.GetWindow(this), ResizeMode = ResizeMode.NoResize };
        ThemeService.Style(w);
        var save = new CheckBox { Content = Loc.T("Save audio of each recording"), IsChecked = ds.SaveAudio, Margin = new Thickness(0, 0, 0, 10) };
        var tDays = new TextBox { Text = ds.TranscriptRetentionDays.ToString(), Width = 60, Padding = new Thickness(3) };
        var aDays = new TextBox { Text = ds.AudioRetentionDays.ToString(), Width = 60, Padding = new Thickness(3) };
        var max = new TextBox { Text = ds.MaxHistoryEntries.ToString(), Width = 60, Padding = new Thickness(3) };
        var info = UiKit.Muted(Loc.F("Audio on disk: {0:0.0} MB. Use 0 to keep forever.", _store.AudioBytes() / (1024.0 * 1024)));
        var ok = UiKit.Btn("Save and clean up now", () =>
        {
            ds.SaveAudio = save.IsChecked == true;
            ds.TranscriptRetentionDays = Math.Max(0, int.TryParse(tDays.Text, out var a) ? a : 0);
            ds.AudioRetentionDays = Math.Max(0, int.TryParse(aDays.Text, out var b) ? b : 0);
            ds.MaxHistoryEntries = Math.Max(50, int.TryParse(max.Text, out var c) ? c : 5000);
            DataSettings.Save();
            var n = _store.Sweep();
            w.Close();
            UiKit.Info(n > 0 ? Loc.F("Removed {0} old recording(s).", n) : Loc.T("Settings saved."));
        }, true);
        w.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                save,
                UiKit.Row(UiKit.Text("Delete transcripts older than (days): "), tDays),
                UiKit.Row(UiKit.Text("Delete audio older than (days): "), aDays),
                UiKit.Row(UiKit.Text("Maximum recordings kept: "), max),
                info, new TextBlock { Height = 10 }, UiKit.Row(ok, UiKit.Btn("Cancel", w.Close)),
            }
        };
        w.ShowDialog();
    }
}

/// <summary>NAudio based player (play/pause/stop + seek) used by the history detail panel.</summary>
public sealed class HistoryAudioPlayer
{
    public StackPanel Root { get; } = new() { Orientation = Orientation.Vertical };
    readonly Button _play, _stop;
    readonly Slider _pos = new() { Minimum = 0, Maximum = 1, Width = 320, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _time = UiKit.Muted("0:00 / 0:00");
    readonly TextBlock _none = UiKit.Muted("No audio saved for this recording.");
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    WaveOutEvent? _out; AudioFileReader? _reader; bool _seeking;

    public HistoryAudioPlayer()
    {
        _play = UiKit.Btn("Play", Toggle, true);
        _stop = UiKit.Btn("Stop", Stop);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
        row.Children.Add(_play); row.Children.Add(_stop); row.Children.Add(_pos); row.Children.Add(_time);
        Root.Children.Add(row);
        Root.Children.Add(_none);
        _timer.Tick += (_, _) => Tick();
        _pos.PreviewMouseLeftButtonDown += (_, _) => _seeking = true;
        _pos.PreviewMouseLeftButtonUp += (_, _) => { if (_reader != null) _reader.CurrentTime = TimeSpan.FromSeconds(_pos.Value); _seeking = false; };
    }

    string? _path;

    public void Load(string? path)
    {
        Stop();
        _path = path;
        Root.Children[0].Visibility = path == null ? Visibility.Collapsed : Visibility.Visible;
        _none.Visibility = path == null ? Visibility.Visible : Visibility.Collapsed;
        if (path != null)
        {
            try
            {
                using var r = new AudioFileReader(path);
                _pos.Maximum = Math.Max(0.1, r.TotalTime.TotalSeconds);
                _time.Text = "0:00 / " + Fmt(r.TotalTime.TotalSeconds);
            }
            catch { }
        }
    }

    void Toggle()
    {
        if (_path == null) return;
        try
        {
            if (_out != null && _out.PlaybackState == PlaybackState.Playing) { _out.Pause(); _play.Content = Loc.T("Play"); return; }
            if (_out != null && _out.PlaybackState == PlaybackState.Paused) { _out.Play(); _play.Content = Loc.T("Pause"); return; }
            _reader = new AudioFileReader(_path);
            _out = new WaveOutEvent();
            _out.Init(_reader);
            _out.PlaybackStopped += (_, _) => Root.Dispatcher.BeginInvoke((Action)(() => { if (_reader != null && _reader.CurrentTime >= _reader.TotalTime - TimeSpan.FromMilliseconds(300)) Stop(); }));
            _out.Play();
            _play.Content = Loc.T("Pause");
            _timer.Start();
        }
        catch (Exception ex) { UiKit.Error(Loc.F("Cannot play audio: {0}", ex.Message)); Stop(); }
    }

    void Tick()
    {
        if (_reader == null) return;
        var t = _reader.CurrentTime.TotalSeconds;
        if (!_seeking) _pos.Value = Math.Min(_pos.Maximum, t);
        _time.Text = Fmt(t) + " / " + Fmt(_reader.TotalTime.TotalSeconds);
    }

    public void Stop()
    {
        _timer.Stop();
        try { _out?.Stop(); } catch { }
        _out?.Dispose(); _out = null;
        _reader?.Dispose(); _reader = null;
        _play.Content = Loc.T("Play");
        _pos.Value = 0;
    }

    static string Fmt(double s) => $"{(int)s / 60}:{(int)s % 60:00}";
}
