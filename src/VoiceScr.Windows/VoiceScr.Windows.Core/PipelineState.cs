namespace VoiceScr.Windows.Core;

public enum PipelineState
{
	Idle,
	Recording,
	Transcribing,
	Enhancing,
	Pasting,
	Error
}
