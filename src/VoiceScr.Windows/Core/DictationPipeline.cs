using System;
using System.Threading;
using System.Threading.Tasks;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.Core;

/// <summary>
/// Orchestrates one dictation: window/mode resolve -> record -> transcribe -> dictionary -> enhance/assistant -> paste -> history.
/// All calls must happen on the UI thread.
/// </summary>
public sealed class DictationPipeline
{
    readonly AudioService _audio;
    CancellationTokenSource? _cts;
    ResolvedConfig? _cfg;
    WindowInfo? _win;
    Task<DictationContext>? _ctxTask;
    DateTime _recStart;
    float[]? _lastSamples;
    ResolvedConfig? _lastCfg;
    DictationContext? _lastCtx;
    string _lastText = "";
    readonly LivePreview _preview = new();
    /// <summary>Longest single recording. A hands-free recording that was forgotten must not fill the memory.</summary>
    public const int MaxRecordingMinutes = 60;
    CancellationTokenSource? _limitCts;

    public PipelineState State { get; private set; } = PipelineState.Idle;
    public string? ModeName => _cfg?.ModeName;
    public event Action<PipelineState, string?>? StateChanged;
    public event Action<float>? Level;
    public event Action<string>? Error;
    /// <summary>Text recognised so far while recording (raised on a worker thread).</summary>
    public event Action<string>? PreviewText;

    public DictationPipeline(AudioService audio)
    {
        _audio = audio;
        _audio.Level += l => Level?.Invoke(l);
        _preview.Text += t => PreviewText?.Invoke(t);
    }

    void Set(PipelineState s, string? msg = null)
    {
        State = s;
        StateChanged?.Invoke(s, msg);
    }

    public bool IsRecording => State == PipelineState.Recording;
    public bool IsBusy => State is PipelineState.Transcribing or PipelineState.Enhancing or PipelineState.Pasting;

    public void Start()
    {
        if (State != PipelineState.Idle) return;
        var s = App.Instance.Settings;
        try
        {
            _win = ActiveWindowService.Get();
            _cfg = ModeService.Resolve(s, _win);
            _ctxTask = _cfg.EnhanceEnabled || _cfg.IsAssistant ? ContextService.CaptureAsync(_cfg, _win) : null;
            _audio.Start(_cfg);
            _recStart = DateTime.Now;
            Set(PipelineState.Recording, _cfg.ModeName);
            TranscriptionService.PreloadLocal(_cfg.ModelId);
            _preview.Start(_audio, _cfg);
            StartLimit();
        }
        catch (Exception ex) { Fail(ex); }
    }

    /// <summary>Stops and transcribes the recording when it reaches <see cref="MaxRecordingMinutes"/>.</summary>
    void StartLimit()
    {
        _limitCts?.Cancel();
        var cts = _limitCts = new CancellationTokenSource();
        var ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        Task.Delay(TimeSpan.FromMinutes(MaxRecordingMinutes), cts.Token).ContinueWith(_ => ui.BeginInvoke(() =>
        {
            if (cts.IsCancellationRequested || State != PipelineState.Recording) return;
            Error?.Invoke(Loc.F("Recording stopped after {0} minutes (the limit for one recording).", MaxRecordingMinutes));
            _ = StopAsync();
        }), TaskContinuationOptions.OnlyOnRanToCompletion);
    }

    public void Cancel()
    {
        _limitCts?.Cancel();
        if (State == PipelineState.Recording) { _preview.Stop(); _audio.Stop(); Set(PipelineState.Idle); }
        else if (IsBusy) _cts?.Cancel();
    }

    public async Task StopAsync()
    {
        if (State != PipelineState.Recording || _cfg == null) return;
        _limitCts?.Cancel();
        _preview.Stop();
        var samples = _audio.Stop();
        var secs = (DateTime.Now - _recStart).TotalSeconds;
        if (samples.Length < 16000 * 0.4) { Set(PipelineState.Idle); return; }
        var ctx = _ctxTask != null ? await _ctxTask : new DictationContext { Window = _win };
        await ProcessAsync(samples, _cfg, ctx, secs);
    }

    /// <summary>Diagnostics: runs the full pipeline (transcribe, dictionary, enhance, paste, history) on given samples.</summary>
    public async Task RunSamplesAsync(float[] samples16k)
    {
        if (State != PipelineState.Idle) return;
        _win = ActiveWindowService.Get();
        var cfg = ModeService.Resolve(App.Instance.Settings, _win);
        await ProcessAsync(samples16k, cfg, new DictationContext { Window = _win }, samples16k.Length / 16000.0);
    }

    public async Task RetryAsync()
    {
        if (State != PipelineState.Idle || _lastSamples == null || _lastCfg == null) return;
        await ProcessAsync(_lastSamples, _lastCfg, _lastCtx ?? new DictationContext(), _lastSamples.Length / 16000.0);
    }

    public async Task PasteLastAsync()
    {
        if (State != PipelineState.Idle || _lastText.Length == 0) return;
        await PasteService.PasteAsync(_lastText, _lastCfg ?? new ResolvedConfig());
    }

    async Task ProcessAsync(float[] samples, ResolvedConfig cfg, DictationContext ctx, double secs)
    {
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _lastSamples = samples; _lastCfg = cfg; _lastCtx = ctx;
        try
        {
            Set(PipelineState.Transcribing, cfg.ModelId);
            var swT = System.Diagnostics.Stopwatch.StartNew();
            var raw = await TranscriptionService.TranscribeAsync(samples, cfg, DictionaryService.Vocabulary, ct);
            double trSecs = swT.Elapsed.TotalSeconds, enSecs = 0;
            var text = ModeService.ApplyTriggerWords(raw, cfg);
            text = DictionaryService.Apply(text);
            if (string.IsNullOrWhiteSpace(text)) { Set(PipelineState.Idle); return; }

            bool enhanced = false;
            if (cfg.IsAssistant)
            {
                Set(PipelineState.Enhancing, "Assistant");
                text = await AssistantService.AnswerAsync(text, cfg, ctx, ct);
                enhanced = true;
            }
            else if (cfg.EnhanceEnabled)
            {
                Set(PipelineState.Enhancing, cfg.AiModel);
                var swE = System.Diagnostics.Stopwatch.StartNew();
                try { text = await EnhancementService.EnhanceAsync(text, cfg, ctx, ct); enhanced = true; }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { Error?.Invoke(EnhancementFailureFormatter.Message(ex)); }
                enSecs = swE.Elapsed.TotalSeconds;
            }

            Set(PipelineState.Pasting);
            await PasteService.PasteAsync(text, cfg);
            _lastText = text;
            DictionaryService.OnTextPasted(text, ctx.Window);
            App.Instance.History.Add(new HistoryEntry
            {
                Raw = raw, Text = text, Enhanced = enhanced, Seconds = secs,
                ModelId = cfg.ModelId, ModeName = cfg.ModeName, Language = cfg.Language,
                TranscriptionSeconds = trSecs, EnhancementSeconds = enSecs,
                EnhancementModel = enhanced ? EnhancementService.ResolveProvider(cfg).Model : null,
                PromptName = enhanced ? Prompts.Find(App.Instance.Settings, cfg.PromptId).Title : null,
            }, samples);
            Set(PipelineState.Idle);
        }
        catch (OperationCanceledException) { Set(PipelineState.Idle); }
        catch (Exception ex) { Fail(ex); }
    }

    void Fail(Exception ex)
    {
        Error?.Invoke(ex.Message);
        Set(PipelineState.Idle);
    }
}
