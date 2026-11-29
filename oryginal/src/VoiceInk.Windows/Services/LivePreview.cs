using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using VoiceInk.Windows.Core;
using VoiceInk.Windows.UI;

namespace VoiceInk.Windows.Services;

/// <summary>
/// Shows what has been said so far while a recording is still running: the tail of the recording is
/// transcribed again every few seconds with the local model. The final text still comes from one pass over the whole recording.
/// </summary>
public sealed class LivePreview
{
    /// <summary>Only the last 25 s are transcribed, so a pass never gets slower as the recording grows.</summary>
    const int WindowSamples = 16000 * 25;
    const int MinSamples = 16000;

    /// <summary>Longest tail of the preview that is shown.</summary>
    public const int MaxChars = 180;

    CancellationTokenSource? _cts;

    /// <summary>Raised on a worker thread with the text recognised so far.</summary>
    public event Action<string>? Text;

    public void Start(AudioService audio, ResolvedConfig cfg)
    {
        Stop();
        try
        {
            if (!RecorderSettings.Current.LivePreview || !TranscriptionService.IsLocalReady(cfg.ModelId)) return;
            var cts = _cts = new CancellationTokenSource();
            Task.Run(() => LoopAsync(audio, cfg, cts.Token));
        }
        catch { /* the preview is optional */ }
    }

    /// <summary>Stops the preview and aborts a pass that is still running, so the final transcription is not held up.</summary>
    public void Stop()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        try { cts?.Cancel(); } catch { }
    }

    /// <summary>Keeps the last <see cref="MaxChars"/> characters, starting at a word boundary and marked with an ellipsis.</summary>
    public static string Tail(string? text)
    {
        text = (text ?? "").Trim();
        if (text.Length <= MaxChars) return text;
        int space = text.IndexOf(' ', text.Length - MaxChars);
        return "…" + text.Substring(space >= 0 ? space + 1 : text.Length - MaxChars);
    }

    async Task LoopAsync(AudioService audio, ResolvedConfig cfg, CancellationToken ct)
    {
        try
        {
            int minDelay = PerformanceTuning.PreviewMinDelayMs;
            int delay = minDelay;
            string last = "";
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(delay, ct);
                var samples = audio.Snapshot(WindowSamples);
                if (samples.Length < MinSamples) continue;
                var sw = Stopwatch.StartNew();
                var text = await TranscriptionService.PreviewLocalAsync(samples, cfg, ct);
                if (ct.IsCancellationRequested) break;
                if (text.Length > 0 && text != last)
                {
                    last = text;
                    Text?.Invoke(text);
                }
                delay = NextDelayMs(sw.Elapsed.TotalMilliseconds, minDelay);
            }
        }
        catch { /* cancelled or the model is unavailable */ }
    }

    /// <summary>Leaves the CPU at least as much time idle as the pass took, between the minimum and 12 s.</summary>
    public static int NextDelayMs(double passMs, int minDelayMs) => (int)Math.Clamp(passMs * 2, minDelayMs, 12000);
}
