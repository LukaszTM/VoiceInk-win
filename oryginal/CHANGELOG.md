# Changelog

## 0.2.0

- Renamed to VoiceScr. On first start the data folder `%APPDATA%\VoiceInk` is taken over as `%APPDATA%\VoiceScr` and the
  autostart entry is migrated. Own AI commands can still use the old `$VOICEINK_*` variables.
- Faster and lighter on weak computers: fewer Whisper threads, the model is released after an idle time and loaded again when a
  recording starts, delayed warm-up, lighter recorder overlay, ReadyToRun publish.
- New models: Base (Quantized), Small, Small (Quantized).
- Live text preview while recording (Audio & Sounds → Recorder overlay).
- Automatic choice between graphics card and processor for local models (Models → Acceleration).
- "Tap or hold" is the default mode of the main shortcut; a key combination such as Right Ctrl + C drops the recording; one
  recording lasts at most 60 minutes.

## 0.1.0 – first public release

- Windows port of VoiceInk: global shortcuts, local whisper.cpp transcription with Vulkan GPU acceleration, cloud providers,
  Modes, AI enhancement and Assistant, context capture, personal dictionary with auto-learn, history and dashboard,
  audio-file transcription, audio/paste options, backup, onboarding.
- Polish and English UI, dark/light theme.
