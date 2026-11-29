using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

/// <summary>
/// Global shortcut engine: key combos, modifier-only keys, mouse buttons; toggle / push-to-talk / hybrid recording modes;
/// cancel, paste-last, retry-last and per-mode switch shortcuts. Settings persist in shortcuts.json.
/// All events are raised on the UI thread (never inside the hook callback).
/// </summary>
public sealed class ShortcutService : IDisposable
{
    public event Action? ToggleRecord;     // press: start or stop
    public event Action? PushToTalkDown;   // hold: start
    public event Action? PushToTalkUp;     // release: stop
    public event Action? Cancel;           // abort current recording
    public event Action? PasteLast;        // paste last transcription
    public event Action? RetryLast;        // re-transcribe last recording
    public event Action<int>? SwitchMode;  // switch active mode by index (0-based)

    /// <summary>Raised whenever bindings change (UI refresh).</summary>
    public event Action? Changed;
    /// <summary>Diagnostic feed: (action, isDown) for every trigger (used by the Shortcuts page "test" label).</summary>
    public event Action<ShortcutAction, bool>? Triggered;

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    readonly HotkeyService _hk;
    readonly AppSettings _app;
    readonly Dispatcher _ui;
    public HotkeyService LegacyHook => _hk;
    public ShortcutSettings Settings { get; private set; }

    /// <summary>True while a recording is in progress. Defaults to the app pipeline.</summary>
    public Func<bool> IsRecordingProvider { get; set; } = () => App.Instance?.Pipeline?.IsRecording == true;
    /// <summary>True when Cancel is meaningful (recording or processing). Defaults to the app pipeline.</summary>
    public Func<bool> CanCancelProvider { get; set; } = () => { var p = App.Instance?.Pipeline; return p != null && (p.IsRecording || p.IsBusy); };

    sealed class State
    {
        public bool Down;
        public long DownAt;
        public bool IgnoreNextUp;
        /// <summary>Another key was pressed while a modifier-only shortcut was held: it was a key combination, not dictation.</summary>
        public bool Chorded;
    }

    /// <summary>What releasing a tap-or-hold key does.</summary>
    public enum TapOrHoldRelease { Nothing, StopRecording, DropRecording }

    /// <summary>
    /// Release of a tap-or-hold key: the release of the press that stopped a recording is ignored, a key used in a
    /// combination (e.g. Right Ctrl + C) drops the recording it started, a long press ends the recording
    /// (push to talk) and a short tap leaves it running until the next press.
    /// </summary>
    public static TapOrHoldRelease ReleaseOfTapOrHold(bool ignoreNextUp, bool chorded, long heldMs, int thresholdMs)
    {
        if (ignoreNextUp) return TapOrHoldRelease.Nothing;
        if (chorded) return TapOrHoldRelease.DropRecording;
        return heldMs >= thresholdMs ? TapOrHoldRelease.StopRecording : TapOrHoldRelease.Nothing;
    }

    /// <summary>Mode of the main shortcut taken over from the single-key setting of earlier versions.</summary>
    public static RecordingMode ModeFromLegacy(bool hold) => hold ? RecordingMode.Hybrid : RecordingMode.Toggle;

    /// <summary>One key for both ways of dictating: push to talk, the old default, becomes tap or hold. Other modes were chosen on purpose.</summary>
    public static RecordingMode ToTapOrHold(RecordingMode mode) => mode == RecordingMode.PushToTalk ? RecordingMode.Hybrid : mode;

    readonly Dictionary<ShortcutAction, State> _state = new();
    readonly HashSet<int> _held = new();         // currently held modifier vks (specific, non-injected)
    readonly HashSet<int> _swallowedKeys = new();
    readonly HashSet<int> _swallowedMouse = new();
    bool _suspendLegacy;

    // capture
    Action<Shortcut?>? _captureCb;
    bool _captureAllowEsc;
    bool _captureSawNonMod;
    int _capturePeakVk;
    HashSet<int> _capturePeak = new();

    public bool IsCapturing => _captureCb != null;

    public ShortcutService(AppSettings s)
    {
        _app = s;
        _ui = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        Settings = JsonStore.Load<ShortcutSettings>("shortcuts");
        EnsureDefaults();

        _hk = new HotkeyService(0, s.HotkeyHold);
        _hk.RawKey = OnKey;
        _hk.RawMouse = OnMouse;
        _hk.LegacyChanged += OnLegacyChanged;
        RefreshMouseHook();
    }

