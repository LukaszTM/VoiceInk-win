using System.Collections.Generic;

namespace VoiceScr.Windows.Services;

public sealed class ShortcutSettings
{
	public List<ShortcutBinding> Bindings { get; set; } = new List<ShortcutBinding>();


	public int HybridThresholdMs { get; set; } = 350;


	public bool Migrated { get; set; }

	/// <summary>Set once the main shortcut has been switched to tap-or-hold (see ShortcutService.EnsureDefaults).</summary>
	public bool TapOrHoldApplied { get; set; }
}
