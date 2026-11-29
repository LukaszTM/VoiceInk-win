using System;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VoiceScr.Windows.Core;

namespace VoiceScr.Windows.Services;

public static class LocalCliService
{
	public static readonly (string Name, string Command)[] Templates = new(string, string)[4]
	{
		("Pi", "pi -ne -ns -p --no-tools --system-prompt \"$VOICESCR_SYSTEM_PROMPT\" \"$VOICESCR_USER_PROMPT\""),
		("Claude", "claude -p --model claude-sonnet-5 --effort low \"$VOICESCR_FULL_PROMPT\""),
		("Codex", "codex exec -m gpt-5.6-luna -c model_reasoning_effort=low --skip-git-repo-check --ephemeral \"$VOICESCR_FULL_PROMPT\""),
		("Copilot", "copilot -p \"$VOICESCR_FULL_PROMPT\" -s --no-ask-user --available-tools=__none__")
	};

	public static string MakeFullPrompt(string system, string user)
	{
		return $"# System Message\n<SYSTEM_MESSAGE>\n{system}\n</SYSTEM_MESSAGE>\n\n# User Message Payload\n<USER_MESSAGE_PAYLOAD>\n{user}\n</USER_MESSAGE_PAYLOAD>";
	}

	public static async Task<string> RunAsync(string system, string user, CancellationToken ct)
	{
		LocalCliSettings localCli = EnhancementStore.Config.LocalCli;
		string text = (localCli.Command ?? "").Trim();
		if (text.Length == 0)
		{
			throw new EnhancementException(Loc.T("Local CLI command is not configured. Load a template or enter a command first."));
		}
		string value = MakeFullPrompt(system, user);
		TimeSpan timeout = TimeSpan.FromSeconds(Math.Max(5.0, localCli.TimeoutSeconds));
		string item = Regex.Replace(text, "\\$\\{?(VOICESCR_[A-Z_]+)\\}?", "$$env:$1");
		bool flag = Regex.IsMatch(text, "VOICESCR_(FULL|USER|SYSTEM)_PROMPT");
		ProcessStartInfo processStartInfo = new ProcessStartInfo("powershell.exe")
		{
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
			CreateNoWindow = true,
			StandardOutputEncoding = Encoding.UTF8,
			StandardErrorEncoding = Encoding.UTF8
		};
		processStartInfo.ArgumentList.Add("-NoProfile");
		processStartInfo.ArgumentList.Add("-NonInteractive");
		processStartInfo.ArgumentList.Add("-Command");
		processStartInfo.ArgumentList.Add(item);
		processStartInfo.Environment["VOICESCR_SYSTEM_PROMPT"] = system;
		processStartInfo.Environment["VOICESCR_USER_PROMPT"] = user;
		processStartInfo.Environment["VOICESCR_FULL_PROMPT"] = value;
		// Commands saved before the rename still use the old variable names.
		processStartInfo.Environment["VOICE" + "INK_SYSTEM_PROMPT"] = system;
		processStartInfo.Environment["VOICE" + "INK_USER_PROMPT"] = user;
		processStartInfo.Environment["VOICE" + "INK_FULL_PROMPT"] = value;
		using Process p = new Process
		{
			StartInfo = processStartInfo
		};
		try
		{
			p.Start();
		}
		catch (Exception ex)
		{
			throw new EnhancementException(Loc.T("Failed to execute Local CLI command: ") + ex.Message);
		}
		Task<string> outTask = p.StandardOutput.ReadToEndAsync();
		Task<string> errTask = p.StandardError.ReadToEndAsync();
		try
		{
			if (!flag)
			{
				await p.StandardInput.WriteAsync(value);
			}
			p.StandardInput.Close();
		}
		catch
		{
		}
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		cts.CancelAfter(timeout);
		try
		{
			await p.WaitForExitAsync(cts.Token);
		}
		catch (OperationCanceledException)
		{
			try
			{
				p.Kill(entireProcessTree: true);
			}
			catch
			{
			}
			if (ct.IsCancellationRequested)
			{
				throw;
			}
			throw new EnhancementException(Loc.F("Local CLI command timed out after {0} seconds.", (int)timeout.TotalSeconds));
		}
		string stdout = (await outTask).Trim();
		string text2 = (await errTask).Trim();
		if (p.ExitCode != 0)
		{
			if (text2.Contains("is not recognized", StringComparison.OrdinalIgnoreCase) || text2.Contains("CommandNotFound", StringComparison.OrdinalIgnoreCase))
			{
				throw new EnhancementException(Loc.T("Local CLI command was not found. Use an absolute path or fix your PATH. Details: ") + text2);
			}
			throw new EnhancementException((text2.Length == 0) ? $"Local CLI command failed with exit code {p.ExitCode}." : $"Local CLI command failed with exit code {p.ExitCode}: {text2}");
		}
		if (stdout.Length == 0)
		{
			throw new EnhancementException(Loc.T("Local CLI command returned empty output."));
		}
		return stdout;
	}
}
