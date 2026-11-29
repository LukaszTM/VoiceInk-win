# VoiceScr — praca lokalna

Wszystko, czego potrzeba, żeby dalej rozwijać program na własnym komputerze.
Stan na 29 listopada 2026, wersja 0.2.0.

## 1. Co zainstalować

| Narzędzie | Po co | Uwagi |
|---|---|---|
| Windows 10 lub 11, 64-bit | uruchamianie i testy | aplikacja jest tylko dla Windows x64 |
| [.NET SDK 9](https://dotnet.microsoft.com/download/dotnet/9.0) | budowanie | dowolna wersja 9.0.x |
| [Git](https://git-scm.com/download/win) | pobranie repozytorium | |
| [NSIS 3](https://nsis.sourceforge.io/Download) | budowanie instalatora | tylko jeśli budujesz instalator |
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

Repozytorium jest duże (kilkaset MB), bo trzyma skompilowaną aplikację.

## 3. Budowanie i uruchamianie

Wszystkie polecenia z katalogu głównego repozytorium.

```powershell
# szybkie uruchomienie podczas pracy nad kodem
dotnet run --project src/VoiceScr.Windows/VoiceScr.csproj -c Debug

# pełna paczka do rozdania (folder publish\, ok. 260 MB)
dotnet publish src/VoiceScr.Windows/VoiceScr.csproj -c Release -o publish

# instalator (wymaga NSIS)
& "${env:ProgramFiles(x86)}\NSIS\makensis.exe" /DSRC=$PWD\publish /DICON=$PWD\src\VoiceScr.Windows\app.ico /DVERSION=0.2.0 /DOUTFILE=$PWD\VoiceScr-Setup-0.2.0.exe installer\VoiceScr.nsi
```

Przydatne przełączniki `VoiceScr.exe`:

- `--multi` — pozwala uruchomić drugą kopię obok już działającej,
- `--selftest plik.wav` — przepuszcza plik WAV (16 kHz, mono, 16 bit) przez całe
  dyktowanie i kończy program; błąd trafia do `%APPDATA%\VoiceScr\selftest-error.txt`.

Folder `publish\` i plik instalatora nie są śledzone przez gita — nie dodawaj ich
do commitów (patrz punkt 9).

## 4. Układ repozytorium

| Ścieżka | Zawartość |
|---|---|
| `src/VoiceScr.Windows/` | kod źródłowy (C#, WPF, .NET 9) i `VoiceScr.csproj` |
| `src/VoiceScr.Windows/VoiceScr.Windows.Core/` | potok dyktowania, ustawienia, tłumaczenia (`Loc*.cs`) |
| `src/VoiceScr.Windows/VoiceScr.Windows.Services/` | dźwięk, Whisper, skróty, wklejanie, AI, modele |
| `src/VoiceScr.Windows/VoiceScr.Windows.UI/` i `UI.Pages/` | okna i strony ustawień |
| `src/VoiceScr.Windows/Resources/` | skompilowany interfejs XAML (patrz punkt 5) |
| `installer/VoiceScr.nsi` | skrypt instalatora |
| `tools/ResGen/` | narzędzie do składania pliku zasobów interfejsu |
| `.github/workflows/build.yml` | automatyczne budowanie i test na Windows |
| pliki `*.dll`, `VoiceScr.exe` itd. w katalogu głównym | gotowa aplikacja (kopia folderu `publish\`) |
| `README.md`, `LICENSE` | opis dla użytkownika, licencja GPL v3 |

Najważniejsze pliki przy typowych zmianach:

| Chcę zmienić | Plik |
|---|---|
| przebieg nagranie → tekst → wklejenie | `Core/DictationPipeline.cs` |
| skróty i tryby nagrywania | `Services/ShortcutService.cs`, `UI.Pages/ShortcutsPage.cs` |
| rozpoznawanie lokalne (Whisper) | `Services/Transcriber.cs`, `Services/TranscriptionService.cs` |
| karta graficzna / procesor | `Services/Acceleration.cs` |
| progi dla słabszych komputerów | `Services/PerformanceTuning.cs` |
| podgląd tekstu na żywo | `Services/LivePreview.cs`, `UI/OverlayWindow.cs` |
| listę modeli do pobrania | `Services/ModelCatalog.cs` |
| polskie tłumaczenia | `Core/LocPl*.cs` (klucz = tekst angielski) |

## 5. Rzeczy nietypowe, o których trzeba wiedzieć

**Kod pochodzi z dekompilacji.** Oryginalnych źródeł nie było, więc kod odtworzono
z `VoiceInk.dll` (ILSpy). Skutki: brak komentarzy, zmienne lokalne nazywają się
`text2`, `num3` itd., a część konstrukcji wygląda nienaturalnie. Działa, ale
czyta się gorzej. Jeśli odzyskasz oryginalne źródła (folder `VoiceInk.Windows`
z pulpitu komputera, na którym powstała pierwsza wersja), warto przenieść do
nich zmiany z tej gałęzi i dalej pracować na nich.

**Interfejs XAML jest dołączony w postaci skompilowanej.** Nie ma plików `.xaml`.
Dwa pliki BAML (`Resources/app.baml`, `Resources/ui/settingswindow.baml`) są
spakowane do `Resources/VoiceScr.g.resources`, a projekt dołącza ten plik.
Prawie cały interfejs jest i tak budowany w kodzie C#, więc rzadko trzeba to
ruszać. Po podmianie pliku BAML złóż zasoby od nowa:

```powershell
$r = "src/VoiceScr.Windows/Resources"
dotnet run --project tools/ResGen -- $r/VoiceScr.g.resources app.baml $r/app.baml ui/settingswindow.baml $r/ui/settingswindow.baml
```

**Nazwa zestawu musi zostać `VoiceScr`.** Pliki BAML odwołują się do niej. Zmiana
nazwy programu na inną wymaga poprawienia tej nazwy także wewnątrz plików BAML.

**Wersja .NET jest przypięta do 9.0.13** w `VoiceScr.csproj` (sekcja
`KnownFrameworkReference`). Żeby brać najnowsze poprawki .NET, usuń tę sekcję.

**Wersję programu zmienia się w czterech miejscach:** `Properties/AssemblyInfo.cs`
(trzy atrybuty), `<Version>` w `VoiceScr.csproj`, `VERSION` w
`.github/workflows/build.yml` oraz parametr `/DVERSION` przy budowaniu instalatora.

## 6. Dane programu na komputerze

| Co | Gdzie |
|---|---|
| ustawienia, historia, słownik, logi | `%APPDATA%\VoiceScr\` |
| pobrane modele | `%APPDATA%\VoiceScr\models\` |
| log | `%APPDATA%\VoiceScr\voicescr.log` |
| zainstalowany program | `%LOCALAPPDATA%\Programs\VoiceScr\` |
| autostart | rejestr `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, wartość `VoiceScr` |

Czysty start (jak u nowego użytkownika): zamknij program i zmień nazwę folderu
`%APPDATA%\VoiceScr`. Stary folder `%APPDATA%\VoiceInk` jest przy starcie
automatycznie przenoszony do nowego.

Zmienne środowiskowe do testów:

- `VOICESCR_THREADS` — liczba wątków Whispera,
- `VOICESCR_UNLOAD_MINUTES` — po ilu minutach bezczynności zwalniać model (0 = nigdy).

Diagnostyka: **Settings → Diagnostics → Copy diagnostics** (wątki, RAM, czy
komputer uznano za słaby, tryb karty graficznej).

## 7. Co jest sprawdzone, a co nie

Sprawdzone automatycznie na Windows (GitHub Actions, serwer bez mikrofonu i bez
karty graficznej):

- program się buduje, startuje i działa po 20 sekundach,
- stary folder danych jest przejmowany,
- instalator instaluje, zainstalowany program startuje, deinstalator usuwa.

**Niesprawdzone przez nikogo — do przetestowania na laptopie:**

1. Dyktowanie: przytrzymanie prawego Ctrl, mówienie, puszczenie — czy tekst się wkleja.
2. Dyktowanie bez trzymania: stuknięcie prawego Ctrl, dłuższa wypowiedź, ponowne
   stuknięcie. Esc anuluje.
3. Prawy Ctrl + inny klawisz (np. Ctrl+C prawym Ctrl) — nie powinno zostawiać
   włączonego nagrywania.
4. Podgląd tekstu na żywo nad paskiem nagrywania (**Audio & Sounds → Recorder overlay**).
5. Karta graficzna: **Models → Acceleration** — jaki komunikat i czasy po pierwszym
   dyktowaniu; czy tekst w trybie „Karta graficzna” nie jest zniekształcony.
6. Pobranie modeli „Base (Quantized)”, „Small”, „Small (Quantized)” — nazwy plików
   nie były sprawdzone w źródle pobierania.
7. Dyktowanie po ponad 5 minutach przerwy (model jest wtedy zwalniany z pamięci).
8. Płynność na baterii i na słabszym sprzęcie.

## 8. Co zostało zmienione względem pierwotnej paczki

- wydajność na słabszych laptopach: mniej wątków, zwalnianie modelu, lżejsza
  nakładka, opóźnione rozgrzewanie, kompilacja ReadyToRun, mniejsza paczka,
- trzy lżejsze modele w katalogu,
- podgląd tekstu na żywo,
- automatyczny wybór karta graficzna / procesor z pomiarem i zabezpieczeniem,
- tryb „stuknij lub przytrzymaj” na głównym skrócie i limit 60 minut na nagranie,
- instalator i automatyczne testy na Windows,
- zmiana nazwy na VoiceScr, licencja GPL v3 i informacja o pochodzeniu.

Szczegóły każdej zmiany: `git log` na gałęzi roboczej oraz `README.md`.

## 9. Zapisywanie zmian

```powershell
git add -A
git commit -m "Krótki opis zmiany"
git push
```

Każdy push ze zmianą w `src/`, `installer/` lub w pliku workflow uruchamia test
na Windows. Wynik i gotowy instalator: GitHub → zakładka **Actions** → ostatnie
uruchomienie → **Artifacts** (potrzebne zalogowanie; pliki wygasają po 90 dniach).

Skompilowana aplikacja w katalogu głównym repozytorium nie odświeża się sama.
Po zmianach w kodzie albo skopiuj do katalogu głównego zawartość `publish\`,
albo — lepiej — usuń te pliki z repozytorium i rozdawaj wyłącznie instalator
z Actions. Wtedy każda nowa wersja nie dokłada setek MB do historii.

## 10. Otwarte sprawy

| Sprawa | Stan |
|---|---|
| Scalenie gałęzi roboczej z `main` | do decyzji; `main` ma nadal starą paczkę |
| Nazwa repozytorium `VoiceInk-win` | zmienia się w ustawieniach repozytorium na GitHubie |
| Ikona `app.ico` | nie wiadomo, czy pochodzi z oryginalnego VoiceInk; jeśli tak, wymienić |
| Podpis cyfrowy instalatora | brak; SmartScreen ostrzega. Wymaga kupionego certyfikatu |
| Automatyczne aktualizacje | brak |
| Nazwa „VoiceScr” | nie sprawdzano znaków towarowych |
| Testy jednostkowe | brak w repozytorium |
| Binaria w repozytorium | patrz punkt 9 |

## 11. Licencja

Program powstał na bazie [VoiceInk](https://github.com/Beingpax/VoiceInk)
(GPL v3), więc sam też jest na GPL v3. Każdy, kto dostaje program, musi mieć
dostęp do kodu źródłowego i tekstu licencji (`LICENSE`, w paczce `LICENSE.txt`).

## 12. Praca z Claude Code lokalnie

Otwórz Claude Code w katalogu repozytorium na gałęzi `ccr-7d136b2e-2b1j10`
i wskaż ten plik jako kontekst. Lokalnie Claude może uruchamiać program i
budować go na Twoim Windows, czego nie dało się zrobić w sesji w chmurze.
