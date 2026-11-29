using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public sealed class HotkeyService : IDisposable
{
	private delegate nint HookProc(int nCode, nint wParam, nint lParam);

	private const int WH_KEYBOARD_LL = 13;

	private const int WH_MOUSE_LL = 14;

	private const int WM_KEYDOWN = 256;

	private const int WM_KEYUP = 257;

	private const int WM_SYSKEYDOWN = 260;

	private const int WM_SYSKEYUP = 261;

	private const int WM_MBUTTONDOWN = 519;

	private const int WM_MBUTTONUP = 520;

	private const int WM_XBUTTONDOWN = 523;

	private const int WM_XBUTTONUP = 524;

	private const int LLKHF_INJECTED = 16;

	private const int LLMHF_INJECTED = 1;

	private readonly HookProc _kbProc;

	private readonly HookProc _mouseProc;

	private nint _kbHook;

	private nint _mouseHook;

	private bool _down;

	private int _vk;

	private bool _hold;

	public Func<int, bool, bool, bool>? RawKey;

	public Func<int, bool, bool, bool>? RawMouse;

	private Action<int>? _capture;

	public int Vk
	{
		get
		{
			return _vk;
		}
		set
		{
			_vk = value;
			this.LegacyChanged?.Invoke();
		}
	}

	public bool Hold
	{
		get
		{
			return _hold;
		}
		set
		{
			_hold = value;
			this.LegacyChanged?.Invoke();
		}
	}

	public event Action? LegacyChanged;

	public event Action? Pressed;

	public event Action? Released;

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetWindowsHookEx(int id, HookProc proc, nint hMod, uint threadId);

	[DllImport("user32.dll")]
	private static extern bool UnhookWindowsHookEx(nint hhk);

	[DllImport("user32.dll")]
	private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern nint GetModuleHandle(string? name);

	public HotkeyService(int vk, bool hold)
	{
		_vk = vk;
		_hold = hold;
		_kbProc = KbCallback;
		_mouseProc = MouseCallback;
		using Process process = Process.GetCurrentProcess();
		using ProcessModule processModule = process.MainModule;
		_kbHook = SetWindowsHookEx(13, _kbProc, GetModuleHandle(processModule.ModuleName), 0u);
	}

	public void SetLegacySilently(int vk, bool hold)
	{
		_vk = vk;
		_hold = hold;
	}

	public void SetMouseHookEnabled(bool on)
	{
		if (on && _mouseHook == IntPtr.Zero)
		{
			using (Process process = Process.GetCurrentProcess())
			{
				using ProcessModule processModule = process.MainModule;
				_mouseHook = SetWindowsHookEx(14, _mouseProc, GetModuleHandle(processModule.ModuleName), 0u);
				return;
			}
		}
		if (!on && _mouseHook != IntPtr.Zero)
		{
			UnhookWindowsHookEx(_mouseHook);
			_mouseHook = IntPtr.Zero;
		}
	}

	public void CaptureNextKey(Action<int> onKey)
	{
		_capture = onKey;
	}

	private nint KbCallback(int nCode, nint wParam, nint lParam)
	{
		if (nCode >= 0)
		{
			try
			{
				int num = Marshal.ReadInt32(lParam);
				int num2 = Marshal.ReadInt32(lParam, 8);
				int num3 = (int)wParam;
				bool flag = num3 == 256 || num3 == 260;
				bool flag2 = num3 == 257 || num3 == 261;
				bool flag3 = (num2 & 0x10) != 0;
				if (_capture != null && flag && !flag3)
				{
					Action<int>? capture = _capture;
					_capture = null;
					capture(num);
					return 1;
				}
				Func<int, bool, bool, bool> rawKey = RawKey;
				if (rawKey != null && (flag || flag2) && rawKey(num, flag, flag3))
				{
					return 1;
				}
				if (_vk != 0 && num == _vk && !flag3)
				{
					if (flag && !_down)
					{
						_down = true;
						this.Pressed?.Invoke();
					}
					else if (flag2)
					{
						_down = false;
						if (_hold)
						{
							this.Released?.Invoke();
						}
					}
				}
			}
			catch
			{
			}
		}
		return CallNextHookEx(_kbHook, nCode, wParam, lParam);
	}

	private nint MouseCallback(int nCode, nint wParam, nint lParam)
	{
		if (nCode >= 0)
		{
			try
			{
				int num = (int)wParam;
				int num2 = 0;
				bool arg = false;
				switch (num)
				{
				case 519:
					num2 = 4;
					arg = true;
					break;
				case 520:
					num2 = 4;
					break;
				case 523:
				case 524:
					num2 = ((Marshal.ReadInt32(lParam, 8) >> 16) & 0xFFFF) switch
					{
						2 => 6, 
						1 => 5, 
						_ => 0, 
					};
					arg = num == 523;
					break;
				}
				if (num2 != 0)
				{
					int num3 = Marshal.ReadInt32(lParam, 12);
					Func<int, bool, bool, bool> rawMouse = RawMouse;
					if (rawMouse != null && rawMouse(num2, arg, (num3 & 1) != 0))
					{
						return 1;
					}
				}
			}
			catch
			{
			}
		}
		return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
	}

	public static string KeyName(int vk)
	{
		switch (vk)
		{
		case 160:
			return Loc.T("Left Shift");
		case 161:
			return Loc.T("Right Shift");
		case 162:
			return Loc.T("Left Ctrl");
		case 163:
			return Loc.T("Right Ctrl");
		case 164:
			return Loc.T("Left Alt");
		case 165:
			return Loc.T("Right Alt");
		case 91:
			return Loc.T("Left Win");
		case 92:
			return Loc.T("Right Win");
		case 20:
			return "Caps Lock";
		case 19:
			return "Pause";
		case 145:
			return "Scroll Lock";
		default:
		{
			Keys keys = (Keys)vk;
			return keys.ToString();
		}
		}
	}

	public void Dispose()
	{
		if (_kbHook != IntPtr.Zero)
		{
			UnhookWindowsHookEx(_kbHook);
			_kbHook = IntPtr.Zero;
		}
		SetMouseHookEnabled(on: false);
	}
}
