using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace VoiceScr.Windows.Services;

public class ProviderSettings
{
	public string ApiKeyProtected { get; set; } = "";


	public string Model { get; set; } = "";


	public string BaseUrl { get; set; } = "";


	public List<string> ExtraModels { get; set; } = new List<string>();


	[JsonIgnore]
	public string ApiKey
	{
		get
		{
			if (string.IsNullOrEmpty(ApiKeyProtected))
			{
				return "";
			}
			try
			{
				return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ApiKeyProtected), null, DataProtectionScope.CurrentUser));
			}
			catch
			{
				return "";
			}
		}
		set
		{
			ApiKeyProtected = (string.IsNullOrEmpty(value) ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser)));
		}
	}
}
