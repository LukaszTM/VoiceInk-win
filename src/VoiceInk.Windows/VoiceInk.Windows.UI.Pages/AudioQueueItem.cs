using System.ComponentModel;
using System.IO;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;

namespace VoiceInk.Windows.UI.Pages;

public sealed class AudioQueueItem : INotifyPropertyChanged
{
	private string _status = "Waiting";

	private double _progress;

	public string Path { get; init; } = "";


	public string Name => System.IO.Path.GetFileName(Path);

	public string Status
	{
		get
		{
			return _status;
		}
		set
		{
			_status = value;
			Raise("Status");
			Raise("StatusText");
		}
	}

	public string StatusText => Loc.T(_status);

	public double Progress
	{
		get
		{
			return _progress;
		}
		set
		{
			_progress = value;
			Raise("Progress");
		}
	}

	public AudioTranscriptionResult? Result { get; set; }

	public event PropertyChangedEventHandler? PropertyChanged;

	private void Raise(string n)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
	}
}
