# VoiceScr — praca lokalna

Wszystko, czego potrzeba, żeby dalej rozwijać program na własnym komputerze.
Wersja 0.2.0.

## 1. Co zainstalować

| Narzędzie | Po co | Uwagi |
|---|---|---|
| Windows 10 lub 11, 64-bit | uruchamianie i testy | aplikacja jest tylko dla Windows x64 |
| [.NET SDK 9](https://dotnet.microsoft.com/download/dotnet/9.0) | budowanie | dowolna wersja 9.0.x |
| [Git](https://git-scm.com/download/win) | pobranie repozytorium | |
| [NSIS 3](https://nsis.sourceforge.io/Download) | budowanie instalatora | tylko jeśli budujesz instalator lokalnie |
| Visual Studio 2022 (obciążenie „Programowanie aplikacji klasycznych .NET”) albo VS Code z C# Dev Kit | edycja i debugowanie | opcjonalne; wystarczy też sam `dotnet` |

Sprawdzenie w PowerShell: `dotnet --version` (ma pokazać 9.0.x) i `git --version`.

## 2. Pobranie kodu

Cała praca jest na gałęzi `ccr-7d136b2e-2b1j10`. Gałąź `main` zawiera tylko
pierwotną paczkę (stary VoiceInk 0.1.0, bez kodu źródłowego).

```powershell
git clone https://github.com/LukaszTM/VoiceInk-win.git
cd VoiceInk-win
git checkout ccr-7d136b2e-2b1j10
```

Repozytorium nie zawiera już skompilowanej aplikacji, ale jej stare pliki są
w historii gita, więc klon jest wciąż duży (kilkaset MB).

## 3. Budowanie, testy i uruchamianie

Wszystkie polecenia z katalogu głównego repozytorium.

```powershell
# budowanie i testy (77 testów)
dotnet build VoiceScr.Windows.sln -c Release
dotnet test  VoiceScr.Windows.sln -c Release

# szybkie uruchomienie podczas pracy nad kodem
dotnet run --project src/VoiceScr.Windows -c Release

# paczka do rozdania (folder publish\, ReadyToRun; LICENSE.txt trafia obok programu)
dotnet publish src/VoiceScr.Windows -c Release -r win-x64 --self-contained true -o publish

# instalator (wymaga NSIS)
& "${env:ProgramFiles(x86)}\NSIS\makensis.exe" /DSRC=$PWD\publish /DICON=$PWD\src\VoiceScr.Windows\app.ico /DVERSION=0.2.0 /DOUTFILE=$PWD\VoiceScr-Setup-0.2.0.exe installer\VoiceScr.nsi
```

Przydatne przełączniki `VoiceScr.exe`:

- `--multi` — pozwala uruchomić drugą kopię obok już działającej,
- `--selftest plik.wav` — przepuszcza plik WAV (16 kHz, mono, 16 bit) przez całe
  dyktowanie i kończy program; błąd trafia do `%APPDATA%\VoiceScr\selftest-error.txt`.

Folder `publish\` i plik instalatora nie są śledzone przez gita (`.gitignore`).

## 4. Układ repozytorium

| Ścieżka | Zawartość |
|---|---|
| `src/VoiceScr.Windows/` | kod źródłowy (C#, WPF, .NET 9) i `VoiceScr.Windows.csproj` |
| `src/VoiceScr.Windows/Core/` | potok dyktowania, ustawienia, tłumaczenia (`Loc.Pl.*.cs`) |
| `src/VoiceScr.Windows/Services/` | dźwięk, Whisper, skróty, wklejanie, AI, modele |
| `src/VoiceScr.Windows/UI/` i `UI/Pages/` | okna i strony ustawień (XAML tylko `App.xaml` i `SettingsWindow.xaml`) |
| `tests/VoiceScr.Windows.Tests/` | testy jednostkowe (xUnit) |
| `docs/screenshots/` | zrzuty ekranu do README (jeszcze ze starą nazwą w interfejsie) |
| `installer/VoiceScr.nsi` | skrypt instalatora |
| `.github/workflows/build.yml` | budowanie, testy, test startu, test przejęcia danych, instalator, wydanie po tagu `v*` |
| `README.md`, `README.pl.md`, `CONTRIBUTING.md`, `CHANGELOG.md` | opisy |
| `LICENSE`, `NOTICE.md` | pełny tekst GPL v3 i informacja o pochodzeniu |

Najważniejsze pliki przy typowych zmianach:

| Chcę zmienić | Plik |
|---|---|
| przebieg nagranie → tekst → wklejenie, limit 60 min | `Core/DictationPipeline.cs` |
| skróty i tryby nagrywania („stuknij lub przytrzymaj”) | `Services/Shortcuts/ShortcutService.cs`, `UI/Pages/ShortcutsPage.cs` |
| rozpoznawanie lokalne (Whisper) | `Services/Transcriber.cs`, `Services/Transcription/TranscriptionService.cs` |
| karta graficzna / procesor | `Services/Acceleration.cs` |
| progi dla słabszych komputerów | `Services/PerformanceTuning.cs` |
| podgląd tekstu na żywo | `Services/LivePreview.cs`, `UI/OverlayWindow.cs` |
| listę modeli do pobrania | `Services/Transcription/ModelCatalog.cs` |
| polskie tłumaczenia | `Core/Loc.Pl.*.cs` (klucz = tekst angielski) |

## 5. Rzeczy, o których trzeba wiedzieć

**Kod jest oryginalnym kodem projektu**, z nazwą zmienioną na VoiceScr i z naniesionymi
zmianami (wydajność, podgląd na żywo, przyspieszenie, tryb „stuknij lub przytrzymaj”).
Komentarze i układ plików pochodzą z oryginału. Odtworzona z dekompilacji wersja
(`src/VoiceScr.Windows` ze starego układu) została usunięta; zostaje w historii gita
(commity `7d210f2` – `8de7607`).

**Publikowanie wymaga `-r win-x64`.** Plik projektu nie ma na stałe `RuntimeIdentifier`,
bo kolidowałoby to z projektem testowym. Bez `-r` nie powstanie paczka ReadyToRun.

**Nazwa programu:** zestaw i plik wykonywalny to `VoiceScr`, przestrzenie nazw
`VoiceScr.Windows.*`. Nazwa „VoiceInk” zostaje tylko w kodzie migracji
(`Core/Settings.cs`, `Services/Data/DataSettings.cs`, `AiClient.cs`) i w komentarzach
wskazujących oryginalny projekt.

**Wersję programu zmienia się w trzech miejscach:** `<Version>` w
`VoiceScr.Windows.csproj`, `VERSION` w `.github/workflows/build.yml` oraz parametr
`/DVERSION` przy budowaniu instalatora (w `installer/VoiceScr.nsi` jest tylko wartość domyślna).

## 6. Dane programu na komputerze

| Co | Gdzie |
|---|---|
| ustawienia, historia, słownik | `%APPDATA%\VoiceScr\` |
| pobrane modele | `%APPDATA%\VoiceScr\models\` |
| log | `%APPDATA%\VoiceScr\logs\voicescr.log` |
| zainstalowany program | `%LOCALAPPDATA%\Programs\VoiceScr\` |
| autostart | rejestr `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, wartość `VoiceScr` |

Czysty start (jak u nowego użytkownika): zamknij program i zmień nazwę folderu
`%APPDATA%\VoiceScr`. Stary folder `%APPDATA%\VoiceInk` jest przy starcie
automatycznie przenoszony do nowego (o ile nowy jeszcze nie istnieje), a stary
wpis autostartu `VoiceInk` zamieniany na `VoiceScr`.

Zmienne środowiskowe do testów:

- `VOICESCR_THREADS` — liczba wątków Whispera,
- `VOICESCR_UNLOAD_MINUTES` — po ilu minutach bezczynności zwalniać model (0 = nigdy).

Własne polecenia AI dostają zmienne `VOICESCR_*_PROMPT` oraz, dla starych poleceń,
`VOICEINK_*_PROMPT`.

Diagnostyka: **Settings → Diagnostics → Copy diagnostics** (wątki, RAM, czy
komputer uznano za słaby, tryb karty graficznej).

## 7. Co jest sprawdzone, a co nie

Sprawdzone automatycznie:

- 77 testów jednostkowych (`dotnet test`), w tym logika `PerformanceTuning`, wyboru
  karta/procesor w `Acceleration`, przycinania podglądu i trybu „stuknij lub przytrzymaj”,
- w GitHub Actions (serwer Windows bez mikrofonu i bez karty graficznej): program się
  buduje, startuje i działa po 20 sekundach, stary folder danych jest przejmowany,
  instalator instaluje, zainstalowany program startuje, deinstalator usuwa.
  Ostatnie uruchomienie na commicie `314e762` przeszło w całości (30 listopada 2026).

Sprawdzone ręcznie 30 listopada 2026 na komputerze z kartą graficzną:

- program startuje, strony Modele, Skróty, Audio i dźwięki oraz Ustawienia otwierają się
  bez błędów, widać nowe modele, wiersz Przyspieszenie, „Stuknij lub przytrzymaj”
  i przełącznik podglądu; „Podgląd nakładki” pokazuje pasek z tekstem,
- całe dyktowanie przez `--selftest` (mowa z syntezatora Windows, model Large v3 Turbo
  Quantized, Vulkan): tekst został rozpoznany i wklejony do Notatnika,
- nazwy plików nowych modeli istnieją na Hugging Face (`ggml-base-q5_1`, `ggml-small`,
  `ggml-small-q5_1`).

**Niesprawdzone przez nikogo — do przetestowania na laptopie:**

1. Dyktowanie: przytrzymanie prawego Ctrl, mówienie, puszczenie — czy tekst się wkleja.
2. Dyktowanie bez trzymania: stuknięcie prawego Ctrl, dłuższa wypowiedź, ponowne
   stuknięcie. Esc anuluje.
3. Prawy Ctrl + inny klawisz (np. Ctrl+C prawym Ctrl) — nie powinno zostawiać
   włączonego nagrywania.
4. Podgląd tekstu na żywo nad paskiem nagrywania (**Audio & Sounds → Recorder overlay**).
5. Karta graficzna: **Models → Acceleration** — jaki komunikat i czasy po pierwszym
   dyktowaniu; czy tekst w trybie „Karta graficzna” nie jest zniekształcony.
6. Pobranie modeli „Base (Quantized)”, „Small”, „Small (Quantized)” w aplikacji
   (same pliki istnieją na Hugging Face).
7. Dyktowanie po ponad 5 minutach przerwy (model jest wtedy zwalniany z pamięci).
8. Limit 60 minut na jedno nagranie.
9. Płynność na baterii i na słabszym sprzęcie.

## 8. Co zostało zmienione względem oryginalnego kodu (0.1.0)

- wydajność na słabszych laptopach: mniej wątków, zwalnianie modelu, wczesne
  ładowanie modelu przy starcie nagrywania, lżejsza nakładka, opóźnione
  rozgrzewanie, kompilacja ReadyToRun, mniejsza paczka,
- trzy lżejsze modele w katalogu,
- podgląd tekstu na żywo,
- automatyczny wybór karta graficzna / procesor z pomiarem i zabezpieczeniem,
- tryb „stuknij lub przytrzymaj” na głównym skrócie, ochrona przed kombinacją
  klawiszy i limit 60 minut na nagranie,
- instalator i automatyczne testy na Windows,
- zmiana nazwy na VoiceScr (bez nagłówka HTTP-Referer do OpenRoutera), licencja GPL v3
  i informacja o pochodzeniu.

Szczegóły każdej zmiany: `git log` na gałęzi roboczej, `CHANGELOG.md` i `README.md`.

## 9. Zapisywanie zmian

```powershell
git add -A
git commit -m "Krótki opis zmiany"
git push
```

Każdy push ze zmianą w `src/`, `tests/`, `installer/` lub w pliku workflow uruchamia
budowanie i testy na Windows. Wynik i gotowy instalator: GitHub → zakładka **Actions** →
ostatnie uruchomienie → **Artifacts** (potrzebne zalogowanie; pliki wygasają po 90 dniach).
Wypchnięcie tagu `v*` tworzy dodatkowo wydanie z instalatorem i archiwum zip.

Skompilowanej aplikacji nie trzyma się już w repozytorium: rozdawaj instalator z Actions.

## 10. Otwarte sprawy

| Sprawa | Stan |
|---|---|
| Scalenie gałęzi roboczej z `main` | do decyzji; `main` ma nadal starą paczkę |
| Nazwa repozytorium `VoiceInk-win` | zmienia się w ustawieniach repozytorium na GitHubie |
| Ikona `app.ico` | różni się od ikony VoiceInk (pomarańczowa fala dźwięku, a nie niebieski mikrofon z piórem), ale jej autor jest nieznany; ustalić pochodzenie |
| Zrzuty ekranu w `docs/screenshots` | pokazują jeszcze nazwę VoiceInk; zrobić nowe |
| Podpis cyfrowy instalatora | brak; SmartScreen ostrzega. Wymaga kupionego certyfikatu |
| Automatyczne aktualizacje | brak |
| Nazwa „VoiceScr” | nie sprawdzano znaków towarowych |

## 11. Licencja

Program powstał na bazie [VoiceInk](https://github.com/Beingpax/VoiceInk)
(GPL v3), więc sam też jest na GPL v3. Każdy, kto dostaje program, musi mieć
dostęp do kodu źródłowego i tekstu licencji (`LICENSE`, w paczce `LICENSE.txt`).

## 12. Praca z Claude Code lokalnie

Otwórz Claude Code w katalogu repozytorium na gałęzi `ccr-7d136b2e-2b1j10`
i wskaż ten plik jako kontekst. Lokalnie Claude może uruchamiać program i
budować go na Twoim Windows, czego nie dało się zrobić w sesji w chmurze.
