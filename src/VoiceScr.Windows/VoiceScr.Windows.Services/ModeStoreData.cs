using System;
using System.Collections.Generic;

namespace VoiceScr.Windows.Services;

public class ModeStoreData
{
	public List<Mode> Modes { get; set; } = new List<Mode>();


	public Guid? ActiveId { get; set; }

	public bool Seeded { get; set; }
}
