using System.Collections.Generic;

namespace VoiceScr.Windows.Services;

public class AutoLearnStore
{
	public List<AutoLearnProposal> Proposals { get; set; } = new List<AutoLearnProposal>();


	public List<string> Dismissed { get; set; } = new List<string>();

}