    // ---------------------------------------------------------------- settings

    void EnsureDefaults()
    {
        bool dirty = false;
        foreach (var a in Enum.GetValues<ShortcutAction>())
            if (!Settings.Bindings.Any(b => b.Action == a))
            {
                Settings.Bindings.Add(new ShortcutBinding { Action = a, Mode = a == ShortcutAction.Secondary ? RecordingMode.Toggle : RecordingMode.PushToTalk });
                dirty = true;
            }

        if (!Settings.Migrated)
        {
            var p = Get(ShortcutAction.Primary);
            p.Mode = ModeFromLegacy(_app.HotkeyHold);
            Settings.TapOrHoldApplied = true;
            p.Shortcut = FromLegacyVk(_app.HotkeyVk);
            Get(ShortcutAction.Cancel).Shortcut = new Shortcut(ShortcutKind.Key, 0x1B);
            Settings.Migrated = true;
            dirty = true;
        }
        if (!Settings.TapOrHoldApplied)
        {
            // Applied once to the old default, so a later choice of push to talk is kept.
            var p = Get(ShortcutAction.Primary);
            p.Mode = ToTapOrHold(p.Mode);
            Settings.TapOrHoldApplied = true;
            dirty = true;
        }
        if (dirty) Save();
    }

    static Shortcut? FromLegacyVk(int vk)
    {
        if (vk == 0) return null;
        return Shortcut.IsModifierVk(vk)
            ? new Shortcut(ShortcutKind.ModifierOnly, Shortcut.NormalizeModifierVk(vk))
            : new Shortcut(ShortcutKind.Key, vk);
    }

    void OnLegacyChanged()
    {
        if (_suspendLegacy) return;
        _suspendLegacy = true;
        try
        {
            var p = Get(ShortcutAction.Primary);
            if (_hk.Vk != 0)
            {
                p.Shortcut = FromLegacyVk(_hk.Vk);
                _hk.SetLegacySilently(0, _app.HotkeyHold);
            }
            p.Mode = _app.HotkeyHold ? RecordingMode.PushToTalk : RecordingMode.Toggle;
            ResetStates();
            Save();
            Changed?.Invoke();
        }
        finally { _suspendLegacy = false; }
    }

    public ShortcutBinding Get(ShortcutAction a)
    {
        var b = Settings.Bindings.FirstOrDefault(x => x.Action == a);
        if (b == null) { b = new ShortcutBinding { Action = a }; Settings.Bindings.Add(b); }
        return b;
    }

    public void Save()
    {
        try { JsonStore.Save("shortcuts", Settings); } catch { }
    }

    /// <summary>Validates and assigns (null clears). Returns the error (None on success).</summary>
    public ShortcutError TrySet(ShortcutAction a, Shortcut? s, out string? conflictWith)
    {
        conflictWith = null;
        if (s != null)
        {
            var e = ShortcutValidator.Validate(s, a, Settings.Bindings, out conflictWith);
            if (e != ShortcutError.None) return e;
        }
        Get(a).Shortcut = s;
        ResetStates();
        Save();
        RefreshMouseHook();
        Changed?.Invoke();
        return ShortcutError.None;
    }

    public void SetRecordingMode(ShortcutAction a, RecordingMode m) { Get(a).Mode = m; ResetStates(); Save(); Changed?.Invoke(); }
    public void SetHybridThreshold(int ms) { Settings.HybridThresholdMs = Math.Clamp(ms, 100, 1500); Save(); }

    public void ResetToDefaults()
    {
        Settings = new ShortcutSettings();
        _app.HotkeyVk = 0xA3; _app.HotkeyHold = true;
        EnsureDefaults();
        ResetStates();
        RefreshMouseHook();
        Changed?.Invoke();
    }

    void ResetStates() { _state.Clear(); _swallowedKeys.Clear(); _swallowedMouse.Clear(); }

    void RefreshMouseHook()
        => _hk.SetMouseHookEnabled(IsCapturing || Settings.Bindings.Any(b => b.Shortcut?.Kind == ShortcutKind.Mouse));

    // ---------------------------------------------------------------- capture

