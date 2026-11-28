using System.Collections.Generic;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class ShortcutValidator
{
	private static readonly (ShortcutMods m, int vk)[] Reserved = new(ShortcutMods, int)[11]
	{
		(ShortcutMods.Alt, 115),
		(ShortcutMods.Alt, 9),
		(ShortcutMods.Alt, 27),
		(ShortcutMods.Ctrl | ShortcutMods.Alt, 46),
		(ShortcutMods.Ctrl | ShortcutMods.Shift, 27),
		(ShortcutMods.Win, 76),
		(ShortcutMods.Win, 68),
		(ShortcutMods.Win, 82),
		(ShortcutMods.Win, 69),
		(ShortcutMods.Win, 9),
		(ShortcutMods.Ctrl, 27)
	};

	public static ShortcutError Validate(Shortcut s, ShortcutAction action, IEnumerable<ShortcutBinding> others, out string? conflictWith)
	{
		conflictWith = null;
		ShortcutError shortcutError = InputShape(s, action);
		if (shortcutError != 0)
		{
			return shortcutError;
		}
		if (s.Kind == ShortcutKind.Key)
		{
			(ShortcutMods, int)[] reserved = Reserved;
			for (int i = 0; i < reserved.Length; i++)
			{
				var (shortcutMods, num) = reserved[i];
				if (s.Vk == num && s.Mods == shortcutMods)
				{
					return ShortcutError.ReservedBySystem;
				}
			}
		}
		foreach (ShortcutBinding other in others)
		{
			if (other.Action != action && other.Shortcut != null && Conflicts(s, other.Shortcut))
			{
				conflictWith = ShortcutActions.DisplayName(other.Action);
				return ShortcutError.AlreadyUsed;
			}
		}
		return ShortcutError.None;
	}

	private static ShortcutError InputShape(Shortcut s, ShortcutAction action)
	{
		switch (s.Kind)
		{
		case ShortcutKind.ModifierOnly:
			if (!Shortcut.IsModifierVk(s.Vk))
			{
				return ShortcutError.PlainKeyNeedsModifier;
			}
			return ShortcutError.None;
		case ShortcutKind.Mouse:
		{
			int vk = s.Vk;
			if ((uint)(vk - 4) > 2u)
			{
				return ShortcutError.UnsupportedMouse;
			}
			return ShortcutError.None;
		}
		default:
		{
			if (action == ShortcutAction.Cancel && s.Vk == 27 && s.Mods == ShortcutMods.None)
			{
				return ShortcutError.None;
			}
			if (Shortcut.IsFunctionKey(s.Vk))
			{
				return ShortcutError.None;
			}
			if (s.Mods == ShortcutMods.None)
			{
				return ShortcutError.PlainKeyNeedsModifier;
			}
			bool flag = s.Mods == ShortcutMods.Shift;
			if (flag)
			{
				bool flag2;
				switch (s.Vk)
				{
				case 32:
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
				case 58:
				case 59:
				case 60:
				case 61:
				case 62:
				case 63:
				case 64:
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
				case 186:
				case 187:
				case 188:
				case 189:
				case 190:
				case 191:
				case 192:
				case 193:
				case 194:
				case 195:
				case 196:
				case 197:
				case 198:
				case 199:
				case 200:
				case 201:
				case 202:
				case 203:
				case 204:
				case 205:
				case 206:
				case 207:
				case 208:
				case 209:
				case 210:
				case 211:
				case 212:
				case 213:
				case 214:
				case 215:
				case 216:
				case 217:
				case 218:
				case 219:
				case 220:
				case 221:
				case 222:
				case 223:
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = flag2;
			}
			if (flag)
			{
				return ShortcutError.ShiftNeedsMoreModifiers;
			}
			return ShortcutError.None;
		}
		}
	}

	public static bool Conflicts(Shortcut a, Shortcut b)
	{
		if (a.Equals(b))
		{
			return true;
		}
		if (a.Kind == ShortcutKind.ModifierOnly && b.Kind != ShortcutKind.ModifierOnly)
		{
			return Overlaps(a, b);
		}
		if (b.Kind == ShortcutKind.ModifierOnly && a.Kind != ShortcutKind.ModifierOnly)
		{
			return Overlaps(b, a);
		}
		return false;
	}

	private static bool Overlaps(Shortcut modOnly, Shortcut other)
	{
		if (other.Kind != ShortcutKind.ModifierOnly)
		{
			return (other.Mods & modOnly.AllMods) == modOnly.AllMods;
		}
		return false;
	}

	public static string Describe(ShortcutError e, string? with)
	{
		return e switch
		{
			ShortcutError.PlainKeyNeedsModifier => Loc.T("Add a modifier (Ctrl, Alt, Shift, Win) or use a function key."), 
			ShortcutError.ShiftNeedsMoreModifiers => Loc.T("Shift + a typing key is used for typing. Add Ctrl, Alt or Win."), 
			ShortcutError.ReservedBySystem => Loc.T("That combination is reserved by Windows."), 
			ShortcutError.AlreadyUsed => Loc.F("Already used by: {0}", with), 
			ShortcutError.UnsupportedMouse => Loc.T("Only the middle button and side buttons (X1/X2) can be used."), 
			_ => "", 
		};
	}
}
