namespace VoiceInk.Windows.Services;

public class AppTrigger
{
	public string Name { get; set; } = "";


	public string Process { get; set; } = "";


	public string ExePath { get; set; } = "";


	public string Key
	{
		get
		{
			if (string.IsNullOrEmpty(Process))
			{
				return (ExePath ?? "").ToLowerInvariant();
			}
			return NormProc(Process);
		}
	}

	public static string NormProc(string p)
	{
		p = (p ?? "").Trim().ToLowerInvariant();
		if (!p.EndsWith(".exe"))
		{
			return p;
		}
		string text = p;
		return text.Substring(0, text.Length - 4);
	}

	public override string ToString()
	{
		if (!string.IsNullOrEmpty(Name))
		{
			return Name;
		}
		return Process;
	}
}
