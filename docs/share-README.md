# Chlämmerli

Eine Büroklammer für den Desktop. Sie gibt dir ab und zu Tipps rund um Software-Entwicklung (Git, TFVC, Tests, Clean Code, .NET, Debugging) und erzählt dazwischen Witze und Sprüche. Chlämmerli läuft im Hintergrund mit einem Symbol im Tray, unter Windows und Linux. Mit **Frag Chlämmerli …** beantwortet ein kleines Sprachmodell kurze Fragen, nur auf deinem Rechner (Prototyp).

Bis Version 0.10 hiess die App «Clippy». Die neue Version übernimmt Einstellungen, Sprachmodell und Autostart der alten. Dafür einmal Clippy über das Tray-Symbol beenden und Chlämmerli über `latest\Chlaemmerli.lnk` starten.

## Starten unter Windows

1. `latest\Chlaemmerli.lnk` doppelklicken. Chlämmerli grüsst und zieht sich danach in den Tray zurück.
2. Rechtsklick auf das Tray-Symbol → **Einstellungen …** → **Beim Anmelden automatisch starten** einschalten.

Mit dem Autostart kopiert sich Chlämmerli nach `%LOCALAPPDATA%\Programs\Chlaemmerli` und startet bei der Anmeldung von dort. So läuft es auch, wenn `S:` noch nicht verbunden ist. Ausschalten entfernt Eintrag und Kopie wieder.

## Starten unter Linux

`Chlaemmerli-x86_64.AppImage` aus dem neuesten Versionsordner an einen festen Ort kopieren, ausführbar machen und starten:

```bash
chmod +x Chlaemmerli-x86_64.AppImage
./Chlaemmerli-x86_64.AppImage
```

Auf schlanken Systemen fehlen manchmal Bibliotheken. Unter Ubuntu 24.04 holt sie dieser Befehl:

```bash
sudo apt install libice6 libsm6 libgomp1 libfuse2t64
```

Chlämmerli steht unter Linux oben rechts, wo GNOME und KDE die Tray-Symbole zeigen. Ziehen verschiebt es. Für Team-Tipps und Update-Hinweise in den Einstellungen den **Team-Ordner** auf diesen Ordner setzen (dort, wo die Freigabe eingehängt ist). Unter Linux ist er anfangs leer. «Frag Chlämmerli» lädt das Sprachmodell dann nach deiner Bestätigung aus dem Internet (ca. 1 GB, von Hugging Face).

## Bedienung in Kürze

- **Tray-Symbol anklicken** zeigt sofort eine Nachricht. Rechtsklick öffnet das Menü mit **Tipp anzeigen**, **Witz erzählen**, **Frag Chlämmerli …**, **Pause**, **Einstellungen …** und **Beenden**.
- **Büroklammer anklicken** zeigt die nächste Nachricht, **Ziehen** verschiebt sie.
- **Kopieren** unter einer Nachricht legt sie in die Zwischenablage, zum Weiterschicken.
- **Frag Chlämmerli …** nutzt das eingebaute Sprachmodell oder einen eigenen Server wie LM Studio oder ollama (Einstellungen → **Eigener Server**).
- **Nicht mehr zeigen** unter einer Nachricht blendet sie für immer aus.
- Während Präsentationen, Vollbild und Teams-Calls hält Chlämmerli automatische Nachrichten zurück (nur Windows).
- Nach zwei Stunden ohne Pause erinnert Chlämmerli ans Aufstehen, mit **Bin schon weg** oder **Noch 15 Minuten** (nur Windows).
- In den Einstellungen unter **Sprache** spricht Chlämmerli auch Bärndütsch, Seislerdütsch (Entwurf, Korrekturen willkommen) oder Englisch. Under **Language**, you can switch Chlämmerli to English.
- Chlämmerli folgt dem hellen oder dunklen Modus des Systems, unter Windows und Linux, überall mit demselben Violett als Akzentfarbe.

## Updates

Chlämmerli schaut alle vier Stunden in diesem Ordner nach einer neueren Version und bietet dann **Jetzt aktualisieren** an. **Nach Updates suchen** im Tray-Menü fragt sofort nach. Von Hand genügt es, Chlämmerli über das Tray-Menü zu beenden und `latest\Chlaemmerli.lnk` zu starten.

## Was hier liegt

| Eintrag | Inhalt |
| --- | --- |
| `latest\Chlaemmerli.lnk` | Verknüpfung auf die neueste Windows-Version |
| `<Version>\` | `Chlaemmerli.exe` (Windows), `Chlaemmerli-x86_64.AppImage` und `Chlaemmerli-linux-x64.tar.gz` (Linux), der Quellcode als ZIP, `SHA256SUMS.txt` und die signierte Liste `UPDATE.txt` mit `UPDATE.sig` |
| `tips.json` | Tipps, Witze und Sprüche des Teams, siehe unten |
| `ai\` | Sprachmodell für «Frag Chlämmerli» (ca. 1 GB, Infos in `ai\README.txt`). Chlämmerli kopiert es erst nach deiner Bestätigung. Ohne Zugriff auf diesen Ordner lädt es dasselbe Modell von Hugging Face herunter. |

Alte Versionsordner lassen sich gefahrlos löschen. Chlämmerli läuft aus der lokalen Kopie (mit Autostart) oder aus dem Ordner, über den es gestartet wurde. Diesen nicht löschen, solange Chlämmerli daraus läuft.

## Eigene Tipps beitragen

`tips.json` darf jeder ergänzen. Chlämmerli liest die Datei alle fünf Minuten neu. Die Nachrichten erscheinen mit dem Hinweis «Aus dem Team».

```json
{ "kind": "Tip", "title": "Kleine Changesets", "text": "Lieber mehrere kleine Changesets als ein grosses." }
```

- `kind` ist `Tip`, `Joke` oder `Saying`.
- Der Titel hat höchstens 40 Zeichen, der Text höchstens 220. Schweizer Schreibweise, also ss statt ß.
- Kommentare mit `//` und ein Komma nach dem letzten Eintrag sind erlaubt.
- Ungültige Einträge überspringt Chlämmerli und nennt den Grund in `%APPDATA%\Chlaemmerli\chlaemmerli.log`.

## Fragen und Fehler

Einstellungen und Log liegen in `%APPDATA%\Chlaemmerli` (Linux: `~/.config/Chlaemmerli`). Den Quellcode mit der Entwickler-Doku (`docs\`) enthält `Chlaemmerli-source-<Version>.zip` im Versionsordner.
