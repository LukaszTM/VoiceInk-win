using VoiceScr.Windows.Core;
using VoiceScr.Windows.Services;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace VoiceScr.Windows.UI;

/// <summary>
/// Mini recorder pill: cancel button, state dot, mode name, live audio visualizer bars and a timer.
/// Never takes focus (WS_EX_NOACTIVATE + WM_MOUSEACTIVATE). Placement follows <see cref="RecorderSettings"/>.
/// </summary>
public sealed class OverlayWindow : Window
{
    const int GWL_EXSTYLE = -20, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;
    const int WM_MOUSEACTIVATE = 0x0021, MA_NOACTIVATE = 3;
    static readonly IntPtr HWND_TOPMOST = new(-1);
    const uint SWP_NOSIZE = 0x1, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

    /// <summary>Most recently created overlay (lets settings pages trigger a preview).</summary>
    public static OverlayWindow? Instance { get; private set; }

    const int BarCount = 20;
    readonly TextBlock _label = new() { Foreground = Brushes.White, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0), MaxWidth = 180, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly Ellipse _dot = new() { Width = 10, Height = 10, Fill = Brushes.Tomato, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
    readonly TextBlock _timer = new() { Foreground = new SolidColorBrush(Color.FromRgb(190, 190, 195)), FontSize = 12, FontFamily = new FontFamily("Consolas"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), MinWidth = 34, Text = "0:00" };
    readonly Border _cancel = new() { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, ToolTip = Loc.T("Cancel (Esc)") };
    readonly Canvas _bars = new() { Width = BarCount * 5, Height = 24, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), ClipToBounds = true };
    readonly Rectangle[] _rects = new Rectangle[BarCount];
    readonly float[] _hist = new float[BarCount];
    readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(33) };
    readonly Stopwatch _clock = new();
    readonly Stopwatch _anim = Stopwatch.StartNew();
    readonly Border _pill;
    readonly StackPanel _root = new() { Orientation = Orientation.Vertical };
    readonly TextBlock _previewText = new() { Foreground = Brushes.White, FontSize = 13, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
    readonly Border _previewBox = new()
    {
        Background = new SolidColorBrush(Color.FromArgb(232, 28, 28, 30)), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 8, 12, 8),
        HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed, IsHitTestVisible = false
    };
    float _target, _smooth;
    bool _meter;
    int _showVersion;

    public OverlayWindow()
    {
        Instance = this;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;

        var x = new TextBlock { Text = "✕", Foreground = Brushes.White, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _cancel.Child = x;
        _cancel.MouseEnter += (_, _) => _cancel.Background = new SolidColorBrush(Color.FromArgb(110, 255, 90, 90));
        _cancel.MouseLeave += (_, _) => _cancel.Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255));
        _cancel.MouseLeftButtonUp += (_, e) => { e.Handled = true; OnCancelClicked(); };

        for (int i = 0; i < BarCount; i++)
        {
            var r = new Rectangle { Width = 3, Height = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = Brushes.White };
            Canvas.SetLeft(r, i * 5); Canvas.SetTop(r, 10.5);
            _rects[i] = r; _bars.Children.Add(r);
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(_cancel);
        row.Children.Add(_dot);
        row.Children.Add(_label);
        row.Children.Add(_bars);
        row.Children.Add(_timer);
        _pill = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(240, 28, 28, 30)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(8, 6, 16, 6),
            Child = row,
            // The shadow is costly to redraw 15-30 times a second, so low-end computers go without it.
            Effect = PerformanceTuning.LowEnd ? null : new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, Opacity = 0.45, ShadowDepth = 2 },
            Margin = new Thickness(14)
        };
        _pill.HorizontalAlignment = HorizontalAlignment.Center;
        _previewBox.Child = _previewText;
        _root.Children.Add(_previewBox);
        _root.Children.Add(_pill);
        Content = _root;

        _tick.Tick += (_, _) => Tick();
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            SetWindowLong(h, GWL_EXSTYLE, GetWindowLong(h, GWL_EXSTYLE) | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
            HwndSource.FromHwnd(h)?.AddHook(WndProc);
        };
    }

    static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_MOUSEACTIVATE) { handled = true; return (IntPtr)MA_NOACTIVATE; }
        return IntPtr.Zero;
    }

    /// <summary>Raised when the user clicks the cancel button (the overlay also cancels the pipeline itself).</summary>
    public event Action? CancelRequested;

    void OnCancelClicked()
    {
        CancelRequested?.Invoke();
        try { VoiceScr.Windows.App.Instance.Pipeline.Cancel(); } catch { }
    }

    // ------------------------------------------------------------------ public API

    public void ShowState(string text, Brush dot, bool meter)
    {
        var rs = RecorderSettings.Current;
        _label.Text = text;
        _label.Visibility = meter && !rs.ShowModeName ? Visibility.Collapsed : Visibility.Visible;
        _dot.Fill = dot;
        _cancel.Visibility = rs.ShowCancelButton ? Visibility.Visible : Visibility.Collapsed;
        _bars.Visibility = rs.ShowVisualizer || !meter ? Visibility.Visible : Visibility.Collapsed;
        _timer.Visibility = meter && rs.ShowTimer ? Visibility.Visible : Visibility.Collapsed;
        _pill.Opacity = Math.Clamp(rs.OpacityPercent, 40, 100) / 100.0;
        if (!meter || !_meter) ClearPreview();
        ArrangePreview(rs.Position == "top" || rs.Position == "cursor");

        if (meter && !_meter) { _clock.Restart(); Array.Clear(_hist); _smooth = 0; }
        _meter = meter;
        foreach (var r in _rects) r.Fill = meter ? Brushes.White : dot;

        bool wasVisible = IsVisible;
        int v = ++_showVersion;
        if (!wasVisible)
        {
            Opacity = 0;
            Show();
        }
        Place();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { if (v == _showVersion) Place(); })); // re-place once DPI/size settled
        BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
        if (!_tick.IsEnabled) { _tick.Interval = TimeSpan.FromMilliseconds(PerformanceTuning.OverlayFrameMs); _anim.Restart(); _tick.Start(); }
        Tick();
    }

    /// <summary>Shows the text recognised so far next to the pill while recording (see <see cref="LivePreview"/>).</summary>
    public void SetPreview(string text)
    {
        if (!_meter || !IsVisible) return;
        text = LivePreview.Tail(text);
        if (text.Length == 0) return;
        _previewText.Text = text;
        _previewBox.Visibility = Visibility.Visible;
        // Placed at the mouse when recording started; do not chase the cursor on every update.
        if (RecorderSettings.Current.Position == "cursor") return;
        int v = _showVersion;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => { if (v == _showVersion) Place(); }));
    }

    void ClearPreview()
    {
        _previewText.Text = "";
        _previewBox.Visibility = Visibility.Collapsed;
    }

    /// <summary>Keeps the pill where it was: the preview grows away from the screen edge (below the pill at the top, above it otherwise).</summary>
    void ArrangePreview(bool below)
    {
        int index = below ? 1 : 0;
        if (_root.Children.IndexOf(_previewBox) != index)
        {
            _root.Children.Remove(_previewBox);
            _root.Children.Insert(index, _previewBox);
        }
        _previewBox.Margin = below ? new Thickness(14, -6, 14, 14) : new Thickness(14, 14, 14, -6);
    }

    /// <summary>Thread-safe: may be called from any thread.</summary>
    public void SetLevel(float level) => _target = Math.Clamp(level, 0f, 1f);

    public void HideOverlay()
    {
        int v = ++_showVersion;
        _meter = false;
        _clock.Reset();
        if (!IsVisible) { _tick.Stop(); return; }
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(140));
        fade.Completed += (_, _) =>
        {
            if (v != _showVersion) return; // shown again meanwhile
            _tick.Stop();
            Hide();
        };
        BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>Shows a 3 second demo (used by the settings page to preview position/appearance).</summary>
    public void Preview()
    {
        ShowState(Loc.T("Preview"), Brushes.Tomato, true);
        if (RecorderSettings.Current.LivePreview) SetPreview(Loc.T("The text you dictate appears here while you speak."));
        var sw = Stopwatch.StartNew();
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        t.Tick += (_, _) =>
        {
            double s = sw.Elapsed.TotalSeconds;
            SetLevel((float)(0.45 + 0.4 * Math.Sin(s * 7) * Math.Sin(s * 2.3)));
            if (s > 3) { t.Stop(); HideOverlay(); }
        };
        t.Start();
    }

    // ------------------------------------------------------------------ animation

    void Tick()
    {
        if (_meter)
        {
            _smooth += (_target - _smooth) * 0.55f;
            _target *= 0.85f; // decay if the audio source stops delivering levels
            Array.Copy(_hist, 1, _hist, 0, BarCount - 1);
            _hist[BarCount - 1] = _smooth;
            var el = _clock.Elapsed;
            _timer.Text = $"{(int)el.TotalMinutes}:{el.Seconds:00}";
            _dot.Opacity = 0.65 + 0.35 * Math.Sin(_anim.Elapsed.TotalSeconds * 5);
        }
        else _dot.Opacity = 1;

        double t = _anim.Elapsed.TotalSeconds;
        for (int i = 0; i < BarCount; i++)
        {
            double h;
            if (_meter) h = 3 + _hist[i] * 21 * (0.75 + 0.25 * Math.Sin(i * 1.7 + t * 9));
            else h = 3 + 7 * (0.5 + 0.5 * Math.Sin(i * 0.55 - t * 6)); // processing wave
            h = Math.Clamp(h, 3, 24);
            _rects[i].Height = h;
            Canvas.SetTop(_rects[i], (24 - h) / 2);
        }
    }

    // ------------------------------------------------------------------ placement (physical pixels)

    void Place()
    {
        try
        {
            var rs = RecorderSettings.Current;
            UpdateLayout();
            var hwnd = new WindowInteropHelper(this).EnsureHandle();
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int w = (int)Math.Ceiling(ActualWidth * scale), h = (int)Math.Ceiling(ActualHeight * scale);

            var cur = System.Windows.Forms.Cursor.Position;
            System.Windows.Forms.Screen scr = rs.Screen switch
            {
                "cursor" => System.Windows.Forms.Screen.FromPoint(cur),
                "primary" => System.Windows.Forms.Screen.PrimaryScreen ?? System.Windows.Forms.Screen.AllScreens[0],
                "index" => System.Windows.Forms.Screen.AllScreens[Math.Clamp(rs.ScreenIndex, 0, System.Windows.Forms.Screen.AllScreens.Length - 1)],
                _ => ScreenOfForeground() ?? System.Windows.Forms.Screen.FromPoint(cur)
            };
            var wa = scr.WorkingArea;
            int off = (int)(rs.OffsetPx * scale);
            int x, y;
            switch (rs.Position)
            {
                case "top": x = wa.Left + (wa.Width - w) / 2; y = wa.Top + off - (int)(14 * scale); break;
                case "cursor":
                    x = cur.X - w / 2; y = cur.Y + (int)(22 * scale);
                    if (y + h > wa.Bottom) y = cur.Y - h - (int)(22 * scale);
                    break;
                default: x = wa.Left + (wa.Width - w) / 2; y = wa.Bottom - h - off + (int)(14 * scale); break;
            }
            x = Math.Clamp(x, wa.Left, Math.Max(wa.Left, wa.Right - w));
            y = Math.Clamp(y, wa.Top, Math.Max(wa.Top, wa.Bottom - h));
            SetWindowPos(hwnd, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
        }
        catch { }
    }

    static System.Windows.Forms.Screen? ScreenOfForeground()
    {
        var h = GetForegroundWindow();
        return h == IntPtr.Zero ? null : System.Windows.Forms.Screen.FromHandle(h);
    }
}
