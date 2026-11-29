using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public sealed class ShortcutService : IDisposable
{
	private sealed class State
	{
		public bool Down;

		public long DownAt;

		public bool IgnoreNextUp;

		/// <summary>Another key was pressed while a modifier-only shortcut was held: it was a key combination, not dictation.</summary>
		public bool Chorded;
	}

	private readonly HotkeyService _hk;

	private readonly AppSettings _app;

	private readonly Dispatcher _ui;

	private readonly Dictionary<ShortcutAction, State> _state = new Dictionary<ShortcutAction, State>();

	private readonly HashSet<int> _held = new HashSet<int>();

	private readonly HashSet<int> _swallowedKeys = new HashSet<int>();

	private readonly HashSet<int> _swallowedMouse = new HashSet<int>();

	private bool _suspendLegacy;

	private Action<Shortcut?>? _captureCb;

	private bool _captureAllowEsc;

	private bool _captureSawNonMod;

	private int _capturePeakVk;

	private HashSet<int> _capturePeak = new HashSet<int>();

	public HotkeyService LegacyHook => _hk;

	public ShortcutSettings Settings { get; private set; }

	public Func<bool> IsRecordingProvider { get; set; } = delegate
	{
		App instance = App.Instance;
		return instance != null && (instance.Pipeline?.IsRecording).GetValueOrDefault();
	};


	public Func<bool> CanCancelProvider { get; set; } = delegate
	{
		DictationPipeline dictationPipeline = App.Instance?.Pipeline;
		return dictationPipeline != null && (dictationPipeline.IsRecording || dictationPipeline.IsBusy);
	};


	public bool IsCapturing => _captureCb != null;

	public event Action? ToggleRecord;

	public event Action? PushToTalkDown;

	public event Action? PushToTalkUp;

	public event Action? Cancel;

	public event Action? PasteLast;

	public event Action? RetryLast;

	public event Action<int>? SwitchMode;

	public event Action? Changed;

	public event Action<ShortcutAction, bool>? Triggered;

	[DllImport("user32.dll")]
	private static extern short GetAsyncKeyState(int vk);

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

	private void EnsureDefaults()
	{
		bool flag = false;
		ShortcutAction[] values = Enum.GetValues<ShortcutAction>();
		foreach (ShortcutAction a in values)
		{
			if (!Settings.Bindings.Any((ShortcutBinding b) => b.Action == a))
			{
				Settings.Bindings.Add(new ShortcutBinding
				{
					Action = a,
					Mode = ((a != ShortcutAction.Secondary) ? RecordingMode.PushToTalk : RecordingMode.Toggle)
				});
				flag = true;
			}
		}
		if (!Settings.Migrated)
		{
			ShortcutBinding shortcutBinding = Get(ShortcutAction.Primary);
			shortcutBinding.Mode = (_app.HotkeyHold ? RecordingMode.Hybrid : RecordingMode.Toggle);
			Settings.TapOrHoldApplied = true;
			shortcutBinding.Shortcut = FromLegacyVk(_app.HotkeyVk);
			Get(ShortcutAction.Cancel).Shortcut = new Shortcut(ShortcutKind.Key, 27);
			Settings.Migrated = true;
			flag = true;
		}
		if (!Settings.TapOrHoldApplied)
		{
			// One key for both ways of dictating: hold it for a short phrase, tap it to
			// dictate hands-free (needed for longer texts). Applied once to the old default.
			ShortcutBinding shortcutBinding2 = Get(ShortcutAction.Primary);
			if (shortcutBinding2.Mode == RecordingMode.PushToTalk)
			{
				shortcutBinding2.Mode = RecordingMode.Hybrid;
			}
			Settings.TapOrHoldApplied = true;
			flag = true;
		}
		if (flag)
		{
			Save();
		}
	}

	private static Shortcut? FromLegacyVk(int vk)
	{
		if (vk == 0)
		{
			return null;
		}
		if (!Shortcut.IsModifierVk(vk))
		{
			return new Shortcut(ShortcutKind.Key, vk);
		}
		return new Shortcut(ShortcutKind.ModifierOnly, Shortcut.NormalizeModifierVk(vk));
	}

	private void OnLegacyChanged()
	{
		if (_suspendLegacy)
		{
			return;
		}
		_suspendLegacy = true;
		try
		{
			ShortcutBinding shortcutBinding = Get(ShortcutAction.Primary);
			if (_hk.Vk != 0)
			{
				shortcutBinding.Shortcut = FromLegacyVk(_hk.Vk);
				_hk.SetLegacySilently(0, _app.HotkeyHold);
			}
			shortcutBinding.Mode = (_app.HotkeyHold ? RecordingMode.PushToTalk : RecordingMode.Toggle);
			ResetStates();
			Save();
			this.Changed?.Invoke();
		}
		finally
		{
			_suspendLegacy = false;
		}
	}

	public ShortcutBinding Get(ShortcutAction a)
	{
		ShortcutBinding shortcutBinding = Settings.Bindings.FirstOrDefault((ShortcutBinding x) => x.Action == a);
		if (shortcutBinding == null)
		{
			shortcutBinding = new ShortcutBinding
			{
				Action = a
			};
			Settings.Bindings.Add(shortcutBinding);
		}
		return shortcutBinding;
	}

	public void Save()
	{
		try
		{
			JsonStore.Save("shortcuts", Settings);
		}
		catch
		{
		}
	}

	public ShortcutError TrySet(ShortcutAction a, Shortcut? s, out string? conflictWith)
	{
		conflictWith = null;
		if (s != null)
		{
			ShortcutError shortcutError = ShortcutValidator.Validate(s, a, Settings.Bindings, out conflictWith);
			if (shortcutError != 0)
			{
				return shortcutError;
			}
		}
		Get(a).Shortcut = s;
		ResetStates();
		Save();
		RefreshMouseHook();
		this.Changed?.Invoke();
		return ShortcutError.None;
	}

	public void SetRecordingMode(ShortcutAction a, RecordingMode m)
	{
		Get(a).Mode = m;
		ResetStates();
		Save();
		this.Changed?.Invoke();
	}

	public void SetHybridThreshold(int ms)
	{
		Settings.HybridThresholdMs = Math.Clamp(ms, 100, 1500);
		Save();
	}

	public void ResetToDefaults()
	{
		Settings = new ShortcutSettings();
		_app.HotkeyVk = 163;
		_app.HotkeyHold = true;
		EnsureDefaults();
		ResetStates();
		RefreshMouseHook();
		this.Changed?.Invoke();
	}

	private void ResetStates()
	{
		_state.Clear();
		_swallowedKeys.Clear();
		_swallowedMouse.Clear();
	}

	private void RefreshMouseHook()
	{
		_hk.SetMouseHookEnabled(IsCapturing || Settings.Bindings.Any(delegate(ShortcutBinding b)
		{
			Shortcut? shortcut = b.Shortcut;
			return shortcut != null && shortcut.Kind == ShortcutKind.Mouse;
		}));
	}

	public void BeginCapture(ShortcutAction forAction, Action<Shortcut?> done)
	{
		CancelCapture();
		_captureCb = done;
		_captureAllowEsc = forAction == ShortcutAction.Cancel;
		_captureSawNonMod = false;
		_capturePeak = new HashSet<int>();
		_capturePeakVk = 0;
		ResyncMods();
		RefreshMouseHook();
	}

	public void CancelCapture()
	{
		EndCapture(null);
	}

	private void EndCapture(Shortcut? result)
	{
		Shortcut result2 = result;
		Action<Shortcut?> cb = _captureCb;
		if (cb != null)
		{
			_captureCb = null;
			_ui.BeginInvoke((Action)delegate
			{
				cb(result2);
				RefreshMouseHook();
			});
		}
	}

	private ShortcutMods HeldMods()
	{
		ShortcutMods shortcutMods = ShortcutMods.None;
		foreach (int item in _held)
		{
			shortcutMods |= Shortcut.GenericOf(item);
		}
		return shortcutMods;
	}

	private void ResyncMods()
	{
		_held.Clear();
		int[] array = new int[8] { 160, 161, 162, 163, 164, 165, 91, 92 };
		foreach (int num in array)
		{
			if (((uint)GetAsyncKeyState(num) & 0x8000u) != 0)
			{
				_held.Add(num);
			}
		}
	}

	private bool OnKey(int vk, bool down, bool injected)
	{
		if (injected)
		{
			return false;
		}
		bool flag = Shortcut.IsModifierVk(vk);
		if (flag)
		{
			vk = Shortcut.NormalizeModifierVk(vk);
		}
		if (_captureCb != null)
		{
			return CaptureKey(vk, down, flag);
		}
		if (flag)
		{
			if (down)
			{
				_held.Add(vk);
			}
			else
			{
				_held.Remove(vk);
			}
			EvaluateModifierOnly();
			return false;
		}
		if (down)
		{
			if (_swallowedKeys.Contains(vk))
			{
				return true;
			}
			ResyncMods();
			ShortcutMods shortcutMods = HeldMods();
			foreach (ShortcutBinding binding in Settings.Bindings)
			{
				Shortcut shortcut = binding.Shortcut;
				if (shortcut != null && shortcut.Kind == ShortcutKind.Key && shortcut.Vk == vk && shortcut.Mods == shortcutMods && (binding.Action != ShortcutAction.Cancel || CanCancelProvider()) && !StateOf(binding.Action).Down)
				{
					_swallowedKeys.Add(vk);
					Fire(binding, down: true);
					return true;
				}
			}
			foreach (ShortcutBinding binding3 in Settings.Bindings)
			{
				Shortcut shortcut3 = binding3.Shortcut;
				if (shortcut3 != null && shortcut3.Kind == ShortcutKind.ModifierOnly && StateOf(binding3.Action).Down)
				{
					StateOf(binding3.Action).Chorded = true;
				}
			}
			return false;
		}
		bool result = _swallowedKeys.Remove(vk);
		foreach (ShortcutBinding binding2 in Settings.Bindings)
		{
			Shortcut shortcut2 = binding2.Shortcut;
			if (shortcut2 != null && shortcut2.Kind == ShortcutKind.Key && shortcut2.Vk == vk && StateOf(binding2.Action).Down)
			{
				Fire(binding2, down: false);
			}
		}
		return result;
	}

	private bool OnMouse(int button, bool down, bool injected)
	{
		if (injected)
		{
			return false;
		}
		if (_captureCb != null)
		{
			if (!down)
			{
				return _swallowedMouse.Remove(button);
			}
			_swallowedMouse.Add(button);
			ResyncMods();
			EndCapture(new Shortcut(ShortcutKind.Mouse, button, HeldMods()));
			return true;
		}
		if (down)
		{
			ResyncMods();
			ShortcutMods shortcutMods = HeldMods();
			foreach (ShortcutBinding binding in Settings.Bindings)
			{
				Shortcut shortcut = binding.Shortcut;
				if (shortcut != null && shortcut.Kind == ShortcutKind.Mouse && shortcut.Vk == button && shortcut.Mods == shortcutMods && (binding.Action != ShortcutAction.Cancel || CanCancelProvider()) && !StateOf(binding.Action).Down)
				{
					_swallowedMouse.Add(button);
					Fire(binding, down: true);
					return true;
				}
			}
			return false;
		}
		bool result = _swallowedMouse.Remove(button);
		foreach (ShortcutBinding binding2 in Settings.Bindings)
		{
			Shortcut shortcut2 = binding2.Shortcut;
			if (shortcut2 != null && shortcut2.Kind == ShortcutKind.Mouse && shortcut2.Vk == button && StateOf(binding2.Action).Down)
			{
				Fire(binding2, down: false);
			}
		}
		return result;
	}

	private void EvaluateModifierOnly()
	{
		ShortcutMods shortcutMods = HeldMods();
		foreach (ShortcutBinding binding in Settings.Bindings)
		{
			Shortcut shortcut = binding.Shortcut;
			if (shortcut == null)
			{
				continue;
			}
			if (shortcut.Kind == ShortcutKind.ModifierOnly)
			{
				bool flag = _held.Contains(shortcut.Vk) && shortcutMods == (shortcut.Mods | Shortcut.GenericOf(shortcut.Vk));
				State state = StateOf(binding.Action);
				if (flag && !state.Down)
				{
					if (binding.Action != ShortcutAction.Cancel || CanCancelProvider())
					{
						Fire(binding, down: true);
					}
				}
				else if (!flag && state.Down)
				{
					Fire(binding, down: false);
				}
			}
			else if (shortcut.Kind != ShortcutKind.Mouse && StateOf(binding.Action).Down && shortcutMods != shortcut.Mods)
			{
				Fire(binding, down: false);
			}
		}
	}

	private bool CaptureKey(int vk, bool down, bool isMod)
	{
		if (isMod)
		{
			if (down)
			{
				_held.Add(vk);
				if (!_captureSawNonMod && _held.Count >= _capturePeak.Count)
				{
					_capturePeak = new HashSet<int>(_held);
					_capturePeakVk = vk;
				}
			}
			else
			{
				_held.Remove(vk);
				if (!_captureSawNonMod && _held.Count == 0 && _capturePeakVk != 0)
				{
					ShortcutMods shortcutMods = ShortcutMods.None;
					foreach (int item in _capturePeak)
					{
						if (item != _capturePeakVk)
						{
							shortcutMods |= Shortcut.GenericOf(item);
						}
					}
					shortcutMods &= ~Shortcut.GenericOf(_capturePeakVk);
					EndCapture(new Shortcut(ShortcutKind.ModifierOnly, _capturePeakVk, shortcutMods));
				}
			}
			return true;
		}
		if (!down)
		{
			return true;
		}
		if (vk == 27 && !_captureAllowEsc && HeldMods() == ShortcutMods.None)
		{
			EndCapture(null);
			return true;
		}
		_captureSawNonMod = true;
		ResyncMods();
		EndCapture(new Shortcut(ShortcutKind.Key, vk, HeldMods()));
		return true;
	}

	private State StateOf(ShortcutAction a)
	{
		if (!_state.TryGetValue(a, out State value))
		{
			value = (_state[a] = new State());
		}
		return value;
	}

	private void Fire(ShortcutBinding b, bool down)
	{
		State st = StateOf(b.Action);
		st.Down = down;
		long timestamp = Stopwatch.GetTimestamp();
		if (down)
		{
			st.DownAt = timestamp;
			st.Chorded = false;
		}
		long heldMs = (down ? 0 : ((timestamp - st.DownAt) * 1000 / Stopwatch.Frequency));
		ShortcutAction action = b.Action;
		RecordingMode mode = b.Mode;
		_ui.BeginInvoke((Action)delegate
		{
			Dispatch(action, mode, down, heldMs, st);
		});
	}

	private void Dispatch(ShortcutAction a, RecordingMode mode, bool down, long heldMs, State st)
	{
		this.Triggered?.Invoke(a, down);
		if (ShortcutActions.IsRecording(a))
		{
			switch (mode)
			{
			case RecordingMode.Toggle:
				if (down)
				{
					this.ToggleRecord?.Invoke();
				}
				return;
			case RecordingMode.PushToTalk:
				if (down)
				{
					this.PushToTalkDown?.Invoke();
				}
				else
				{
					this.PushToTalkUp?.Invoke();
				}
				return;
			}
			if (down)
			{
				if (IsRecordingProvider())
				{
					st.IgnoreNextUp = true;
					this.ToggleRecord?.Invoke();
				}
				else
				{
					this.PushToTalkDown?.Invoke();
				}
			}
			else if (st.IgnoreNextUp)
			{
				st.IgnoreNextUp = false;
			}
			else if (st.Chorded)
			{
				// e.g. Right Ctrl + C: the key was part of a combination, so drop the recording it started.
				this.Cancel?.Invoke();
			}
			else if (heldMs >= Settings.HybridThresholdMs)
			{
				this.PushToTalkUp?.Invoke();
			}
		}
		else
		{
			if (!down)
			{
				return;
			}
			switch (a)
			{
			case ShortcutAction.Cancel:
				this.Cancel?.Invoke();
				return;
			case ShortcutAction.PasteLast:
				this.PasteLast?.Invoke();
				return;
			case ShortcutAction.RetryLast:
				this.RetryLast?.Invoke();
				return;
			}
			if (ShortcutActions.IsMode(a))
			{
				this.SwitchMode?.Invoke(ShortcutActions.ModeIndex(a));
			}
		}
	}

	public void Dispose()
	{
		_hk.Dispose();
	}
}
