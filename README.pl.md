# VoiceScr

[![CI](https://github.com/LukaszTM/VoiceInk-win/actions/workflows/build.yml/badge.svg)](https://github.com/LukaszTM/VoiceInk-win/actions/workflows/build.yml)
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
  tryby: przytrzymaj i mów, przełącznik, „stuknij lub przytrzymaj” (domyślny); `Esc` anuluje; wklej ostatnią i ponów transkrypcję.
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

Uruchom `VoiceScr-Setup-0.2.0.exe` (Windows 10/11, 64-bit). Instalator:

- instaluje program dla bieżącego użytkownika w `%LOCALAPPDATA%\Programs\VoiceScr` i nie wymaga uprawnień administratora,
- dodaje skrót w menu Start (opcjonalnie na pulpicie) i wpis w „Aplikacje i funkcje”,
- przy aktualizacji zastępuje pliki programu; ustawienia, historia i modele (`%APPDATA%\VoiceScr`) zostają.

Instalator nie jest podpisany cyfrowo, więc Windows SmartScreen pokaże ostrzeżenie („Więcej informacji” → „Uruchom mimo to”).

Instalator powstaje w GitHub Actions (zakładka **Actions** → ostatnie uruchomienie → **Artifacts**). Wypchnięty tag `v*` tworzy
też wydanie z instalatorem i archiwum zip (`VoiceScr-Windows-win-x64.zip`, bez instalatora; .NET jest dołączony). Przy pierwszym
uruchomieniu wejdź w **Modele**, pobierz model i ustaw go jako domyślny.

Zalecany model dla polskiego: **Large v3 Turbo (Quantized, 547 MB)**; na słabszym komputerze **Base (Quantized)** albo
**Small (Quantized)**. Unikaj modeli z końcówką `.en` (tylko angielski).

Jeśli program nazywał się wcześniej VoiceInk, pierwsze uruchomienie pod nową nazwą przejmuje `%APPDATA%\VoiceInk` (ustawienia,
historię, modele) i wpis autostartu.

## Dwa sposoby dyktowania

Domyślnie oba są pod jednym klawiszem (prawy Ctrl), w trybie „Stuknij lub przytrzymaj”:

- **Przytrzymanie**: mów, dopóki trzymasz klawisz; puszczenie kończy. Do krótkich wypowiedzi.
- **Stuknięcie**: nagrywanie trwa bez trzymania klawisza; drugie stuknięcie kończy, Esc anuluje. Do dłuższych tekstów.

Jeśli prawy Ctrl zostanie użyty w kombinacji z innym klawiszem (np. Ctrl+C), rozpoczęte nagranie jest porzucane. Jedno nagranie
trwa najwyżej 60 minut. Skróty i tryby (Przełącznik / Przytrzymaj i mów / Stuknij lub przytrzymaj) ustawia się na stronie **Shortcuts**.

## Karta graficzna albo procesor

Modele lokalne mogą działać na karcie graficznej (Vulkan) albo na procesorze. Zintegrowane karty bywają szybsze lub wolniejsze od
procesora, a stare sterowniki potrafią zawiesić program. Domyślny tryb **Automatycznie** mierzy oba przy pierwszym załadowaniu
modelu, wybiera kartę tylko gdy jest wyraźnie szybsza (o ponad 10%), zapamiętuje wynik osobno dla każdego modelu i przechodzi na
procesor, jeśli program nie przetrwał próby użycia karty. Ustawienie i wynik: **Models → Local models → Acceleration**.

## Podgląd tekstu na żywo

Podczas nagrywania nad paskiem nagrywania pojawia się rozpoznany dotąd tekst (ostatnie ok. 180 znaków). Działa tylko z modelami
lokalnymi, co kilka sekund ponownie rozpoznaje ostatnie 25 s (większe użycie procesora) i jest orientacyjny; tekst końcowy powstaje
z jednego przejścia po całym nagraniu. Na słabym sprzęcie jest domyślnie wyłączony: **Audio & Sounds → Recorder overlay → Show live text preview**.

## Słabsze komputery i laptopy

| Co | Jak działa |
|---|---|
| Wątki Whispera | około połowy rdzeni logicznych (2–8), na baterii najwyżej 4 |
| Model w pamięci | zwalniany po 5 min bezczynności (bateria lub do 8 GB RAM-u), w pozostałych przypadkach po 15 min; ładuje się ponownie w tle, gdy zaczniesz nagrywać |
| Start aplikacji | na słabym sprzęcie lub baterii model jest rozgrzewany 6 s po starcie, żeby okno pojawiło się szybciej |
| Nakładka nagrywania | 15 klatek/s zamiast 30 i bez cienia na słabym sprzęcie lub baterii |

„Słaby sprzęt” to najwyżej 4 rdzenie logiczne albo najwyżej 8 GB RAM-u. Wartości można wymusić zmiennymi `VOICESCR_THREADS` i
`VOICESCR_UNLOAD_MINUTES` (0 = nigdy); aktualne pokazuje **Settings → Diagnostics → Copy diagnostics**.

## Budowanie ze źródeł

Wymagane: Windows 10/11 i [.NET 9 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet build VoiceScr.Windows.sln -c Release
dotnet test  VoiceScr.Windows.sln -c Release
dotnet run   --project src/VoiceScr.Windows -c Release

# paczka do rozdania (ReadyToRun, LICENSE trafia obok programu)
dotnet publish src/VoiceScr.Windows -c Release -r win-x64 --self-contained true -o publish

# instalator (wymaga NSIS 3), z katalogu głównego
makensis -DSRC=publish -DICON=src/VoiceScr.Windows/app.ico -DVERSION=0.2.0 installer/VoiceScr.nsi
```

## Dane i prywatność

Ustawienia, słownik, historia i modele są w `%APPDATA%\VoiceScr`. Klucze API są szyfrowane przez Windows DPAPI i nigdy nie trafiają
do kopii zapasowych. Dźwięk jest przetwarzany lokalnie, chyba że wybierzesz model chmurowy; tekst trafia do dostawcy AI tylko po
włączeniu ulepszania AI lub asystenta.

## Licencja

GPL-3.0, tak jak oryginał. Zobacz [LICENSE](LICENSE) i [NOTICE.md](NOTICE.md).
