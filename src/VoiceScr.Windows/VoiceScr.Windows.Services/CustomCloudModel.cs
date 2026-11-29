using System;
using System.Text.Json.Serialization;

namespace VoiceScr.Windows.Services;

public class CustomCloudModel
{
	public Guid Id { get; set; } = Guid.NewGuid();


	public string DisplayName { get; set; } = "";


	public string ApiEndpoint { get; set; } = "https://api.openai.com/v1/audio/transcriptions";


	public string ModelName { get; set; } = "whisper-1";


	public string ApiKeyProtected { get; set; } = "";


	public bool IsMultilingual { get; set; } = true;


	[JsonIgnore]
	public string ApiKey
	{
		get
		{
			return CloudKeys.Unprotect(ApiKeyProtected);
		}
		set
		{
			ApiKeyProtected = CloudKeys.Protect(value);
		}
	}

	[JsonIgnore]
	public string SelectionKey => "Custom:" + Id;
}
