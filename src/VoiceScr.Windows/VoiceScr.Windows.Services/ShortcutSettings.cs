using System.Collections.Generic;

namespace VoiceScr.Windows.Services;

public sealed class ShortcutSettings
{
	public List<ShortcutBinding> Bindings { get; set; } = new List<ShortcutBinding>();


	public int HybridThresholdMs { get; set; } = 350;


	public bool Migrated { get; set; }
}