    /// <summary>
    /// Records the next shortcut the user performs (swallowing it). Callback gets null if cancelled (Esc, except for
    /// the Cancel action) or <see cref="CancelCapture"/> was called.
    /// </summary>
    public void BeginCapture(ShortcutAction forAction, Action<Shortcut?> done)
    {
        CancelCapture();
        _captureCb = done;
        _captureAllowEsc = forAction == ShortcutAction.Cancel;
        _captureSawNonMod = false; _capturePeak = new(); _capturePeakVk = 0;
        ResyncMods();
        RefreshMouseHook();
    }

    public void CancelCapture() => EndCapture(null);

    void EndCapture(Shortcut? result)
    {
        var cb = _captureCb;
        if (cb == null) return;
        _captureCb = null;
        _ui.BeginInvoke(() => { cb(result); RefreshMouseHook(); });
    }

    // ---------------------------------------------------------------- hooks

    ShortcutMods HeldMods()
    {
        var m = ShortcutMods.None;
        foreach (var v in _held) m |= Shortcut.GenericOf(v);
        return m;
    }

    void ResyncMods()
    {
        _held.Clear();
        foreach (var v in new[] { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C })
            if ((GetAsyncKeyState(v) & 0x8000) != 0) _held.Add(v);
    }

    bool OnKey(int vk, bool down, bool injected)
    {
        if (injected) return false;
        bool isMod = Shortcut.IsModifierVk(vk);
        if (isMod) vk = Shortcut.NormalizeModifierVk(vk);

        if (_captureCb != null) return CaptureKey(vk, down, isMod);

        if (isMod)
        {
            if (down) _held.Add(vk); else _held.Remove(vk);
            EvaluateModifierOnly();
            return false;
        }

        if (down)
        {
            if (_swallowedKeys.Contains(vk)) return true; // auto-repeat of a swallowed key
            ResyncMods();
            var mods = HeldMods();
            foreach (var b in Settings.Bindings)
            {
                var s = b.Shortcut;
                if (s == null || s.Kind != ShortcutKind.Key || s.Vk != vk || s.Mods != mods) continue;
                if (b.Action == ShortcutAction.Cancel && !CanCancelProvider()) continue;
                var st = StateOf(b.Action);
                if (st.Down) continue;
                _swallowedKeys.Add(vk);
                Fire(b, true);
                return true;
            }
            // A key pressed while a modifier-only shortcut is held makes it a key combination.
            foreach (var b in Settings.Bindings)
                if (b.Shortcut is { Kind: ShortcutKind.ModifierOnly } && StateOf(b.Action).Down) StateOf(b.Action).Chorded = true;
            return false;
        }
        else
        {
            bool swallow = _swallowedKeys.Remove(vk);
            foreach (var b in Settings.Bindings)
                if (b.Shortcut is { Kind: ShortcutKind.Key } s && s.Vk == vk && StateOf(b.Action).Down) Fire(b, false);
            return swallow;
        }
    }

    bool OnMouse(int button, bool down, bool injected)
    {
        if (injected) return false;
        if (_captureCb != null)
        {
            if (!down) return _swallowedMouse.Remove(button);
            _swallowedMouse.Add(button);
            ResyncMods();
            EndCapture(new Shortcut(ShortcutKind.Mouse, button, HeldMods()));
            return true;
        }
        if (down)
        {
            ResyncMods();
            var mods = HeldMods();
            foreach (var b in Settings.Bindings)
            {
                var s = b.Shortcut;
                if (s == null || s.Kind != ShortcutKind.Mouse || s.Vk != button || s.Mods != mods) continue;
                if (b.Action == ShortcutAction.Cancel && !CanCancelProvider()) continue;
                if (StateOf(b.Action).Down) continue;
                _swallowedMouse.Add(button);
                Fire(b, true);
                return true;
            }
            return false;
        }
        bool swallow = _swallowedMouse.Remove(button);
        foreach (var b in Settings.Bindings)
            if (b.Shortcut is { Kind: ShortcutKind.Mouse } s && s.Vk == button && StateOf(b.Action).Down) Fire(b, false);
        return swallow;
    }

