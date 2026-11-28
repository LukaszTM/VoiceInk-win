using System;

namespace VoiceInk.Windows.Services;

public class CloudException : Exception
{
	public int Status { get; }

	public CloudException(string msg, int status = 0)
		: base(msg)
	{
		Status = status;
	}
}
