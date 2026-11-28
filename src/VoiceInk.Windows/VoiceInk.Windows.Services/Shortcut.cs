using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public sealed class Shortcut : IEquatable<Shortcut>
{
	public ShortcutKind Kind { get; set; }

	public int Vk { get; set; }

	public int Modifiers { get; set; }

	[JsonIgnore]
	public ShortcutMods Mods => (ShortcutMods)Modifiers;

	[JsonIgnore]
	public ShortcutMods AllMods
	{
		get
		{
			if (Kind != ShortcutKind.ModifierOnly)
			{
				return Mods;
			}
			return Mods | GenericOf(Vk);
		}
	}

	[JsonIgnore]
	public string DisplayString
	{
		get
		{
			List<string> list = new List<string>();
			if (Kind == ShortcutKind.ModifierOnly)
			{
				if (Mods.HasFlag(ShortcutMods.Ctrl) && GenericOf(Vk) != ShortcutMods.Ctrl)
				{
					list.Add("Ctrl");
				}
				if (Mods.HasFlag(ShortcutMods.Alt) && GenericOf(Vk) != ShortcutMods.Alt)
				{
					list.Add("Alt");
				}
				if (Mods.HasFlag(ShortcutMods.Shift) && GenericOf(Vk) != ShortcutMods.Shift)
				{
					list.Add("Shift");
				}
				if (Mods.HasFlag(ShortcutMods.Win) && GenericOf(Vk) != ShortcutMods.Win)
				{
					list.Add("Win");
				}
				list.Add(HotkeyService.KeyName(Vk));
				return string.Join(" + ", list);
			}
			if (Mods.HasFlag(ShortcutMods.Ctrl))
			{
				list.Add("Ctrl");
			}
			if (Mods.HasFlag(ShortcutMods.Alt))
			{
				list.Add("Alt");
			}
			if (Mods.HasFlag(ShortcutMods.Shift))
			{
				list.Add("Shift");
			}
			if (Mods.HasFlag(ShortcutMods.Win))
			{
				list.Add("Win");
			}
			list.Add((Kind == ShortcutKind.Mouse) ? MouseName(Vk) : KeyDisplay(Vk));
			return string.Join(" + ", list);
		}
	}

	public Shortcut()
	{
	}

	public Shortcut(ShortcutKind kind, int vk, ShortcutMods mods = ShortcutMods.None)
	{
		Kind = kind;
		Vk = vk;
		Modifiers = (int)mods;
	}

	public static bool IsModifierVk(int vk)
	{
		switch (vk)
		{
		case 16:
		case 17:
		case 18:
		case 91:
		case 92:
		case 160:
		case 161:
		case 162:
		case 163:
		case 164:
		case 165:
			return true;
		default:
			return false;
		}
	}

	public static int NormalizeModifierVk(int vk)
	{
		return vk switch
		{
			16 => 160, 
			17 => 162, 
			18 => 164, 
			_ => vk, 
		};
	}

	public static ShortcutMods GenericOf(int vk)
	{
		switch (vk)
		{
		case 16:
		case 160:
		case 161:
			return ShortcutMods.Shift;
		case 17:
		case 162:
		case 163:
			return ShortcutMods.Ctrl;
		case 18:
		case 164:
		case 165:
			return ShortcutMods.Alt;
		case 91:
		case 92:
			return ShortcutMods.Win;
		default:
			return ShortcutMods.None;
		}
	}

	public static bool IsFunctionKey(int vk)
	{
		if (vk >= 112)
		{
			return vk <= 135;
		}
		return false;
	}

	public static string MouseName(int b)
	{
		return b switch
		{
			4 => Loc.T("Middle Mouse"), 
			5 => Loc.T("Mouse Back (X1)"), 
			6 => Loc.T("Mouse Forward (X2)"), 
			_ => Loc.T("Mouse ") + b, 
		};
	}

	private static string KeyDisplay(int vk)
	{
		switch (vk)
		{
		case 27:
			return "Esc";
		case 32:
			return Loc.T("Space");
		case 13:
			return "Enter";
		case 9:
			return "Tab";
		case 8:
			return "Backspace";
		case 46:
			return "Delete";
		case 45:
			return "Insert";
		case 36:
			return "Home";
		case 35:
			return "End";
		case 33:
			return "Page Up";
		case 34:
			return "Page Down";
		case 37:
			return Loc.T("Left");
		case 38:
			return Loc.T("Up");
		case 39:
			return Loc.T("Right");
		case 40:
			return Loc.T("Down");
		case 186:
			return ";";
		case 187:
			return "=";
		case 188:
			return ",";
		case 189:
			return "-";
		case 190:
			return ".";
		case 191:
			return "/";
		case 192:
			return "`";
		case 219:
			return "[";
		case 220:
			return "\\";
		case 221:
			return "]";
		case 222:
			return "'";
		case 48:
		case 49:
		case 50:
		case 51:
		case 52:
		case 53:
		case 54:
		case 55:
		case 56:
		case 57:
			return ((char)vk).ToString();
		case 65:
		case 66:
		case 67:
		case 68:
		case 69:
		case 70:
		case 71:
		case 72:
		case 73:
		case 74:
		case 75:
		case 76:
		case 77:
		case 78:
		case 79:
		case 80:
		case 81:
		case 82:
		case 83:
		case 84:
		case 85:
		case 86:
		case 87:
		case 88:
		case 89:
		case 90:
			return ((char)vk).ToString();
		case 96:
		case 97:
		case 98:
		case 99:
		case 100:
		case 101:
		case 102:
		case 103:
		case 104:
		case 105:
			return Loc.T("Num ") + (vk - 96);
		default:
			return HotkeyService.KeyName(vk);
		}
	}

	public bool Equals(Shortcut? o)
	{
		if (o != null && o.Kind == Kind && o.Vk == Vk)
		{
			return o.Modifiers == Modifiers;
		}
		return false;
	}

	public override bool Equals(object? obj)
	{
		return Equals(obj as Shortcut);
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(Kind, Vk, Modifiers);
	}

	public override string ToString()
	{
		return DisplayString;
	}
}
