# Architektur

Technischer Überblick über **Chlämmerli** für alle, die am Code arbeiten oder ihn prüfen. Das Dokument beschreibt den Stand, wie er gebaut ist. Die Bedienung steht unter [Benutzung](usage.md), das Sprachmodell unter [Chlämmerli AI](ai.md), Pakete und Veröffentlichung unter [Build, Pakete und CI](deployment.md), gespeicherte und gesendete Daten unter [Datenschutz](../PRIVACY.md).

Der Aufbau lehnt sich an [arc42](https://arc42.org) an.

Status: in Entwicklung, vor Version 1.0. «Frag Chlämmerli» ist ein Prototyp.

## 1. Kontext und Umfang

Chlämmerli ist eine Desktop-App für einen einzelnen Benutzer. Sie läuft im Hintergrund, zeigt in Abständen Tipps, Witze und Sprüche und beantwortet auf Wunsch Fragen. Einen eigenen Server gibt es nicht.

```mermaid
flowchart LR
    user(["Benutzer"])
    app["Chlämmerli<br/>ein Prozess, Tray und Fenster"]
    os["Betriebssystem<br/>Autostart, Schlüsselbund,<br/>Nicht stören"]
    team[("Team-Ordner, freiwillig<br/>tips.json, Modell")]
    github["GitHub-Releases"]
    hf["Hugging Face<br/>Sprachmodell"]
    server["Eigener KI-Server, freiwillig<br/>OpenAI-kompatibel"]

    user <--> app
    app <--> os
    app -- "liest" --> team
    app -- "Updates" --> github
    app -- "Download nach Bestätigung" --> hf
    app -- "Fragen und Gespräch" --> server
```

**Dazu gehören:** Nachrichten nach Zeitplan und auf Klick, Pausen-Erinnerungen, «Frag Chlämmerli» mit eingebautem Modell oder eigenem Server, Team-Tipps, Autostart und Updates.

**Nicht dazu gehören:** Konten, Telemetrie und ein Abgleich zwischen Geräten. Den Team-Ordner liest die App nur.

## 2. Ziele und Randbedingungen

Eine Rangliste von Qualitätszielen gibt es im Repo nicht. Diese Punkte ziehen sich durch Dokumente und Code:

| Ziel | Bedeutung |
| --- | --- |
| **Nicht stören** | Automatische Nachrichten warten bei Präsentation, Vollbild, gesperrtem Bildschirm und Anruf (nur Windows). Das Modell rechnet mit der Hälfte der Prozessorkerne. |
| **Datensparsamkeit** | Fragen bleiben auf dem Rechner, ausser ein eigener Server ist eingetragen. Grosse Downloads brauchen eine Bestätigung. |
| **Einfache Verteilung** | Eine eigenständige Einzeldatei je System, ohne Installation und ohne installiertes .NET. |
| **Robust ohne Netz** | Ein fehlender oder hängender Team-Ordner blockiert die Oberfläche nicht. |

Randbedingungen:

- Nachrichten und Oberfläche sind auf Hochdeutsch in Schweizer Rechtschreibung geschrieben. Dieser Text ist zugleich der Schlüssel für die Übersetzungen.
- Nachrichten müssen in die Sprechblase passen. `MessageRules` legt die Längen fest.
- macOS-Pakete entstehen nur auf einem Mac, weil nur er die Programmdatei signieren kann.

## 3. Lösungsstrategie

| Thema | Ansatz |
| --- | --- |
| Aufbau | Ein Avalonia-Projekt, ein Prozess. `App` verbindet die Teile und steuert den Ablauf mit Timern. Kein Dependency-Injection-Container, keine View-Models. |
| Systemunterschiede | Direkte Abfragen mit `OperatingSystem.Is…` an der jeweiligen Stelle. Was ein System nicht kann, gilt als «frei» oder «unbekannt». |
| Sprachmodell | Eine Schnittstelle `IChatBackend` mit zwei Umsetzungen: llama.cpp im eigenen Prozess oder ein HTTP-Server. |
| Native Bibliotheken | llama.cpp steckt als ZIP in der App und wird beim ersten Gebrauch entpackt. So bleibt die Verteilung eine einzelne Datei. |
| Inhalte | Nachrichten stehen im Code, Übersetzungen in einer eingebetteten JSON-Datei. Team-Tipps kommen zur Laufzeit dazu. |
| Updates | Immer aus den GitHub-Releases. Die App ersetzt ihre eigene Programmdatei. |

## 4. Bausteine

```mermaid
flowchart TB
    program["Program<br/>Einzelinstanz, Start"] --> app["App<br/>Tray, Timer, Ablauf"]
    app --> views["Views<br/>Büroklammer, Einstellungen"]
    app --> content["Content<br/>Nachrichten, Sprachen"]
    app --> ai["Ai<br/>Frag Chlämmerli"]
    app --> settings["Settings<br/>Einstellungen, Autostart, Updates"]
    app --> presence["Presence<br/>Nicht stören, Leerlauf"]
    views --> content
    views --> settings
    views --> ai
    settings --> content
    ai --> content
    ai --> settings
```

Alle Pfade liegen unter [`src/Chlaemmerli`](../src/Chlaemmerli).

| Ort | Aufgabe | Wichtige Typen |
| --- | --- | --- |
| `Program.cs` | Sperre für ein einziges Exemplar, Übernahme alter Daten, Start von Avalonia | `Program`, `LegacyMigration` |
| `App.axaml.cs` | Tray-Menü, Zeitpläne, Reihenfolge der Nachrichten, Ablauf von Fragen und Updates | `App` |
| `Views/` | Fenster der Büroklammer mit Sprechblase, Einstellungen, gezeichnetes Tray-Symbol, Übersetzung der XAML-Texte | `AssistantWindow`, `SettingsWindow`, `TrayIconArt`, `UiTexts` |
| `Content/` | Katalog, gemischter Stapel, Nachrichten zur Tageszeit, Pausen, Verkleidung, Team-Tipps, Sprachen | `MessageCatalog`, `MessageDeck`, `ContextMessages`, `BreakCoach`, `Seasons`, `SharedTips`, `Texts` |
| `Ai/` | Gespräch, die beiden Backends, Modell suchen und holen, native Laufzeit | `AiAssistant`, `LlamaBackend`, `ServerBackend`, `ModelStore`, `LlamaRuntime` |
| `Settings/` | `settings.json`, Schlüsselbund, Autostart, lokale Kopie, Updates | `SettingsStore`, `ServerKeys`, `Autostart`, `LocalInstall`, `GitHubUpdate`, `Restart` |
| `Presence.cs` | Fragt Windows nach Präsentation, Vollbild, Mikrofon, Kamera und Leerlauf | `Presence` |
| `AppFolders.cs`, `Diagnostics.cs` | Datenordner und Logdatei | `AppFolders`, `Diagnostics` |

Ausserhalb der App liegen `Publish.ps1` (Pakete) und `build/AppImageBuilder`, das AppImages ohne Linux-Werkzeuge schreibt.

## 5. Laufzeitsicht

### 5.1 Start und Einzelinstanz

1. Nach einem Update wartet die neue Version mit `--wait-for`, bis die alte beendet ist. Danach löscht sie Reste des Updates.
2. Eine benannte Mutex lässt pro Benutzer ein Exemplar zu. Unter Linux und macOS gilt sie über Sitzungen hinweg. Unter Windows bittet ein zweiter Start das laufende Exemplar, eine Nachricht zu zeigen.
3. `LegacyMigration` übernimmt einmalig Daten und Autostart von «Clippy».
4. `App` lädt die Einstellungen, bringt bei eingeschaltetem Autostart die lokale Kopie auf den neuen Stand und startet die Timer.

### 5.2 Eine Nachricht erscheint

```mermaid
flowchart TB
    tick["Intervall abgelaufen"] --> paused{"Pause?"}
    paused -- "ja" --> nothing["Nichts zeigen"]
    paused -- "nein" --> pick["Anlass des Tages,<br/>sonst nächste aus dem Stapel"]
    pick --> busy{"Nicht stören<br/>oder offene Frage?"}
    busy -- "ja" --> wait["Vormerken, alle 30 Sekunden<br/>neu prüfen"]
    wait --> busy
    busy -- "nein" --> show["Sprechblase zeigen"]
    manual(["Klick auf Tray oder Figur"]) --> show
```

Begrüssung und Update-Hinweis nehmen denselben Weg über `ShowAutomatically`. Es wartet höchstens eine Nachricht, eine neue ersetzt die vorgemerkte. Ein Klick umgeht Pause und «Nicht stören». Die Pausen-Erinnerung hat einen eigenen Takt in `BreakCoach`.

### 5.3 Frag Chlämmerli

```mermaid
sequenceDiagram
    autonumber
    participant U as Benutzer
    participant A as App
    participant K as AiAssistant
    participant B as IChatBackend
    U->>A: «Frag Chlämmerli …»
    alt Eingebautes Modell fehlt
        A->>U: Kopieren oder Herunterladen anbieten
        U->>A: bestätigen
        A->>K: InstallAsync
    end
    U->>A: Frage
    A->>K: AskAsync
    K->>B: Backend laden oder verbinden
    K->>B: Systemanweisung und Gespräch
    loop Stück für Stück
        B-->>K: Text
        K-->>A: gefilterter Text
        A-->>U: Sprechblase
    end
```

- `AiAssistant` lässt mit einer Sperre nur einen Vorgang gleichzeitig zu und hält die letzten drei Fragen und Antworten im Arbeitsspeicher.
- Nach zehn Minuten ohne Frage gibt es das Modell frei. Schliesst der Benutzer die Blase, bricht die Antwort ab.
- Ist ein eigener Server gewählt, wechselt Chlämmerli bei Fehlern nie still zum eingebauten Modell.

Protokoll, Grenzwerte und Messungen stehen unter [Chlämmerli AI](ai.md).

### 5.4 Updates

1. `GitHubUpdate` sucht das neueste Release, ohne Vorabversionen.
2. Nach einem Klick auf **Jetzt aktualisieren** lädt es das Paket, prüft es gegen `SHA256SUMS.txt` und ersetzt die eigene Programmdatei.
3. `Restart` startet die neue Version. Die alte Datei bleibt bis dahin als `.old` liegen.

Die Suche läuft eine Minute nach der Begrüssung und dann alle vier Stunden. Ein eingetragener Team-Ordner ändert daran nichts.

## 6. Auslieferung

```mermaid
flowchart LR
    push["Push, Pull Request"] --> ci["CI: Tests unter Windows,<br/>Linux und macOS"]
    push --> audit["Prüfung der NuGet-Pakete"]
    version["Neue Version auf main<br/>oder Tag"] --> build["Tests und Publish.ps1<br/>unter Windows und macOS"]
    build --> release["GitHub-Release<br/>mit SHA256SUMS.txt"]
```

Namen der Pakete und `SHA256SUMS.txt` gehören zur Schnittstelle mit `GitHubUpdate`. Zusätzlich baut `azure-pipelines.yml` die Pakete für Windows und Linux. Einzelheiten stehen unter [Build, Pakete und CI](deployment.md).

## 7. Querschnittliche Konzepte

### Sicherheit und Datenschutz

- Der API-Schlüssel für den eigenen Server liegt im Schlüsselbund des Systems. In `settings.json` steht nur eine Referenz, die an die Serveradresse gebunden ist. Ist der Schlüsselbund gesperrt, bleibt die bisherige Datei unverändert.
- Updates von GitHub und das Modell von Hugging Face behält Chlämmerli nur, wenn die SHA-256-Prüfsumme stimmt. Beim Modell ist sie im Code festgelegt. Sie gilt auch für das Standardmodell aus dem Team-Ordner.
- Aus dem Team-Ordner kommen nur Tipps und das Sprachmodell, keine Programme. Beide sind nicht signiert, wer dort schreiben darf, gehört deshalb zum Vertrauensbereich. Der Umfang steht in der [Sicherheitsrichtlinie](../SECURITY.md#umfang).
- `Presence` erfährt nur, ob Mikrofon oder Kamera in Gebrauch sind. Inhalte liest es nicht.

### Nebenläufigkeit

Die Oberfläche und alle Timer laufen im UI-Thread. Die Suche im Team-Ordner, Zugriffe aufs Netz und das Rechnen des Modells laufen im Hintergrund, weil ein Netzlaufwerk hängen kann. Ergebnisse gehen über `Dispatcher.UIThread` zurück.

### Fehler und Log

Erwartete Fehler landen in `chlaemmerli.log` und lassen die App weiterlaufen. Was der Benutzer selbst ausgelöst hat, erklärt Chlämmerli in der Sprechblase. `AiUnavailableException` trägt dafür einen fertigen, übersetzten Text. Ab 512 KB beginnt das Log neu.

### Sprachen

`Texts.L` und `Texts.F` übersetzen Texte aus dem Code, `UiTexts.Apply` die festen Texte aus dem XAML. Fehlt eine Übersetzung, erscheint der hochdeutsche Text. Ausgeblendete Nachrichten merkt sich Chlämmerli über den hochdeutschen Text, deshalb überstehen sie einen Sprachwechsel. Das Vorgehen steht unter [Neue Tipps, Witze und Sprüche](content.md#bärndütsch-seislerdütsch-und-englisch).

### Tests

Die Tests unter [`tests/Chlaemmerli.Tests`](../tests/Chlaemmerli.Tests) laufen mit xUnit v3. Fenster rendern sie headless und legen Bilder zur Sichtkontrolle ab. Für das Sprachmodell gibt es eine Attrappe, für den KI-Server einen nachgebauten Server. `MundartTests` liest den Quelltext der App und meldet fehlende und überflüssige Übersetzungen. Der Test mit echtem Modell läuft nur, wenn eines angegeben ist.

## 8. Gespeicherte Daten

| Ort unter Windows | Inhalt | Zuständig |
| --- | --- | --- |
| `%APPDATA%\Chlaemmerli\settings.json` | Einstellungen, Position, Pause, ausgeblendete Nachrichten | `SettingsStore` |
| `%APPDATA%\Chlaemmerli\chlaemmerli.log` | Hinweise und Fehler | `Diagnostics` |
| `%LOCALAPPDATA%\Chlaemmerli\ai\models` | Sprachmodell | `ModelStore` |
| `%LOCALAPPDATA%\Chlaemmerli\ai\llama-<Prüfsumme>` | Entpackte llama.cpp-Bibliotheken | `LlamaRuntime` |
| `%LOCALAPPDATA%\Programs\Chlaemmerli` | Lokale Kopie der App für den Autostart, mit `version.txt` | `LocalInstall` |
| Schlüsselbund | API-Schlüssel | `ServerKeys` |

Die Orte unter Linux und macOS stehen unter [Datenschutz](../PRIVACY.md#was-auf-deinem-rechner-liegt). Eine Datenbank gibt es nicht. Verlauf und Gespräche liegen nur im Arbeitsspeicher. `settings.json` hat keine Versionsnummer: Unbekannte Werte bildet `AppSettings.Normalized` auf gültige ab.

## 9. Risiken und technische Schulden

| Risiko | Auswirkung | Heute |
| --- | --- | --- |
| Pakete sind nicht signiert und unter macOS nicht notarisiert | Warnung beim ersten Start. Die Herkunft lässt sich nicht über eine Signatur prüfen | Prüfsummen im selben Release |
| Kleines Sprachmodell antwortet unzuverlässig | Falsche Ratschläge | Hinweis beim Öffnen, Kennzeichnung als [Prototyp](ai.md#erste-messungen) |
| «Nicht stören» und Pausen-Erkennung gibt es nur unter Windows | Unter Linux und macOS erscheinen Nachrichten auch in Präsentationen | Von Hand pausieren |
| Wenig Erfahrung auf echten Linux-Desktops und mit echten KI-Servern | Fehler in Darstellung oder Protokoll bleiben unentdeckt | Tests unter Linux, nachgebauter Server, siehe [Offen](ai.md#offen) |
| `App.axaml.cs` bündelt Tray, Zeitpläne, Fragen und Updates | Änderungen am Ablauf lassen sich schwer einzeln testen | Logik ohne Oberfläche liegt in eigenen Klassen |
| Übernahme der Daten von «Clippy» | Zusätzlicher Code beim Start | Kann weg, wenn niemand mehr [alte Daten](deployment.md#übergang-von-clippy) hat |

## 10. Wo finde ich was?

| Thema | Ort |
| --- | --- |
| Nachricht ergänzen | [content.md](content.md), `src/Chlaemmerli/Content/MessageCatalog.cs` |
| Einstellung ergänzen | `src/Chlaemmerli/Settings/AppSettings.cs`, `src/Chlaemmerli/Views/SettingsWindow.axaml` |
| Zeitplan und Reihenfolge | `src/Chlaemmerli/App.axaml.cs` |
| Anfrage an den KI-Server | `src/Chlaemmerli/Ai/ServerBackend.cs` |
| Modell und Prüfsumme | `src/Chlaemmerli/Ai/ModelSource.cs` |
| Farben | `src/Chlaemmerli/App.axaml` |
| Pakete | `Publish.ps1`, `build/` |
| CI und Release | [`.github/workflows`](../.github/workflows) |
