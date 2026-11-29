using System;
using System.Collections.Generic;

namespace VoiceInk.Windows.Core;

/// <summary>Foreground window at the moment recording starts.</summary>
public record WindowInfo(string ProcessName, string ExePath, string Title, string? Url);

public enum AutoSendKey { None, Enter, CtrlEnter, ShiftEnter }

/// <summary>Effective configuration for ONE dictation (global settings overlaid by the active Mode).</summary>
public class ResolvedConfig
{
    public Guid? ModeId { get; set; }
    public string ModeName { get; set; } = "Default";
    public string ModelId { get; set; } = "ggml-base";
    public string Language { get; set; } = "auto";
    public bool EnhanceEnabled { get; set; }
    public Guid PromptId { get; set; } = Prompts.DefaultId;
    public string AiProviderId { get; set; } = "";
    public string AiModel { get; set; } = "";
    public bool UseClipboardContext { get; set; }
    public bool UseSelectedTextContext { get; set; }
    public bool UseScreenContext { get; set; }
    public AutoSendKey AutoSend { get; set; } = AutoSendKey.None;
    public bool IsAssistant { get; set; }
    public string PasteMethod { get; set; } = "clipboard"; // clipboard | typing
    public Dictionary<string, string> Extra { get; set; } = new();
}

/// <summary>Context gathered around a dictation (used to improve AI enhancement).</summary>
public class DictationContext
{
    public WindowInfo? Window { get; set; }
    public string? SelectedText { get; set; }
    public string? ClipboardText { get; set; }
    public string? ScreenText { get; set; }
}

public enum PipelineState { Idle, Recording, Transcribing, Enhancing, Pasting, Error }
