# Contributing

Thanks for helping! VoiceScr is a community port of VoiceInk (macOS) to Windows (GPL-3.0).

## Getting started

```powershell
git clone https://github.com/LukaszTM/VoiceInk-win
cd VoiceInk-win
dotnet build VoiceScr.Windows.sln -c Release
dotnet test  VoiceScr.Windows.sln -c Release
```

Requirements: Windows 10/11, .NET 9 SDK.

## Project layout

| Path | What |
|---|---|
| `src/VoiceScr.Windows/Core` | settings, contracts, the dictation pipeline, prompts, localization (`Loc`) |
| `src/VoiceScr.Windows/Services` | shortcuts, audio, paste, transcription, enhancement, modes, context, data (dictionary, history…) |
| `src/VoiceScr.Windows/UI` | WPF windows and pages (code-built UI) |
| `tests/` | unit tests (pure logic: text processing, dictionary, phonetics, validators) |

The dictation flow lives in `Core/DictationPipeline.cs`: resolve mode → record → transcribe → dictionary → enhance/assistant → paste → history.

## Guidelines

- **Localization:** wrap user-visible strings in `Loc.T("English text")` / `Loc.F("... {0}", arg)` and add the Polish text in a
  `Core/Loc.Pl.*.cs` file. Never compare or persist the translated string.
- **Persistence:** each module keeps its own JSON file via `JsonStore`; keep API keys DPAPI-encrypted.
- **Behavior parity:** when porting a feature, check the original Swift source and keep behavior close to it. Do not copy code
  from projects with incompatible licenses.
- Add or update unit tests for pure logic. UI and hook code is verified manually – describe how you tested in the PR.
- Keep PRs focused; run `dotnet test` before submitting.

## Diagnostics flag (developers)

`VoiceScr.exe --selftest path\to\16khz-mono-16bit.wav` feeds a recording through the full pipeline (transcribe → dictionary →
AI → paste → history) after 4 seconds, pasting into whatever window has focus, then exits. `--multi` allows a second instance.

## Reporting bugs

Please include Windows version, GPU, the model used, and the output of **Settings → Diagnostics → Copy diagnostics**
(it does not contain API keys).
