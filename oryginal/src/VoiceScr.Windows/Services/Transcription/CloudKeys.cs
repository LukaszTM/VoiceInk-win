using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public class CloudKeysFile { public Dictionary<string, string> Keys { get; set; } = new(); }

/// <summary>Per-provider API keys, DPAPI-protected (CurrentUser), persisted in cloud_keys.json.</summary>
public static class CloudKeys
{
    const string FileName = "cloud_keys";

    public static string Protect(string v) => string.IsNullOrEmpty(v) ? "" :
        Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(v), null, DataProtectionScope.CurrentUser));

    public static string Unprotect(string v)
    {
        if (string.IsNullOrEmpty(v)) return "";
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(v), null, DataProtectionScope.CurrentUser)); }
        catch { return ""; }
    }

    public static string Get(string providerId)
    {
        var f = JsonStore.Load<CloudKeysFile>(FileName);
        return f.Keys.TryGetValue(providerId.ToLowerInvariant(), out var v) ? Unprotect(v) : "";
    }

    public static void Set(string providerId, string key)
    {
        var f = JsonStore.Load<CloudKeysFile>(FileName);
        var id = providerId.ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(key)) f.Keys.Remove(id); else f.Keys[id] = Protect(key.Trim());
        JsonStore.Save(FileName, f);
    }

    public static bool Has(string providerId) => !string.IsNullOrEmpty(Get(providerId));
}
