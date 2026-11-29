using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.UI;

namespace VoiceInk.Windows.Services;

/// <summary>
/// Shows what has been said so far while a recording is still running: the
/// tail of the recording is transcribed again every few seconds with the local
/// model. The final text still comes from one pass over the whole recording.
/// </summary>
public sealed class LivePreview
{
	/// <summary>Only the last seconds are transcribed, so a pass never gets slower as the recording grows.</summary>
	private const int WindowSamples = 400000;

	private const int MinSamples = 16000;

	private CancellationTokenSource? _cts;

	/// <summary>Raised on a worker thread with the text recognised so far.</summary>
	public event Action<string>? Text;

	public void Start(AudioService audio, ResolvedConfig cfg)
	{
		Stop();
		try
		{
			if (!RecorderSettings.Current.LivePreview || !TranscriptionService.IsLocalReady(cfg.ModelId))
			{
				return;
			}
			CancellationTokenSource cts = (_cts = new CancellationTokenSource());
			Task.Run(() => LoopAsync(audio, cfg, cts.Token));
		}
		catch
		{
		}
	}

	/// <summary>Stops the preview and aborts a pass that is still running, so the final transcription is not held up.</summary>
	public void Stop()
	{
		CancellationTokenSource? cts = Interlocked.Exchange(ref _cts, null);
		try
		{
			cts?.Cancel();
		}
		catch
		{
		}
	}

	private async Task LoopAsync(AudioService audio, ResolvedConfig cfg, CancellationToken ct)
	{
		try
		{
			int minDelay = PerformanceTuning.PreviewMinDelayMs;
			int delay = minDelay;
			string last = "";
			while (!ct.IsCancellationRequested)
			{
				await Task.Delay(delay, ct);
				float[] samples = audio.Snapshot(WindowSamples);
				if (samples.Length < MinSamples)
				{
					continue;
				}
				Stopwatch sw = Stopwatch.StartNew();
				string text = await TranscriptionService.PreviewLocalAsync(samples, cfg, ct);
				if (ct.IsCancellationRequested)
				{
					break;
				}
				if (text.Length > 0 && text != last)
				{
					last = text;
					this.Text?.Invoke(text);
				}
				// Leave the CPU at least as much time idle as the pass took.
				delay = (int)Math.Clamp(sw.Elapsed.TotalMilliseconds * 2.0, minDelay, 12000.0);
			}
		}
		catch
		{
		}
	}
}
