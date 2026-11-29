# VoiceScr

[![CI](https://github.com/LukaszTM/VoiceInk-win/actions/workflows/ci.yml/badge.svg)](https://github.com/LukaszTM/VoiceInk-win/actions/workflows/ci.yml)
[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D6)
![.NET](https://img.shields.io/badge/.NET-9-512BD4)

> **Unofficial community port.** VoiceScr (formerly "VoiceInk for Windows") is a Windows re-implementation of
> [VoiceInk](https://github.com/Beingpax/VoiceInk) for macOS by Prakash Joshi Pax. It is not affiliated with or endorsed by the
> original author. See [NOTICE.md](NOTICE.md). [Polska wersja README](README.pl.md).

Fast, private voice-to-text for Windows. Hold a key (or click a mouse button), speak, release: the text appears in whatever app
you are typing in. Speech recognition runs **locally** on your PC with [whisper.cpp](https://github.com/ggml-org/whisper.cpp),
GPU-accelerated through Vulkan, so your audio never has to leave your machine.

![Modes](docs/screenshots/modes-en.png)

## Features

- **Dictate anywhere** – global shortcuts: key combos, modifier-only keys, mouse middle/back/forward buttons;
  push-to-talk, toggle or tap-or-hold (the default, see below); `Esc` cancels; paste-last and retry-last shortcuts.
- **Local transcription** – whisper.cpp models (Tiny … Large v3 Turbo) downloaded in the app; Vulkan GPU acceleration
  (a 6 s clip transcribes in ~0.3 s on an RTX-class GPU, ~7 s on CPU with Large v3 Turbo).
- **Cloud transcription (optional)** – Groq, Deepgram, ElevenLabs, Gemini, Mistral, AssemblyAI, Soniox, Speechmatics, xAI,
  Cartesia, OpenRouter, plus custom OpenAI-compatible endpoints.
- **Modes** – different settings per app, website or spoken trigger word (model, language, prompt, AI on/off, context,
  auto-send, paste method).
- **AI enhancement (optional)** – fix punctuation, formatting and self-corrections with OpenAI, Anthropic, Gemini, Groq,
  Cerebras, Mistral, OpenRouter, xAI, Ollama, LM Studio, any OpenAI-compatible API, or a local CLI. Built-in and custom prompts.
- **Context aware** – selected text, clipboard and on-screen text (Windows OCR) can be sent to the AI.
- **Assistant mode** – speak a request, get an answer instead of a transcript, with follow-up chat.
- **Personal dictionary** – vocabulary (also used as a Whisper prompt), replacement rules with variants, phonetic correction,
  filler-word removal, import/export, and auto-learn from your corrections.
- **History & dashboard** – searchable history with audio playback, re-transcribe / re-enhance, CSV export, usage stats.
- **Transcribe files** – mp3, m4a, wav, flac, mp4 … with TXT/SRT export.
- **Audio & paste options** – microphone selection and priority, gain, pause/mute media while recording, custom sounds,
  clipboard / terminal / direct-typing paste, smart punctuation, auto-send Enter.
- **Polish and English UI**, dark/light theme, backup/restore, launch at login.

| Dictionary | Shortcuts | Models |
|---|---|---|
| ![](docs/screenshots/dictionary-en.png) | ![](docs/screenshots/shortcuts-en.png) | ![](docs/screenshots/models-en.png) |

## Install

Run `VoiceScr-Setup-0.2.0.exe` (Windows 10/11, 64-bit). The installer works for the current user only (no administrator rights),
adds a Start menu shortcut and an entry in "Apps & features", and keeps your settings, history and models when updating. It is
not code-signed, so Windows SmartScreen shows a warning ("More info" → "Run anyway").

The installer is built by GitHub Actions: **Actions** tab → latest run → **Artifacts**. A pushed tag `v*` also publishes a
release with the installer and a zip (`VoiceScr-Windows-win-x64.zip`; unzip anywhere and run `VoiceScr.exe`, .NET is included).
On first start, open **Models**, download a model and set it as default.

Recommended models: **Large v3 Turbo (Quantized, 547 MB)** for the best quality/speed on a GPU (works very well for Polish and
other non-English languages); **Base (Quantized)** or **Small (Quantized)** on weak hardware; avoid the `.en` models unless you
only speak English.

If the program was called VoiceInk before, the first start under the new name takes over `%APPDATA%\VoiceInk` (settings,
history, models) and the launch-at-login entry.

## Two ways of dictating

By default both are on one key (Right Ctrl), in **Tap or hold** mode:

- **Hold** – speak while the key is down; releasing ends the recording. For short phrases.
- **Tap** – the recording continues without holding the key; tap again to finish, `Esc` cancels. For longer texts.

If Right Ctrl is used in a combination with another key (e.g. Ctrl+C), the recording it started is dropped. One recording lasts at
most 60 minutes. Keys and modes (Toggle / Push to talk / Tap or hold) are set on the **Shortcuts** page.

## Graphics card or processor

Local models can run on the graphics card (Vulkan) or on the processor. Integrated graphics are sometimes faster and sometimes
slower, and old drivers can hang, so the default **Automatic** mode measures both the first time a model is loaded, picks the
graphics card only if it is clearly faster (by more than 10%), remembers the result per model and falls back to the processor
if the program did not survive an attempt to use the card. Setting and result: **Models → Local models → Acceleration**.

## Live text preview

While recording, the text recognised so far appears above the recorder bar (the last ~180 characters). It works with local
models only, re-transcribes the last 25 s every few seconds (so it uses extra CPU) and is approximate; the final text comes from
one pass over the whole recording. It is off by default on weak hardware: **Audio & Sounds → Recorder overlay → Show live text preview**.

## Weaker computers and laptops

| What | How it works |
|---|---|
| Whisper threads | about half of the logical cores (2-8), at most 4 on battery |
| Model in memory | released after 5 min idle (battery or up to 8 GB RAM), otherwise after 15 min; loaded again in the background when you start recording |
| Startup | on weak hardware or battery the model is warmed up 6 s after launch so the window appears first |
| Recorder overlay | 15 fps instead of 30 and no shadow on weak hardware or battery |

"Weak hardware" means at most 4 logical cores or at most 8 GB RAM. Force values with `VOICESCR_THREADS` and
`VOICESCR_UNLOAD_MINUTES` (0 = never); **Settings → Diagnostics → Copy diagnostics** shows the current ones.

## Build from source

Requires Windows 10/11 and the [.NET 9 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build VoiceScr.Windows.sln -c Release
dotnet test  VoiceScr.Windows.sln -c Release
dotnet run   --project src/VoiceScr.Windows -c Release

# self-contained release build (ReadyToRun, the LICENSE is copied next to the program)
dotnet publish src/VoiceScr.Windows -c Release -r win-x64 --self-contained true -o publish

# installer (needs NSIS 3), from the repository root
makensis -DSRC=publish -DICON=src/VoiceScr.Windows/app.ico -DVERSION=0.2.0 installer/VoiceScr.nsi
```

## Data & privacy

Settings, dictionary, history and downloaded models live in `%APPDATA%\VoiceScr`. API keys are encrypted with Windows DPAPI
(current user only) and are never included in backups. Audio is processed locally unless you explicitly choose a cloud
transcription model; text is sent to an AI provider only if you enable AI enhancement or the assistant.

## Differences from the macOS app

Not ported because they exist only on macOS: Apple Speech, Parakeet/Nemotron (CoreML) models, notch recorder, App Intents,
Sparkle updates and the license/trial system. The live text preview is only approximate (see above); the final text is
transcribed in one pass when you stop. Cloud-provider request formats other than OpenAI-compatible ones are implemented from public API docs and are
less battle-tested – please report problems.

## Contributing

Issues and pull requests are welcome – see [CONTRIBUTING.md](CONTRIBUTING.md).

## License

GPL-3.0, like the original. See [LICENSE](LICENSE) and [NOTICE.md](NOTICE.md) for attribution and third-party components.
