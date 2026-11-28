# VoiceInk dla Windows

Dyktowanie głosowe do dowolnej aplikacji: przytrzymaj skrót, mów, puść — tekst
zostanie wpisany tam, gdzie jest kursor. Rozpoznawanie mowy działa lokalnie
(whisper.cpp), opcjonalnie przez usługi chmurowe.

## Uruchomienie

Pobierz zawartość repozytorium i uruchom `VoiceInk.exe` (Windows 10/11, 64-bit).
Nie trzeba instalować .NET — środowisko jest dołączone do paczki.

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

Kod w `src/VoiceInk.Windows` został odtworzony z opublikowanego `VoiceInk.dll`
(dekompilacja), dlatego nie ma komentarzy, a część nazw zmiennych jest
automatyczna. Interfejs XAML jest dołączony jako skompilowany plik
`Resources/VoiceInk.g.resources`.
