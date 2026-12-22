# Datenschutz

*Letzte Änderung: 2026-12-22*

Chlämmerli ist eine quelloffene Desktop-App und hat keine eigenen Server.

## Kurz gesagt

- **Chlämmerli sammelt nichts.** Es gibt keine Telemetrie, keine Statistik, keine Absturzberichte und keine Konten.
- **Fragen an das eingebaute Sprachmodell bleiben auf deinem Rechner.** Nur wenn du einen eigenen Server einträgst, gehen sie an diesen Server.
- **Von sich aus fragt Chlämmerli nur nach neuen Versionen**, im Team-Ordner oder bei GitHub. Das lässt sich ausschalten.

## Verbindungen

| Ziel | Wann | Was gesendet wird |
| --- | --- | --- |
| `api.github.com` und `github.com` | Ohne Team-Ordner: eine Minute nach dem Start, danach alle vier Stunden und bei **Nach Updates suchen**. Beim Aktualisieren auch der Download. **Auf neue Versionen hinweisen** schaltet die automatische Abfrage aus. | Eine normale Webanfrage mit der Version von Chlämmerli. GitHub sieht deine IP-Adresse, siehe [Datenschutzerklärung von GitHub](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement). |
| `huggingface.co` | Nur nach deiner Bestätigung, wenn im Team-Ordner kein Sprachmodell liegt | Eine normale Webanfrage mit der Version von Chlämmerli. Hugging Face sieht deine IP-Adresse. |
| Dein eigener KI-Server | Nur wenn du ihn einträgst: bei jeder Frage und bei **Verbindung testen** | Deine Frage mit dem bisherigen Gespräch (zusammen höchstens drei Fragen), die Anweisung an das Modell und der API-Schlüssel, falls eingetragen. Bei einer Adresse mit `http://` ist die Verbindung nicht verschlüsselt. |
| Team-Ordner | Alle fünf Minuten für `tips.json`, alle vier Stunden für neue Versionen, beim Kopieren des Sprachmodells | Nichts. Chlämmerli liest dort nur. |

## Was auf deinem Rechner liegt

| Ort | Inhalt |
| --- | --- |
| `settings.json` | Deine Einstellungen, die Position der Büroklammer, ausgeblendete Nachrichten, Team-Ordner, Adresse und Modell des KI-Servers |
| `chlaemmerli.log` | Fehler und Hinweise mit Uhrzeit, darunter Dateipfade, Antworten des KI-Servers bei Fehlern und der Grund, warum Chlämmerli gerade nicht stört (etwa «Kamera in Gebrauch»). Über 512 KB beginnt die Datei neu. |
| Unterordner `ai` | Das Sprachmodell und seine Laufzeit |
| `Programs/Chlaemmerli` | Kopie der App, wenn der Autostart eingeschaltet ist |

`settings.json` und das Log liegen in `%APPDATA%\Chlaemmerli` (Linux: `~/.config/Chlaemmerli`), das Sprachmodell in `%LOCALAPPDATA%\Chlaemmerli` (Linux: `~/.local/share/Chlaemmerli`). Unter macOS liegt beides in `~/Library/Application Support/Chlaemmerli`.

Fragen und Antworten speichert Chlämmerli nicht in einer eigenen Datei.

### API-Schlüssel

- **Bis und mit Version 0.14.0:** unverschlüsselt in `settings.json`. Jedes Programm unter deinem Benutzer kann ihn lesen.
- **Noch nicht veröffentlicht:** im Schlüsselbund des Systems. In `settings.json` steht nur ein Verweis.

## Nicht stören und Pausen

Unter Windows fragt Chlämmerli das System, ob gerade eine Präsentation oder Vollbild-Anwendung läuft, ob Mikrofon oder Kamera benutzt werden und wann zuletzt Maus oder Tastatur bewegt wurden. Es erfährt nur diesen Zustand. Bild, Ton und Eingaben liest es nicht.

## Daten entfernen

1. Liegt ein API-Schlüssel im Schlüsselbund, leere das Feld in den Einstellungen und speichere.
2. Schalte den Autostart aus und beende Chlämmerli.
3. Lösche die oben genannten Ordner. Die Kopie der App bleibt nach dem Ausschalten liegen, wenn Chlämmerli gerade daraus läuft.

## Fragen

Eröffne ein Issue unter <https://github.com/m411s/Chlaemmerli/issues>. Für Sicherheitslücken gilt die [Sicherheitsrichtlinie](SECURITY.md).
