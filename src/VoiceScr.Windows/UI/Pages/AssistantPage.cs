using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.UI.Pages;

/// <summary>Assistant mode: settings plus the running conversation (with typed follow-ups).</summary>
public class AssistantPage : UserControl
{
    readonly AssistantSession _session = AssistantService.Session;
    readonly StackPanel _messages = new();
    readonly ScrollViewer _scroll;
    readonly TextBlock _info = new() { Opacity = 0.7, TextWrapping = TextWrapping.Wrap };
    readonly TextBox _input = new() { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 48, MaxHeight = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly Button _send = new() { Content = Loc.T("Send"), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Bottom };
    CancellationTokenSource? _cts;

    public AssistantPage()
    {
        var root = new Grid { Margin = new Thickness(24) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new StackPanel();
        top.Children.Add(new TextBlock { Text = Loc.T("Assistant"), FontSize = 22, FontWeight = FontWeights.Bold });
        top.Children.Add(new TextBlock
        {
            Text = Loc.T("In Assistant mode, what you say is treated as a request: the AI answers it (using the selected text, clipboard and screen as context) and the answer is pasted where you are typing. Pick Assistant mode for an app or hotkey on the Modes page."),
            TextWrapping = TextWrapping.Wrap, Opacity = 0.65, Margin = new Thickness(0, 4, 0, 8),
        });

        var cfg = EnhancementStore.Config;
        var prompts = Prompts.All(App.Instance.Settings).ToList();
        var pb = new ComboBox { Width = 260, ItemsSource = prompts, ItemTemplate = PromptTemplate() };
        pb.SelectedItem = prompts.FirstOrDefault(p => p.Id == cfg.AssistantPromptId) ?? prompts.First(p => p.Id == Prompts.AssistantId);
        pb.SelectionChanged += (_, _) => { if (pb.SelectedItem is PromptEntry p) { cfg.AssistantPromptId = p.Id; EnhancementStore.Save(); } };
        var pr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        pr.Children.Add(new TextBlock { Text = Loc.T("Assistant prompt"), Width = 120, VerticalAlignment = VerticalAlignment.Center });
        pr.Children.Add(pb);
        var clear = new Button { Content = Loc.T("Clear conversation"), Margin = new Thickness(16, 0, 0, 0) };
        clear.Click += (_, _) => { _cts?.Cancel(); _session.Reset(); };
        pr.Children.Add(clear);
        top.Children.Add(pr);
        top.Children.Add(_info);
        Grid.SetRow(top, 0);
        root.Children.Add(top);

        _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 10, 0, 10), Content = _messages };
        Grid.SetRow(_scroll, 1);
        root.Children.Add(_scroll);

        var bottom = new DockPanel();
        DockPanel.SetDock(_send, Dock.Right);
        bottom.Children.Add(_send);
        bottom.Children.Add(_input);
        Grid.SetRow(bottom, 2);
        root.Children.Add(bottom);
        Content = root;

        _send.Click += async (_, _) => await SendAsync();
        _input.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; await SendAsync(); }
        };

        _session.Messages.CollectionChanged += OnMessages;
        _session.PropertyChanged += OnSession;
        Unloaded += (_, _) => { _session.Messages.CollectionChanged -= OnMessages; _session.PropertyChanged -= OnSession; };
        Loaded += (_, _) => { _session.Messages.CollectionChanged -= OnMessages; _session.PropertyChanged -= OnSession; _session.Messages.CollectionChanged += OnMessages; _session.PropertyChanged += OnSession; Rebuild(); };
        Rebuild();
    }

    static DataTemplate PromptTemplate()
    {
        var f = new FrameworkElementFactory(typeof(TextBlock));
        f.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(".") { Converter = new PromptTitleConverter() });
        return new DataTemplate { VisualTree = f };
    }
    sealed class PromptTitleConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type t, object? p, System.Globalization.CultureInfo c) => value is PromptEntry pe ? Prompts.DisplayTitle(pe) : "";
        public object ConvertBack(object value, Type t, object? p, System.Globalization.CultureInfo c) => throw new NotSupportedException();
    }

    void OnMessages(object? s, NotifyCollectionChangedEventArgs e) => Dispatcher.Invoke(Rebuild);
    void OnSession(object? s, PropertyChangedEventArgs e) => Dispatcher.Invoke(Rebuild);

    void Rebuild()
    {
        _messages.Children.Clear();
        foreach (var m in _session.Messages)
        {
            bool user = m.Role == AssistantRole.User;
            var tb = new TextBox
            {
                Text = m.Content, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0),
                Background = System.Windows.Media.Brushes.Transparent, Padding = new Thickness(10, 6, 10, 6),
            };
            var b = new Border
            {
                Child = tb, CornerRadius = new CornerRadius(8), Margin = new Thickness(user ? 80 : 0, 4, user ? 0 : 80, 4),
                Background = user ? SystemColors.ControlLightBrush : SystemColors.ControlBrush,
                BorderBrush = SystemColors.ControlDarkBrush, BorderThickness = new Thickness(0.5),
            };
            var head = new TextBlock { Text = user ? Loc.T("You") : Loc.T("Assistant"), FontSize = 11, Opacity = 0.6, Margin = new Thickness(user ? 80 : 4, 6, 4, 0), HorizontalAlignment = user ? HorizontalAlignment.Right : HorizontalAlignment.Left };
            _messages.Children.Add(head);
            _messages.Children.Add(b);
        }
        if (_session.IsBusy) _messages.Children.Add(new TextBlock { Text = Loc.T("Thinking..."), Opacity = 0.6, Margin = new Thickness(4, 6, 0, 0) });
        if (_session.Phase == AssistantPhase.Failed && _session.Error != null)
            _messages.Children.Add(new TextBlock { Text = EnhancementFailureFormatter.Message(_session.Error), Foreground = System.Windows.Media.Brushes.IndianRed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 6, 0, 0) });
        if (_session.Messages.Count == 0 && !_session.IsBusy)
            _messages.Children.Add(new TextBlock { Text = Loc.T("No conversation yet. Use Assistant mode with your hotkey to ask something by voice."), Opacity = 0.6, Margin = new Thickness(4, 6, 0, 0) });

        _info.Text = _session.ProviderId == "" ? "" :
            Loc.F("{0} / {1}  -  prompt: {2}  -  mode: {3}", AiProviders.Find(_session.ProviderId)?.Name ?? _session.ProviderId, _session.Model, _session.PromptName, _session.ModeName);
        _send.IsEnabled = _session.CanSendFollowUp;
        _input.IsEnabled = _session.Messages.Count > 0 || _session.ProviderId != "";
        _scroll.ScrollToEnd();
    }

    async System.Threading.Tasks.Task SendAsync()
    {
        var text = _input.Text.Trim();
        if (text.Length == 0 || !_session.CanSendFollowUp) return;
        _input.Clear();
        _cts = new CancellationTokenSource();
        try { await AssistantService.SendFollowUpAsync(text, _cts.Token); }
        catch { /* error is shown through the session */ }
    }
}
