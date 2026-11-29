using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

/// <summary>Tiny code-only UI helpers shared by the Data module pages (theme aware through SystemColors resources).</summary>
public static class UiKit
{
    public static readonly Brush Accent = Frozen("#3D8BFD");
    public static readonly Brush AccentSoft = Frozen("#553D8BFD");
    public static readonly Brush Line = Frozen("#44808080");
    public static readonly Brush Good = Frozen("#2EA043");

    public static Brush Frozen(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    public static TextBlock Text(string text, double size = 13, FontWeight? weight = null, bool muted = false, bool wrap = true)
    {
        var t = new TextBlock { Text = Loc.T(text), FontSize = size, FontWeight = weight ?? FontWeights.Normal, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };
        t.SetResourceReference(TextBlock.ForegroundProperty, muted ? SystemColors.GrayTextBrushKey : SystemColors.WindowTextBrushKey);
        return t;
    }

    public static TextBlock Title(string text) => Text(text, 22, FontWeights.SemiBold);
    public static TextBlock Heading(string text) => Text(text, 15, FontWeights.SemiBold);
    public static TextBlock Muted(string text) => Text(text, 12, muted: true);

    public static Button Btn(string text, Action onClick, bool primary = false)
    {
        var b = new Button { Content = Loc.T(text), Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
        if (primary) { b.Background = Accent; b.Foreground = Brushes.White; b.BorderBrush = Accent; }
        b.Click += (_, _) => { try { onClick(); } catch (Exception ex) { Error(ex.Message); } };
        return b;
    }

    public static Border Card(UIElement child, double padding = 14)
    {
        var b = new Border { BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(padding), Child = child, Margin = new Thickness(0, 0, 0, 12) };
        b.SetResourceReference(Border.BackgroundProperty, SystemColors.ControlBrushKey);
        return b;
    }

    public static StackPanel Row(params UIElement[] children)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
        foreach (var c in children) { if (c is FrameworkElement fe && fe.VerticalAlignment == VerticalAlignment.Stretch) fe.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(c); }
        return p;
    }

    public static StackPanel Stack(params UIElement[] children)
    {
        var p = new StackPanel();
        foreach (var c in children) p.Children.Add(c);
        return p;
    }

    public static ScrollViewer Scroll(UIElement content) => new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = content };

    public static void Info(string msg, string title = "VoiceInk") => MessageBox.Show(Loc.T(msg), Loc.T(title), MessageBoxButton.OK, MessageBoxImage.Information);
    public static void Error(string msg) => MessageBox.Show(Loc.T(msg), "VoiceInk", MessageBoxButton.OK, MessageBoxImage.Warning);
    public static bool Confirm(string msg) => MessageBox.Show(Loc.T(msg), "VoiceInk", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public static void Copy(string text)
    {
        try { Clipboard.SetText(text); } catch { }
    }
}
