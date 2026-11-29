# VoiceInk dla Windows

Dyktowanie głosowe do dowolnej aplikacji: przytrzymaj skrót, mów, puść — tekst
zostanie wpisany tam, gdzie jest kursor. Rozpoznawanie mowy działa lokalnie
(whisper.cpp), opcjonalnie przez usługi chmurowe.

## Instalacja

Uruchom `VoiceInk-Setup-0.2.0.exe` (Windows 10/11, 64-bit). Instalator:

- instaluje aplikację dla bieżącego użytkownika w `%LOCALAPPDATA%\Programs\VoiceInk`
  i nie wymaga uprawnień administratora,
- dodaje skrót w menu Start (opcjonalnie na pulpicie) i wpis w „Aplikacje i funkcje”,
- przy aktualizacji zastępuje pliki programu; ustawienia, historia i modele
  (`%APPDATA%\VoiceInk`) zostają.

Instalator nie jest podpisany cyfrowo, więc Windows SmartScreen pokaże
ostrzeżenie („Więcej informacji” → „Uruchom mimo to”).

Instalator powstaje automatycznie w GitHub Actions (zakładka **Actions** →
ostatnie uruchomienie → **Artifacts**). Bez instalatora wystarczy pobrać
zawartość repozytorium i uruchomić `VoiceInk.exe`; .NET jest dołączony.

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

- `VOICEINK_THREADS` — liczba wątków Whispera,
- `VOICEINK_UNLOAD_MINUTES` — po ilu minutach zwalniać model (0 = nigdy).

Aktualne wartości pokazuje **Settings → Diagnostics → Copy diagnostics**.

## Budowanie ze źródeł

Wymagany .NET SDK 9.

```
cd src/VoiceInk.Windows
dotnet publish -c Release -o ../../publish
```

Instalator (wymaga [NSIS 3](https://nsis.sourceforge.io/)), z katalogu głównego:

```
makensis -DSRC=publish -DICON=src/VoiceInk.Windows/app.ico -DVERSION=0.2.0 installer/VoiceInk.nsi
```

Kod w `src/VoiceInk.Windows` został odtworzony z opublikowanego `VoiceInk.dll`
(dekompilacja), dlatego nie ma komentarzy, a część nazw zmiennych jest
automatyczna. Interfejs XAML jest dołączony jako skompilowany plik
`Resources/VoiceInk.g.resources`.

## Pochodzenie i licencja

Ten program powstał na bazie [VoiceInk](https://github.com/Beingpax/VoiceInk)
autorstwa Beingpax (aplikacja dla macOS) i jest jego nieoficjalną wersją dla
Windows. Nie jest powiązany z autorami oryginału ani przez nich wspierany.

Oryginał jest udostępniony na licencji GNU General Public License v3.0, dlatego
ten program również jest na niej udostępniony — pełny tekst w pliku
[LICENSE](LICENSE). W praktyce oznacza to, że każdy, kto dostaje program, ma
prawo dostać także jego kod źródłowy (`src/`) i dalej go zmieniać oraz
rozpowszechniać na tych samych warunkach.
