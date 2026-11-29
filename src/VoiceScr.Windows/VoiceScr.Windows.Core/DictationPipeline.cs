using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using VoiceScr.Windows.Services;

namespace VoiceScr.Windows.Core;

public sealed class DictationPipeline
{
	private readonly AudioService _audio;

	private CancellationTokenSource? _cts;

	private ResolvedConfig? _cfg;

	private WindowInfo? _win;

	private Task<DictationContext>? _ctxTask;

	private DateTime _recStart;

	private float[]? _lastSamples;

	private ResolvedConfig? _lastCfg;

	private DictationContext? _lastCtx;

	private string _lastText = "";

	private readonly LivePreview _preview = new LivePreview();

	/// <summary>Longest single recording. A hands-free recording that was forgotten must not fill the memory.</summary>
	private const int MaxRecordingMinutes = 60;

	private CancellationTokenSource? _limitCts;

	public PipelineState State { get; private set; }

	public string? ModeName => _cfg?.ModeName;

	public bool IsRecording => State == PipelineState.Recording;

	public bool IsBusy
	{
		get
		{
			PipelineState state = State;
			if ((uint)(state - 2) <= 2u)
			{
				return true;
			}
			return false;
		}
	}

	public event Action<PipelineState, string?>? StateChanged;

	public event Action<float>? Level;

	public event Action<string>? Error;

	/// <summary>Text recognised so far while recording (raised on a worker thread).</summary>
	public event Action<string>? PreviewText;

	public DictationPipeline(AudioService audio)
	{
		_audio = audio;
		_audio.Level += delegate(float l)
		{
			this.Level?.Invoke(l);
		};
		_preview.Text += delegate(string t)
		{
			this.PreviewText?.Invoke(t);
		};
	}

	private void Set(PipelineState s, string? msg = null)
	{
		State = s;
		this.StateChanged?.Invoke(s, msg);
	}

	public void Start()
	{
		if (State != 0)
		{
			return;
		}
		AppSettings settings = App.Instance.Settings;
		try
		{
			_win = ActiveWindowService.Get();
			_cfg = ModeService.Resolve(settings, _win);
			_ctxTask = ((_cfg.EnhanceEnabled || _cfg.IsAssistant) ? ContextService.CaptureAsync(_cfg, _win) : null);
			_audio.Start(_cfg);
			_recStart = DateTime.Now;
			Set(PipelineState.Recording, _cfg.ModeName);
			TranscriptionService.PreloadLocal(_cfg.ModelId);
			_preview.Start(_audio, _cfg);
			StartLimit();
		}
		catch (Exception ex)
		{
			Fail(ex);
		}
	}

	private void StartLimit()
	{
		_limitCts?.Cancel();
		CancellationTokenSource cts = (_limitCts = new CancellationTokenSource());
		System.Windows.Threading.Dispatcher ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
		Task.Delay(TimeSpan.FromMinutes(MaxRecordingMinutes), cts.Token).ContinueWith(delegate
		{
			ui.BeginInvoke((Action)delegate
			{
				if (!cts.IsCancellationRequested && State == PipelineState.Recording)
				{
					this.Error?.Invoke(Loc.F("Recording stopped after {0} minutes (the limit for one recording).", MaxRecordingMinutes));
					StopAsync();
				}
			});
		}, TaskContinuationOptions.OnlyOnRanToCompletion);
	}

	public void Cancel()
	{
		_limitCts?.Cancel();
		if (State == PipelineState.Recording)
		{
			_preview.Stop();
			_audio.Stop();
			Set(PipelineState.Idle);
		}
		else if (IsBusy)
		{
			_cts?.Cancel();
		}
	}

	public async Task StopAsync()
	{
		if (State == PipelineState.Recording && _cfg != null)
		{
			_limitCts?.Cancel();
			_preview.Stop();
			float[] samples = _audio.Stop();
			double secs = (DateTime.Now - _recStart).TotalSeconds;
			if ((double)samples.Length < 6400.0)
			{
				Set(PipelineState.Idle);
				return;
			}
			DictationContext dictationContext = ((_ctxTask == null) ? new DictationContext
			{
				Window = _win
			} : (await _ctxTask));
			DictationContext ctx = dictationContext;
			await ProcessAsync(samples, _cfg, ctx, secs);
		}
	}

	public async Task RunSamplesAsync(float[] samples16k)
	{
		if (State == PipelineState.Idle)
		{
			_win = ActiveWindowService.Get();
			ResolvedConfig cfg = ModeService.Resolve(App.Instance.Settings, _win);
			await ProcessAsync(samples16k, cfg, new DictationContext
			{
				Window = _win
			}, (double)samples16k.Length / 16000.0);
		}
	}

	public async Task RetryAsync()
	{
		if (State == PipelineState.Idle && _lastSamples != null && _lastCfg != null)
		{
			await ProcessAsync(_lastSamples, _lastCfg, _lastCtx ?? new DictationContext(), (double)_lastSamples.Length / 16000.0);
		}
	}

	public async Task PasteLastAsync()
	{
		if (State == PipelineState.Idle && _lastText.Length != 0)
		{
			await PasteService.PasteAsync(_lastText, _lastCfg ?? new ResolvedConfig());
		}
	}

	private async Task ProcessAsync(float[] samples, ResolvedConfig cfg, DictationContext ctx, double secs)
	{
		_cts = new CancellationTokenSource();
		CancellationToken ct = _cts.Token;
		_lastSamples = samples;
		_lastCfg = cfg;
		_lastCtx = ctx;
		try
		{
			Set(PipelineState.Transcribing, cfg.ModelId);
			Stopwatch swT = Stopwatch.StartNew();
			string raw = await TranscriptionService.TranscribeAsync(samples, cfg, DictionaryService.Vocabulary, ct);
			double trSecs = swT.Elapsed.TotalSeconds;
			double enSecs = 0.0;
			string text = ModeService.ApplyTriggerWords(raw, cfg);
			text = DictionaryService.Apply(text);
			if (string.IsNullOrWhiteSpace(text))
			{
				Set(PipelineState.Idle);
				return;
			}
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
				Stopwatch swE = Stopwatch.StartNew();
				try
				{
					text = await EnhancementService.EnhanceAsync(text, cfg, ctx, ct);
					enhanced = true;
				}
				catch (OperationCanceledException)
				{
					throw;
				}
				catch (Exception ex2)
				{
					this.Error?.Invoke(EnhancementFailureFormatter.Message(ex2));
				}
				enSecs = swE.Elapsed.TotalSeconds;
			}
			Set(PipelineState.Pasting);
			await PasteService.PasteAsync(text, cfg);
			_lastText = text;
			DictionaryService.OnTextPasted(text, ctx.Window);
			App.Instance.History.Add(new HistoryEntry
			{
				Raw = raw,
				Text = text,
				Enhanced = enhanced,
				Seconds = secs,
				ModelId = cfg.ModelId,
				ModeName = cfg.ModeName,
				Language = cfg.Language,
				TranscriptionSeconds = trSecs,
				EnhancementSeconds = enSecs,
				EnhancementModel = (enhanced ? EnhancementService.ResolveProvider(cfg).Model : null),
				PromptName = (enhanced ? Prompts.Find(App.Instance.Settings, cfg.PromptId).Title : null)
			}, samples);
			Set(PipelineState.Idle);
		}
		catch (OperationCanceledException)
		{
			Set(PipelineState.Idle);
		}
		catch (Exception ex4)
		{
			Fail(ex4);
		}
	}

	private void Fail(Exception ex)
	{
		this.Error?.Invoke(ex.Message);
		Set(PipelineState.Idle);
	}
}
