using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace VoiceScr.Windows.Services;

public static class TextPaster
{
	private struct INPUT
	{
		public uint type;

		public InputUnion u;
	}

	[StructLayout(LayoutKind.Explicit)]
	private struct InputUnion
	{
		[FieldOffset(0)]
		public MOUSEINPUT mi;

		[FieldOffset(0)]
		public KEYBDINPUT ki;
	}

	private struct MOUSEINPUT
	{
		public int dx;

		public int dy;

		public uint mouseData;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	private struct KEYBDINPUT
	{
		public ushort wVk;

		public ushort wScan;

		public uint dwFlags;

		public uint time;

		public nint dwExtraInfo;
	}

	private const uint KEYEVENTF_KEYUP = 2u;

	private const uint KEYEVENTF_UNICODE = 4u;

	private const uint KEYEVENTF_EXTENDEDKEY = 1u;

	public const ushort VK_CONTROL = 17;

	public const ushort VK_SHIFT = 16;

	public const ushort VK_RETURN = 13;

	public const ushort VK_V = 86;

	[DllImport("user32.dll", SetLastError = true)]
	private static extern uint SendInput(uint n, INPUT[] inputs, int size);

	private static INPUT Key(ushort vk, bool up)
	{
		INPUT result = default(INPUT);
		result.type = 1u;
		result.u = new InputUnion
		{
			ki = new KEYBDINPUT
			{
				wVk = vk,
				dwFlags = (up ? 2u : 0u)
			}
		};
		return result;
	}

	private static INPUT Uni(char c, bool up)
	{
		INPUT result = default(INPUT);
		result.type = 1u;
		result.u = new InputUnion
		{
			ki = new KEYBDINPUT
			{
				wVk = 0,
				wScan = c,
				dwFlags = (4u | (up ? 2u : 0u))
			}
		};
		return result;
	}

	private static bool Send(List<INPUT> l)
	{
		if (l.Count != 0)
		{
			return SendInput((uint)l.Count, l.ToArray(), Marshal.SizeOf<INPUT>()) == l.Count;
		}
		return true;
	}

	public static bool Chord(ushort key, params ushort[] modifiers)
	{
		List<INPUT> list = new List<INPUT>();
		foreach (ushort vk in modifiers)
		{
			list.Add(Key(vk, up: false));
		}
		list.Add(Key(key, up: false));
		list.Add(Key(key, up: true));
		for (int num = modifiers.Length - 1; num >= 0; num--)
		{
			list.Add(Key(modifiers[num], up: true));
		}
		return Send(list);
	}

	public static bool CtrlV()
	{
		return Chord(86, 17);
	}

	public static bool CtrlShiftV()
	{
		return Chord(86, 17, 16);
	}

	public static async Task<bool> TypeAsync(string text, bool newlineAsShiftEnter, int delayPerChunkMs = 2)
	{
		List<INPUT> batch = new List<INPUT>();
		bool ok = true;
		int count = 0;
		foreach (char c in text)
		{
			if (c == '\r')
			{
				continue;
			}
			switch (c)
			{
			case '\n':
				if (newlineAsShiftEnter)
				{
					batch.Add(Key(16, up: false));
				}
				batch.Add(Key(13, up: false));
				batch.Add(Key(13, up: true));
				if (newlineAsShiftEnter)
				{
					batch.Add(Key(16, up: true));
				}
				break;
			case '\t':
				batch.Add(Key(9, up: false));
				batch.Add(Key(9, up: true));
				break;
			default:
				batch.Add(Uni(c, up: false));
				batch.Add(Uni(c, up: true));
				break;
			}
			int num = count + 1;
			count = num;
			if (num >= 40)
			{
				ok &= Send(batch);
				batch.Clear();
				count = 0;
				if (delayPerChunkMs > 0)
				{
					await Task.Delay(delayPerChunkMs);
				}
			}
		}
		return ok & Send(batch);
	}

	public static Task PasteAsync(string text, bool restoreClipboard)
	{
		return PasteService.PasteClipboardAsync(text, restoreClipboard, ctrlShift: false);
	}
}
