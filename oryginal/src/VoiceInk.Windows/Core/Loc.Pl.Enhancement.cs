using System.Collections.Generic;

namespace VoiceInk.Windows.Core;

static class LocPlEnhancement
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Init() => Loc.Add(new Dictionary<string, string>
    {
        // Prompt titles
        ["Default"] = "Domyślny",
        ["Chat"] = "Czat",
        ["Email"] = "E-mail",
        ["Rewrite"] = "Przepisywanie",
        ["Assistant"] = "Asystent",

        // Assistant page
        ["Send"] = "Wyślij",
        ["In Assistant mode, what you say is treated as a request: the AI answers it (using the selected text, clipboard and screen as context) and the answer is pasted where you are typing. Pick Assistant mode for an app or hotkey on the Modes page."] =
            "W trybie Asystenta to, co powiesz, jest traktowane jako polecenie: AI odpowiada na nie (używając zaznaczonego tekstu, schowka i ekranu jako kontekstu), a odpowiedź jest wklejana tam, gdzie piszesz. Wybierz tryb Asystenta dla aplikacji lub skrótu na stronie Tryby.",
        ["Assistant prompt"] = "Prompt asystenta",
        ["Clear conversation"] = "Wyczyść rozmowę",
        ["You"] = "Ty",
        ["Thinking..."] = "Myślę...",
        ["No conversation yet. Use Assistant mode with your hotkey to ask something by voice."] = "Brak rozmowy. Użyj trybu Asystenta ze skrótem klawiszowym, aby zadać pytanie głosem.",
        ["{0} / {1}  -  prompt: {2}  -  mode: {3}"] = "{0} / {1}  -  prompt: {2}  -  tryb: {3}",
        ["Cancelled."] = "Anulowano.",

        // Enhancement page
        ["AI Enhancement"] = "Ulepszanie AI",
        ["Clean up transcripts with an AI model of your choice. Your API keys are stored encrypted for this Windows user only."] = "Popraw transkrypcje za pomocą wybranego modelu AI. Klucze API są przechowywane w postaci zaszyfrowanej, tylko dla tego użytkownika Windows.",
        ["Enable AI enhancement"] = "Włącz ulepszanie AI",
        ["Provider"] = "Dostawca",
        ["API key"] = "Klucz API",
        ["Base URL"] = "Bazowy adres URL",
        ["Model"] = "Model",
        ["Fetch models"] = "Pobierz modele",
        ["Template"] = "Szablon",
        ["Command"] = "Polecenie",
        ["Timeout (s)"] = "Limit czasu (s)",
        ["Runs in PowerShell. The prompt is sent on stdin, or use $VOICEINK_SYSTEM_PROMPT, $VOICEINK_USER_PROMPT and $VOICEINK_FULL_PROMPT in the command."] = "Uruchamiane w PowerShell. Prompt jest przekazywany przez stdin lub użyj w poleceniu $VOICEINK_SYSTEM_PROMPT, $VOICEINK_USER_PROMPT i $VOICEINK_FULL_PROMPT.",
        ["Retry once on timeout"] = "Ponów raz po przekroczeniu limitu czasu",
        ["Test connection"] = "Testuj połączenie",
        ["Fetching models..."] = "Pobieranie modeli...",
        ["Found {0} models."] = "Znaleziono modeli: {0}.",
        ["Could not fetch models: "] = "Nie udało się pobrać modeli: ",
        ["Testing..."] = "Testowanie...",
        ["Connected. Reply: "] = "Połączono. Odpowiedź: ",
        ["Failed: "] = "Niepowodzenie: ",
        ["Context sent to the AI"] = "Kontekst wysyłany do AI",
        ["Extra information that helps the model fix names and understand references. Modes can override these."] = "Dodatkowe informacje pomagające modelowi poprawiać nazwy i rozumieć odniesienia. Tryby mogą je nadpisywać.",
        ["Use selected text"] = "Użyj zaznaczonego tekstu",
        ["Use clipboard content"] = "Użyj zawartości schowka",
        ["Use text from the active window (screen context)"] = "Użyj tekstu z aktywnego okna (kontekst ekranu)",
        ["Prompts"] = "Prompty",
        ["Click a prompt to make it the default. Built-in prompts are read-only; duplicate one to customize it."] = "Kliknij prompt, aby ustawić go jako domyślny. Wbudowane prompty są tylko do odczytu; zduplikuj prompt, aby go dostosować.",
        ["+ New prompt"] = "+ Nowy prompt",
        ["Use system instructions (wrap with VoiceInk's transcript-cleaning rules)"] = "Użyj instrukcji systemowych (opakuj regułami czyszczenia transkrypcji VoiceInk)",
        ["Save"] = "Zapisz",
        ["Delete"] = "Usuń",
        ["Duplicate as custom"] = "Duplikuj jako własny",
        [" (copy)"] = " (kopia)",
        ["Title"] = "Tytuł",
        ["Click: use as default. Double-click: view/edit."] = "Kliknięcie: użyj jako domyślny. Dwukrotne kliknięcie: podgląd/edycja.",
        ["Please enter a title."] = "Wpisz tytuł.",
        ["Filler words"] = "Słowa-wypełniacze",
        ["Words removed from the transcript when filler removal is on (e.g. \"um\", \"uh\")."] = "Słowa usuwane z transkrypcji, gdy włączone jest usuwanie wypełniaczy (np. „yyy”, „eee”).",
        ["Add"] = "Dodaj",
        ["Reset to defaults"] = "Przywróć domyślne",

        // Errors
        ["AI provider not configured. Please check your API key."] = "Dostawca AI nie jest skonfigurowany. Sprawdź swój klucz API.",
        ["AI enhancement failed to process the text."] = "Ulepszanie AI nie zdołało przetworzyć tekstu.",
        ["Enhancement request timed out. Check your connection or increase the timeout duration."] = "Żądanie ulepszenia przekroczyło limit czasu. Sprawdź połączenie lub zwiększ limit czasu.",
        ["Network connection failed. Check your internet."] = "Błąd połączenia sieciowego. Sprawdź połączenie z internetem.",
        ["Rate limit exceeded. Please try again later."] = "Przekroczono limit żądań. Spróbuj ponownie później.",
        ["The AI provider's server encountered an error. Please try again later."] = "Serwer dostawcy AI napotkał błąd. Spróbuj ponownie później.",
        ["The AI provider stopped before completing the enhancement."] = "Dostawca AI przerwał przed ukończeniem ulepszania.",
        ["Enhancement failed: "] = "Ulepszanie nie powiodło się: ",
        ["Re-enhancement failed: "] = "Ponowne ulepszanie nie powiodło się: ",
        ["Transcription saved, but enhancement failed: "] = "Transkrypcja zapisana, ale ulepszanie nie powiodło się: ",
        ["Authentication failed (HTTP {0}). Check your API key. {1}"] = "Uwierzytelnianie nie powiodło się (HTTP {0}). Sprawdź swój klucz API. {1}",
        ["HTTP {0}: {1}"] = "HTTP {0}: {1}",
        ["AI enhancement failed ({0}): {1}"] = "Ulepszanie AI nie powiodło się ({0}): {1}",
        ["Local CLI command is not configured. Load a template or enter a command first."] = "Polecenie lokalnego CLI nie jest skonfigurowane. Najpierw wczytaj szablon lub wpisz polecenie.",
        ["Failed to execute Local CLI command: "] = "Nie udało się wykonać polecenia lokalnego CLI: ",
        ["Local CLI command timed out after {0} seconds."] = "Polecenie lokalnego CLI przekroczyło limit czasu po {0} s.",
        ["Local CLI command was not found. Use an absolute path or fix your PATH. Details: "] = "Nie znaleziono polecenia lokalnego CLI. Użyj ścieżki bezwzględnej lub popraw zmienną PATH. Szczegóły: ",
        ["Local CLI command returned empty output."] = "Polecenie lokalnego CLI zwróciło pusty wynik.",
    });
}