    void EvaluateModifierOnly()
    {
        var held = HeldMods();
        foreach (var b in Settings.Bindings)
        {
            var s = b.Shortcut;
            if (s == null) continue;
            if (s.Kind == ShortcutKind.ModifierOnly)
            {
                bool active = _held.Contains(s.Vk) && held == (s.Mods | Shortcut.GenericOf(s.Vk));
                var st = StateOf(b.Action);
                if (active && !st.Down)
                {
                    if (b.Action == ShortcutAction.Cancel && !CanCancelProvider()) continue;
                    Fire(b, true);
                }
                else if (!active && st.Down) Fire(b, false);
            }
            else if (s.Kind != ShortcutKind.Mouse && StateOf(b.Action).Down && held != s.Mods)
                Fire(b, false); // required modifier released while the key is still held
        }
    }

    bool CaptureKey(int vk, bool down, bool isMod)
    {
        if (isMod)
        {
            if (down)
            {
                _held.Add(vk);
                if (!_captureSawNonMod && _held.Count >= _capturePeak.Count) { _capturePeak = new HashSet<int>(_held); _capturePeakVk = vk; }
            }
            else
            {
                _held.Remove(vk);
                if (!_captureSawNonMod && _held.Count == 0 && _capturePeakVk != 0)
                {
                    // released everything without pressing a normal key -> modifier-only shortcut
                    var extra = ShortcutMods.None;
                    foreach (var v in _capturePeak) if (v != _capturePeakVk) extra |= Shortcut.GenericOf(v);
                    extra &= ~Shortcut.GenericOf(_capturePeakVk);
                    EndCapture(new Shortcut(ShortcutKind.ModifierOnly, _capturePeakVk, extra));
                }
            }
            return true;
        }
        if (!down) return true;
        if (vk == 0x1B && !_captureAllowEsc && HeldMods() == ShortcutMods.None) { EndCapture(null); return true; }
        _captureSawNonMod = true;
        ResyncMods();
        EndCapture(new Shortcut(ShortcutKind.Key, vk, HeldMods()));
        return true;
    }

    // ---------------------------------------------------------------- dispatch

    State StateOf(ShortcutAction a)
    {
        if (!_state.TryGetValue(a, out var s)) _state[a] = s = new State();
        return s;
    }

    void Fire(ShortcutBinding b, bool down)
    {
        var st = StateOf(b.Action);
        st.Down = down;
        long now = Stopwatch.GetTimestamp();
        if (down) { st.DownAt = now; st.Chorded = false; }
        long heldMs = down ? 0 : (now - st.DownAt) * 1000 / Stopwatch.Frequency;
        var action = b.Action; var mode = b.Mode;
        _ui.BeginInvoke(() => Dispatch(action, mode, down, heldMs, st));
    }

    void Dispatch(ShortcutAction a, RecordingMode mode, bool down, long heldMs, State st)
    {
        Triggered?.Invoke(a, down);
        if (ShortcutActions.IsRecording(a))
        {
            switch (mode)
            {
                case RecordingMode.Toggle:
                    if (down) ToggleRecord?.Invoke();
                    break;
                case RecordingMode.PushToTalk:
                    if (down) PushToTalkDown?.Invoke(); else PushToTalkUp?.Invoke();
                    break;
                default: // Tap or hold: tap = toggle, hold = push-to-talk
                    if (down)
                    {
                        if (IsRecordingProvider()) { st.IgnoreNextUp = true; ToggleRecord?.Invoke(); }
                        else PushToTalkDown?.Invoke();
                    }
                    else
                    {
                        var release = ReleaseOfTapOrHold(st.IgnoreNextUp, st.Chorded, heldMs, Settings.HybridThresholdMs);
                        st.IgnoreNextUp = false;
                        if (release == TapOrHoldRelease.StopRecording) PushToTalkUp?.Invoke();
                        else if (release == TapOrHoldRelease.DropRecording) Cancel?.Invoke(); // e.g. Right Ctrl + C
                        // short tap: recording keeps running until the next press
                    }
                    break;
            }
            return;
        }
        if (!down) return;
        switch (a)
        {
            case ShortcutAction.Cancel: Cancel?.Invoke(); break;
            case ShortcutAction.PasteLast: PasteLast?.Invoke(); break;
            case ShortcutAction.RetryLast: RetryLast?.Invoke(); break;
            default: if (ShortcutActions.IsMode(a)) SwitchMode?.Invoke(ShortcutActions.ModeIndex(a)); break;
        }
    }

    public void Dispose() => _hk.Dispose();
}
