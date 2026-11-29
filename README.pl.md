# VoiceScr

[![CI](https://github.com/LukaszTM/VoiceInk-win/actions/workflows/ci.yml/badge.svg)](https://github.com/LukaszTM/VoiceInk-win/actions/workflows/ci.yml)
[![Licencja: GPL v3](https://img.shields.io/badge/Licencja-GPLv3-blue.svg)](LICENSE)

> **Nieoficjalny port społecznościowy.** VoiceScr (dawniej „VoiceInk dla Windows”) to reimplementacja [VoiceInk](https://github.com/Beingpax/VoiceInk) (macOS, autor:
> Prakash Joshi Pax) na Windows. Projekt nie jest powiązany z oryginalnym autorem ani przez niego wspierany. Zobacz
> [NOTICE.md](NOTICE.md). [English README](README.md).

Szybkie i prywatne dyktowanie głosem na Windows. Przytrzymaj klawisz (lub przycisk myszy), mów, puść: tekst pojawi się
w aplikacji, w której piszesz. Rozpoznawanie mowy działa **lokalnie** na Twoim komputerze dzięki
[whisper.cpp](https://github.com/ggml-org/whisper.cpp) z akceleracją GPU (Vulkan), więc nagrania nie muszą opuszczać komputera.

![Tryby](docs/screenshots/modes-pl.png)

## Funkcje

- **Dyktowanie w każdej aplikacji**: skróty globalne (kombinacje klawiszy, same modyfikatory, środkowy/boczne przyciski myszy),
  tryby: przytrzymaj i mów, przełącznik, hybrydowy; `Esc` anuluje; wklej ostatnią i ponów transkrypcję.
- **Transkrypcja lokalna**: modele whisper.cpp (od Tiny do Large v3 Turbo) pobierane w aplikacji; akceleracja GPU przez Vulkan
  (6 s nagrania w ok. 0,3 s na karcie klasy RTX, ok. 7 s na samym CPU z modelem Large v3 Turbo).
- **Transkrypcja w chmurze (opcjonalnie)**: Groq, Deepgram, ElevenLabs, Gemini, Mistral, AssemblyAI, Soniox, Speechmatics, xAI,
  Cartesia, OpenRouter oraz własne endpointy zgodne z OpenAI.
- **Tryby**: osobne ustawienia dla aplikacji, strony WWW lub słowa wyzwalającego (model, język, prompt, AI, kontekst, auto-wysyłanie).
- **Ulepszanie AI (opcjonalnie)**: interpunkcja, formatowanie, poprawki własne mówcy; OpenAI, Anthropic, Gemini, Groq, Cerebras,
  Mistral, OpenRouter, xAI, Ollama, LM Studio, dowolne API zgodne z OpenAI lub lokalne CLI. Prompty wbudowane i własne.
- **Kontekst**: zaznaczony tekst, schowek i tekst z ekranu (OCR Windows) mogą trafić do AI.
- **Tryb Asystent**: powiedz polecenie i dostań odpowiedź zamiast transkrypcji, z rozmową uzupełniającą.
- **Słownik**: słownictwo (także jako podpowiedź dla Whispera), reguły zamian, korekta fonetyczna, słowa-wypełniacze,
  import/eksport oraz auto-learn z Twoich poprawek.
- **Historia i panel**: wyszukiwanie, odtwarzanie nagrań, ponowna transkrypcja/ulepszenie, eksport CSV, statystyki.
- **Transkrypcja plików**: mp3, m4a, wav, flac, mp4 … z eksportem TXT/SRT.
- **Audio i wklejanie**: wybór mikrofonu, wzmocnienie, pauza mediów, własne dźwięki, wklejanie przez schowek lub pisanie znaków.
- **Interfejs po polsku i angielsku**, motyw ciemny/jasny, kopia zapasowa, autostart.

## Instalacja

Pobierz `VoiceScr-Windows-win-x64.zip` z [Releases](../../releases), rozpakuj i uruchom `VoiceScr.exe` (bez instalatora, bez
instalowania .NET). Przy pierwszym uruchomieniu wejdź w **Modele**, pobierz model i ustaw go jako domyślny.

Zalecany model dla polskiego: **Large v3 Turbo (Quantized, 547 MB)**. Unikaj modeli z końcówką `.en` (tylko angielski).

## Budowanie ze źródeł

Wymagane: Windows 10/11 i [.NET 9 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build VoiceScr.Windows.sln -c Release
dotnet test  VoiceScr.Windows.sln -c Release
dotnet run   --project src/VoiceScr.Windows -c Release
```

## Dane i prywatność

Ustawienia, słownik, historia i modele są w `%APPDATA%\VoiceScr`. Klucze API są szyfrowane przez Windows DPAPI i nigdy nie trafiają
do kopii zapasowych. Dźwięk jest przetwarzany lokalnie, chyba że wybierzesz model chmurowy; tekst trafia do dostawcy AI tylko po
włączeniu ulepszania AI lub asystenta.

## Licencja

GPL-3.0, tak jak oryginał. Zobacz [LICENSE](LICENSE) i [NOTICE.md](NOTICE.md).
