using VoiceInk.Windows.Core;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace VoiceInk.Windows.Services;

/// <summary>
/// Button-like control that records a shortcut through the global hook (so Win keys, modifier-only keys and mouse
/// side buttons can be captured). Click, then press the shortcut. Esc cancels (except for the Cancel action).
/// </summary>
public sealed class ShortcutRecorderControl : Button
{
    readonly ShortcutService _svc;
    readonly ShortcutAction _action;
    bool _recording;

    public event Action<string>? Message; // validation / status text for the host page

    public ShortcutRecorderControl(ShortcutService svc, ShortcutAction action)
    {
        _svc = svc; _action = action;
        MinWidth = 190; Padding = new Thickness(10, 5, 10, 5); Margin = new Thickness(0, 0, 8, 0);
        HorizontalContentAlignment = HorizontalAlignment.Center;
        SetResourceReference(FrameworkElement.StyleProperty, typeof(Button)); // pick up the themed (Fluent) button style
        Click += (_, _) => Begin();
        LostKeyboardFocus += (_, _) => { if (_recording) { _svc.CancelCapture(); } };
        Unloaded += (_, _) => { if (_recording) _svc.CancelCapture(); _svc.Changed -= Refresh; };
        Loaded += (_, _) => { _svc.Changed -= Refresh; _svc.Changed += Refresh; Refresh(); };
        Refresh();
    }

    public void Refresh()
    {
        if (_recording) return;
        var s = _svc.Get(_action).Shortcut;
        Content = s == null ? Loc.T("Not set - click to record") : s.DisplayString;
        FontWeight = s == null ? FontWeights.Normal : FontWeights.SemiBold;
        if (s == null) Foreground = Brushes.Gray; else SetResourceReference(Control.ForegroundProperty, SystemColors.ControlTextBrushKey);
    }

    void Begin()
    {
        if (_recording) { _svc.CancelCapture(); return; }
        _recording = true;
        Content = Loc.T("Press shortcut... (Esc to cancel)");
        Foreground = Brushes.OrangeRed;
        _svc.BeginCapture(_action, s =>
        {
            _recording = false;
            if (s != null)
            {
                var err = _svc.TrySet(_action, s, out var with);
                Message?.Invoke(err == ShortcutError.None ? "" : ShortcutValidator.Describe(err, with));
            }
            Refresh();
        });
    }

    public void Clear()
    {
        _svc.TrySet(_action, null, out _);
        Message?.Invoke("");
        Refresh();
    }
}
