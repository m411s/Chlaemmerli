# Neue Tipps, Witze und Sprüche

Alle Nachrichten stehen in [MessageCatalog.cs](../src/Chlaemmerli/Content/MessageCatalog.cs). Jede Zeile ist ein `Tip(…)`, `Joke(…)` oder `Saying(…)` mit Titel und Text.

Regeln, die die Tests prüfen:

- Titel höchstens 40, Text höchstens 220 Zeichen – sonst sprengt er die Sprechblase.
- Kein Text doppelt.
- Schweizer Rechtschreibung: «ss» statt «ß». Zitate und Namen von Schaltflächen in «Guillemets».

Die Büroklammer mischt alle Nachrichten der eingeschalteten Arten und zeigt jede einmal, bevor sie von vorn beginnt.

Nachrichten zur Tageszeit, die Pausen-Erinnerungen und die Begrüssungen stehen in [ContextMessages.cs](../src/Chlaemmerli/Content/ContextMessages.cs). Für sie gelten dieselben Regeln.

## Bärndütsch, Seislerdütsch und Englisch

Der hochdeutsche Text ist der Schlüssel. Zu jedem steht in [Mundart.json](../src/Chlaemmerli/Content/Mundart.json) eine Zeile mit `de`, `be` (Bärndütsch), `sense` (Seislerdütsch) und `en` (Englisch). Das gilt für Nachrichten genauso wie für Menüs, Knöpfe und Fehlermeldungen. Im Code laufen diese Texte über `Texts.L(…)` oder `Texts.F(…)`, in den Fenstern übersetzt `UiTexts.Apply` die festen Texte aus dem XAML.

Wer eine Nachricht neu schreibt oder ändert, ergänzt die Zeile in Mundart.json. Die Tests in `MundartTests` melden:

- Texte ohne Übersetzung. Sie stehen danach in `mundart-missing.json` im Testverzeichnis, im selben Format zum Ausfüllen.
- Einträge, die nicht mehr gebraucht werden, etwa nach einer Textänderung.
- Übersetzungen, die Platzhalter wie `{0}`, das `_` für die Zugriffstaste oder einen Zeilenumbruch verlieren, «ß» enthalten oder die Blase sprengen.

Fehlt eine Übersetzung trotzdem, zeigt Chlämmerli den hochdeutschen Text. Seislerdütsch ist ein Entwurf: Korrekturen bitte direkt in Mundart.json.

## Team-Tipps in tips.json

Ohne neue Version geht es über `tips.json` im Team-Ordner (der Ordner, auf den `Deploy.ps1` veröffentlicht). Chlämmerli liest die Datei alle fünf Minuten neu, wenn sie sich geändert hat. Eine Vorlage mit Beispielen liegt in [tips.example.json](tips.example.json). Ein Test prüft, dass sie gültig ist.

```json
{
  "messages": [
    { "kind": "Tip", "title": "Kleine Changesets", "text": "Lieber mehrere kleine Changesets als ein grosses." },
    { "kind": "Joke", "title": "Get Latest", "text": "…" },
    { "kind": "Saying", "title": "Team-Weisheit", "text": "…" }
  ]
}
```

- `kind` ist `Tip`, `Joke` oder `Saying`. Fehlt es, gilt `Tip`. Die Einstellungen für Tipps, Witze und Sprüche gelten auch hier.
- Für Titel und Text gelten die Regeln oben. Kommentare (`//`) und ein Komma nach dem letzten Eintrag sind erlaubt.
- Ungültige Einträge überspringt Chlämmerli und schreibt den Grund in `chlaemmerli.log`. Ist die ganze Datei kaputt oder fehlt sie, bleiben nur die eingebauten Nachrichten.
- Hat eine Team-Nachricht denselben Text wie eine eingebaute, erscheint sie nur einmal.

Zum Prüfen nach dem Bearbeiten (gibt die Anzahl Einträge aus oder meldet den JSON-Fehler mit Zeile):

```powershell
$options = [System.Text.Json.JsonDocumentOptions]@{ CommentHandling = 'Skip'; AllowTrailingCommas = $true }
[System.Text.Json.JsonDocument]::Parse((Get-Content (Join-Path $env:CHLAEMMERLI_TEAM_DIRECTORY tips.json) -Raw), $options).RootElement.GetProperty('messages').GetArrayLength()
```

Längen und Arten prüft erst Chlämmerli selbst. Was es überspringt, steht in `chlaemmerli.log`.
