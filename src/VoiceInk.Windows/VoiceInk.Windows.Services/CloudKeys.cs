using System;
using System.Security.Cryptography;
using System.Text;
using VoiceInk.Windows.Core;

namespace VoiceInk.Windows.Services;

public static class CloudKeys
{
	private const string FileName = "cloud_keys";

	public static string Protect(string v)
	{
		if (!string.IsNullOrEmpty(v))
		{
			return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(v), null, DataProtectionScope.CurrentUser));
		}
		return "";
	}

	public static string Unprotect(string v)
	{
		if (string.IsNullOrEmpty(v))
		{
			return "";
		}
		try
		{
			return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(v), null, DataProtectionScope.CurrentUser));
		}
		catch
		{
			return "";
		}
	}

	public static string Get(string providerId)
	{
		if (!JsonStore.Load<CloudKeysFile>("cloud_keys").Keys.TryGetValue(providerId.ToLowerInvariant(), out string value))
		{
			return "";
		}
		return Unprotect(value);
	}

	public static void Set(string providerId, string key)
	{
		CloudKeysFile cloudKeysFile = JsonStore.Load<CloudKeysFile>("cloud_keys");
		string key2 = providerId.ToLowerInvariant();
		if (string.IsNullOrWhiteSpace(key))
		{
			cloudKeysFile.Keys.Remove(key2);
		}
		else
		{
			cloudKeysFile.Keys[key2] = Protect(key.Trim());
		}
		JsonStore.Save("cloud_keys", cloudKeysFile);
	}

	public static bool Has(string providerId)
	{
		return !string.IsNullOrEmpty(Get(providerId));
	}
}
