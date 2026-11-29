using System.Collections.ObjectModel;
using System.ComponentModel;

namespace VoiceScr.Windows.Services;

public class AssistantSession : INotifyPropertyChanged
{
	private AssistantPhase _phase;

	private string? _error;

	public ObservableCollection<AssistantMessage> Messages { get; } = new ObservableCollection<AssistantMessage>();


	public AssistantPhase Phase
	{
		get
		{
			return _phase;
		}
		private set
		{
			_phase = value;
			Raise("Phase");
			Raise("IsBusy");
		}
	}

	public string? Error
	{
		get
		{
			return _error;
		}
		private set
		{
			_error = value;
			Raise("Error");
		}
	}

	public bool IsBusy
	{
		get
		{
			AssistantPhase phase = Phase;
			if (phase == AssistantPhase.Responding || phase == AssistantPhase.SendingFollowUp)
			{
				return true;
			}
			return false;
		}
	}

	public string ProviderId { get; private set; } = "";


	public string Model { get; private set; } = "";


	public string ModeName { get; private set; } = "";


	public string PromptName { get; private set; } = "";


	public string? SystemPrompt { get; private set; }

	public bool CanSendFollowUp
	{
		get
		{
			if (ProviderId != "" && Messages.Count > 0)
			{
				return !IsBusy;
			}
			return false;
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;

	private void Raise(string n)
	{
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
	}

	public void Begin(string transcript, string providerId, string model, string modeName, string promptName, string system)
	{
		ProviderId = providerId;
		Model = model;
		ModeName = modeName;
		PromptName = promptName;
		SystemPrompt = system;
		Messages.Clear();
		Error = null;
		if (!string.IsNullOrWhiteSpace(transcript))
		{
			Messages.Add(new AssistantMessage
			{
				Role = AssistantRole.User,
				Content = transcript.Trim()
			});
		}
		Phase = AssistantPhase.Responding;
		Raise("CanSendFollowUp");
	}

	public void AddUser(string text)
	{
		Messages.Add(new AssistantMessage
		{
			Role = AssistantRole.User,
			Content = text
		});
		Phase = AssistantPhase.SendingFollowUp;
		Raise("CanSendFollowUp");
	}

	public void AddAssistant(string text)
	{
		Messages.Add(new AssistantMessage
		{
			Role = AssistantRole.Assistant,
			Content = text.Trim()
		});
		Phase = AssistantPhase.Ready;
		Raise("CanSendFollowUp");
	}

	public void Fail(string message)
	{
		Error = message;
		Phase = AssistantPhase.Failed;
		Raise("CanSendFollowUp");
	}

	public void Reset()
	{
		Messages.Clear();
		string text2 = (PromptName = "");
		string text4 = (ModeName = text2);
		string providerId = (Model = text4);
		ProviderId = providerId;
		SystemPrompt = null;
		Error = null;
		Phase = AssistantPhase.Inactive;
		Raise("CanSendFollowUp");
	}
}
