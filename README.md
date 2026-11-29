# VoiceScr

Dawniej „VoiceInk dla Windows”. Przy pierwszym uruchomieniu pod nową nazwą program
przejmuje dotychczasowe ustawienia, historię i pobrane modele.

Dyktowanie głosowe do dowolnej aplikacji: przytrzymaj skrót, mów, puść — tekst
zostanie wpisany tam, gdzie jest kursor. Rozpoznawanie mowy działa lokalnie
(whisper.cpp), opcjonalnie przez usługi chmurowe.

## Instalacja

Uruchom `VoiceScr-Setup-0.2.0.exe` (Windows 10/11, 64-bit). Instalator:

- instaluje aplikację dla bieżącego użytkownika w `%LOCALAPPDATA%\Programs\VoiceScr`
  i nie wymaga uprawnień administratora,
- dodaje skrót w menu Start (opcjonalnie na pulpicie) i wpis w „Aplikacje i funkcje”,
- przy aktualizacji zastępuje pliki programu; ustawienia, historia i modele
  (`%APPDATA%\VoiceScr`) zostają.

Instalator nie jest podpisany cyfrowo, więc Windows SmartScreen pokaże
ostrzeżenie („Więcej informacji” → „Uruchom mimo to”).

Instalator powstaje automatycznie w GitHub Actions (zakładka **Actions** →
ostatnie uruchomienie → **Artifacts**). Bez instalatora wystarczy pobrać
zawartość repozytorium i uruchomić `VoiceScr.exe`; .NET jest dołączony.

## Dwa sposoby dyktowania

Domyślnie oba są pod jednym klawiszem (prawy Ctrl), w trybie „Stuknij lub
przytrzymaj”:

- **Przytrzymanie** — mów, dopóki trzymasz klawisz; puszczenie kończy. Do
  krótkich wypowiedzi.
- **Stuknięcie** — nagrywanie trwa bez trzymania klawisza; drugie stuknięcie
  kończy, Esc anuluje. Do dłuższych tekstów.

Jeśli prawy Ctrl zostanie użyty w kombinacji z innym klawiszem, rozpoczęte
nagranie jest porzucane. Jedno nagranie trwa najwyżej 60 minut; po tym czasie
jest zatrzymywane i rozpoznawane. Skróty i tryb każdego z nich (Przełącznik /
Przytrzymaj i mów / Stuknij lub przytrzymaj) ustawia się na stronie
**Shortcuts**; drugi skrót nagrywania może mieć inny tryb niż pierwszy.

## Zintegrowana karta graficzna

Modele lokalne mogą działać na karcie graficznej (Vulkan) albo na procesorze.
Na zintegrowanych kartach bywa różnie: nowsze układy przyspieszają
rozpoznawanie, starsze są wolniejsze od procesora, a stare sterowniki potrafią
zawiesić program. Dlatego domyślny tryb **Automatycznie**:

1. przy pierwszym załadowaniu modelu mierzy czas na karcie i na procesorze,
2. wybiera kartę tylko wtedy, gdy jest wyraźnie szybsza (o ponad 10%),
3. zapamiętuje wynik osobno dla każdego modelu,
4. jeśli program nie przetrwał próby użycia karty (awaria lub zawieszenie),
   przy następnym uruchomieniu przechodzi na procesor.

Pierwsze załadowanie modelu trwa przez to dłużej (model jest wczytywany kilka
razy). Ustawienie i wynik pomiaru: **Models → Local models → Acceleration**
(Automatycznie / Karta graficzna / Tylko procesor, przycisk „Zmierz ponownie”
po aktualizacji sterowników). Do działania na karcie potrzebny jest sterownik
z obsługą Vulkan; bez niego program używa procesora.

## Podgląd tekstu na żywo

Podczas nagrywania nad paskiem nagrywania pojawia się rozpoznany dotąd tekst
(ostatnie ok. 180 znaków). Podgląd:

- działa tylko z modelami lokalnymi; przy modelach chmurowych jest pomijany,
- co kilka sekund ponownie rozpoznaje ostatnie 25 s nagrania, więc zużywa
  dodatkowo procesor — odstęp sam się wydłuża, gdy komputer nie nadąża,
- jest orientacyjny: tekst końcowy powstaje z jednego przejścia po całym
  nagraniu i może się nieznacznie różnić,
- jest domyślnie wyłączony na słabym sprzęcie; przełącznik:
  **Audio & Sounds → Recorder overlay → Show live text preview**.

## Słabsze komputery i laptopy

Aplikacja sama dopasowuje się do sprzętu:

| Co | Jak działa |
|---|---|
| Wątki Whispera | około połowy rdzeni logicznych (2–8), na baterii najwyżej 4 |
| Model w pamięci | zwalniany po 5 min bezczynności (bateria lub do 8 GB RAM-u), w pozostałych przypadkach po 15 min; ładuje się ponownie w tle, gdy zaczniesz nagrywać |
| Start aplikacji | na słabym sprzęcie lub baterii model jest rozgrzewany 6 s po starcie, żeby okno pojawiło się szybciej |
| Nakładka nagrywania | na słabym sprzęcie lub baterii 15 klatek/s zamiast 30; bez cienia na słabym sprzęcie |

„Słaby sprzęt” oznacza najwyżej 4 rdzenie logiczne albo najwyżej 8 GB RAM-u.

Polecane modele na słabszy komputer (strona **Models**): **Base (Quantized)**
albo **Small (Quantized)**. Modele Large są na takim sprzęcie bardzo wolne.

Ustawienia można wymusić zmiennymi środowiskowymi:

- `VOICESCR_THREADS` — liczba wątków Whispera,
- `VOICESCR_UNLOAD_MINUTES` — po ilu minutach zwalniać model (0 = nigdy).

Aktualne wartości pokazuje **Settings → Diagnostics → Copy diagnostics**.

## Budowanie ze źródeł

Wymagany .NET SDK 9.

```
cd src/VoiceScr.Windows
dotnet publish -c Release -o ../../publish
```

Instalator (wymaga [NSIS 3](https://nsis.sourceforge.io/)), z katalogu głównego:

```
makensis -DSRC=publish -DICON=src/VoiceScr.Windows/app.ico -DVERSION=0.2.0 installer/VoiceScr.nsi
```

Kod w `src/VoiceScr.Windows` został odtworzony z opublikowanego `VoiceScr.dll`
(dekompilacja), dlatego nie ma komentarzy, a część nazw zmiennych jest
automatyczna. Interfejs XAML jest dołączony jako skompilowany plik
`Resources/VoiceScr.g.resources`.

## Pochodzenie i licencja

Ten program powstał na bazie [VoiceInk](https://github.com/Beingpax/VoiceInk)
autorstwa Beingpax (aplikacja dla macOS) i jest jego nieoficjalną wersją dla
Windows. Nie jest powiązany z autorami oryginału ani przez nich wspierany.

Oryginał jest udostępniony na licencji GNU General Public License v3.0, dlatego
ten program również jest na niej udostępniony — pełny tekst w pliku
[LICENSE](LICENSE). W praktyce oznacza to, że każdy, kto dostaje program, ma
prawo dostać także jego kod źródłowy (`src/`) i dalej go zmieniać oraz
rozpowszechniać na tych samych warunkach.
