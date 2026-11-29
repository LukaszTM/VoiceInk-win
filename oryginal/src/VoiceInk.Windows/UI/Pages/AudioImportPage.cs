using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public sealed class AudioQueueItem : INotifyPropertyChanged
{
    public string Path { get; init; } = "";
    public string Name => System.IO.Path.GetFileName(Path);
    string _status = "Waiting"; double _progress;
    public string Status { get => _status; set { _status = value; Raise(nameof(Status)); Raise(nameof(StatusText)); } }
    public string StatusText => Loc.T(_status);
    public double Progress { get => _progress; set { _progress = value; Raise(nameof(Progress)); } }
    public AudioTranscriptionResult? Result { get; set; }
    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise(string n) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

/// <summary>Transcribe audio/video files: queue, progress, result viewer, TXT/SRT export.</summary>
public class AudioImportPage : UserControl
{
    readonly ObservableCollection<AudioQueueItem> _queue = new();
    readonly ListBox _list = new() { MinHeight = 160 };
    readonly TextBox _result = new() { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, IsReadOnly = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MinHeight = 200, Padding = new Thickness(6) };
    readonly CheckBox _enhance = new() { Content = Loc.T("Enhance with AI") };
    readonly CheckBox _save = new() { Content = Loc.T("Save to history") };
    readonly Button _start, _cancel;
    readonly TextBlock _info = UiKit.Muted("");
    CancellationTokenSource? _cts;
    bool _running;

    public AudioImportPage()
    {
        var ds = DataSettings.Current;
        _enhance.IsChecked = ds.ImportEnhance; _save.IsChecked = ds.ImportSaveHistory;
        _enhance.Click += (_, _) => { ds.ImportEnhance = _enhance.IsChecked == true; DataSettings.Save(); };
        _save.Click += (_, _) => { ds.ImportSaveHistory = _save.IsChecked == true; DataSettings.Save(); };

        _list.ItemsSource = _queue;
        _list.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _list.ItemTemplate = (DataTemplate)XamlReader.Parse(
            "<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><Grid Margin='2,4'>" +
            "<Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='160'/><ColumnDefinition Width='140'/></Grid.ColumnDefinitions>" +
            "<TextBlock Text='{Binding Name}' TextTrimming='CharacterEllipsis' VerticalAlignment='Center' ToolTip='{Binding Path}'/>" +
            "<ProgressBar Grid.Column='1' Minimum='0' Maximum='1' Height='8' Margin='8,0' Value='{Binding Progress}'/>" +
            "<TextBlock Grid.Column='2' Text='{Binding StatusText}' Opacity='0.7' FontSize='12' TextTrimming='CharacterEllipsis'/></Grid></DataTemplate>");
        _list.SelectionChanged += (_, _) => ShowResult();

        _start = UiKit.Btn("Start", () => _ = RunQueue(), true);
        _cancel = UiKit.Btn("Cancel", () => _cts?.Cancel()); _cancel.IsEnabled = false;

        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 20) };
        root.Children.Add(UiKit.Title("Transcribe audio"));
        root.Children.Add(UiKit.Muted("Drop audio or video files here (mp3, m4a, wav, flac, mp4 ...). Files are transcribed one by one with the model selected in Models."));
        root.Children.Add(UiKit.Row(UiKit.Btn("Add files...", AddFiles), UiKit.Btn("Remove finished", RemoveFinished), _start, _cancel));
        root.Children.Add(UiKit.Row(_enhance, new FrameworkElement { Width = 16 }, _save));
        root.Children.Add(_list);
        root.Children.Add(_info);
        root.Children.Add(new TextBlock { Height = 10 });
        root.Children.Add(UiKit.Heading("Result"));
        root.Children.Add(_result);
        root.Children.Add(UiKit.Row(UiKit.Btn("Copy", () => UiKit.Copy(_result.Text)), UiKit.Btn("Save .txt", () => Export(false)), UiKit.Btn("Save .srt", () => Export(true))));
        Content = UiKit.Scroll(root);

        AllowDrop = true;
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files) Enqueue(files);
        };
    }

    void AddFiles()
    {
        var d = new OpenFileDialog { Multiselect = true, Filter = AudioFileTranscriptionService.FileFilter };
        if (d.ShowDialog() == true) Enqueue(d.FileNames);
    }

    void Enqueue(string[] files)
    {
        foreach (var f in files)
        {
            if (!File.Exists(f)) continue;
            if (_queue.Any(q => q.Path.Equals(f, StringComparison.OrdinalIgnoreCase) && q.Status is "Waiting" or "Failed")) continue;
            _queue.Add(new AudioQueueItem { Path = f });
        }
    }

    void RemoveFinished()
    {
        foreach (var q in _queue.Where(q => q.Status is "Done" or "Failed" or "Cancelled").ToList()) _queue.Remove(q);
    }

    async Task RunQueue()
    {
        if (_running) return;
        _running = true; _start.IsEnabled = false; _cancel.IsEnabled = true;
        var cts = _cts = new CancellationTokenSource();
        bool transcribing = false;
        try
        {
            foreach (var item in _queue.Where(q => q.Status is "Waiting" or "Failed" or "Cancelled").ToList())
            {
                if (cts.IsCancellationRequested) { item.Status = "Cancelled"; continue; }
                item.Status = "Transcribing..."; item.Progress = 0;
                _info.Text = Loc.F("Transcribing {0}...", item.Name); transcribing = true;
                var progress = new Progress<double>(p => item.Progress = p);
                try
                {
                    item.Result = await AudioFileTranscriptionService.TranscribeFileAsync(item.Path,
                        new AudioTranscriptionOptions { Enhance = _enhance.IsChecked == true, SaveToHistory = _save.IsChecked == true }, progress, cts.Token);
                    item.Status = "Done"; item.Progress = 1;
                    if (_list.SelectedItem == null) _list.SelectedItem = item; else ShowResult();
                }
                catch (OperationCanceledException) { item.Status = "Cancelled"; }
                catch (Exception ex) { item.Status = "Failed"; DataLog.Write("Import failed for " + item.Path + ": " + ex.Message); _info.Text = item.Name + ": " + ex.Message; transcribing = false; }
            }
            if (transcribing) _info.Text = Loc.T("Finished.");
        }
        finally { _running = false; _start.IsEnabled = true; _cancel.IsEnabled = false; }
    }

    void ShowResult() => _result.Text = (_list.SelectedItem as AudioQueueItem)?.Result?.Text ?? "";

    void Export(bool srt)
    {
        var item = _list.SelectedItem as AudioQueueItem;
        if (item?.Result == null) { UiKit.Info(Loc.T("Select a finished file first.")); return; }
        var d = new SaveFileDialog { Filter = srt ? Loc.T("SubRip subtitles") + " (*.srt)|*.srt" : Loc.T("Text") + " (*.txt)|*.txt", FileName = System.IO.Path.GetFileNameWithoutExtension(item.Path) + (srt ? ".srt" : ".txt") };
        if (d.ShowDialog() != true) return;
        File.WriteAllText(d.FileName, srt ? item.Result.ToSrt() : item.Result.Text, new UTF8Encoding(false));
    }
}
