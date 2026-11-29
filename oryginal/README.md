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
  push-to-talk, toggle or hybrid (tap = toggle, hold = push-to-talk); `Esc` cancels; paste-last and retry-last shortcuts.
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

Download the latest `VoiceScr-Windows-win-x64.zip` from [Releases](../../releases), unzip anywhere and run `VoiceScr.exe`
(no installer, no .NET install needed). On first start, open **Models**, download a model and set it as default.

Recommended models: **Large v3 Turbo (Quantized, 547 MB)** for the best quality/speed on a GPU (works very well for Polish and
other non-English languages); **Base/Small** on weak hardware; avoid the `.en` models unless you only speak English.

## Build from source

Requires Windows 10/11 and the [.NET 9 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build VoiceScr.Windows.sln -c Release
dotnet test  VoiceScr.Windows.sln -c Release
dotnet run   --project src/VoiceScr.Windows -c Release

# self-contained release build
dotnet publish src/VoiceScr.Windows -c Release -r win-x64 --self-contained true -o publish
```

## Data & privacy

Settings, dictionary, history and downloaded models live in `%APPDATA%\VoiceScr`. API keys are encrypted with Windows DPAPI
(current user only) and are never included in backups. Audio is processed locally unless you explicitly choose a cloud
transcription model; text is sent to an AI provider only if you enable AI enhancement or the assistant.

## Differences from the macOS app

Not ported because they exist only on macOS: Apple Speech, Parakeet/Nemotron (CoreML) models, notch recorder, App Intents,
Sparkle updates and the license/trial system. Streaming (live) transcription is not implemented; recordings are transcribed
when you stop. Cloud-provider request formats other than OpenAI-compatible ones are implemented from public API docs and are
less battle-tested – please report problems.

## Contributing

Issues and pull requests are welcome – see [CONTRIBUTING.md](CONTRIBUTING.md).

## License

GPL-3.0, like the original. See [LICENSE](LICENSE) and [NOTICE.md](NOTICE.md) for attribution and third-party components.
