# Chlämmerli

Eine Büroklammer für den Desktop, die dir in regelmässigen Abständen Tipps rund um Software-Entwicklung gibt – zu Git, Tests, Clean Code, .NET, Debugging und Zusammenarbeit. Dazwischen erzählt sie Witze und Sprüche. Die App läuft im Hintergrund mit einem Symbol im Tray, unter Windows, Linux und macOS. Gebaut mit Avalonia und .NET 11.

<p>
  <img src="docs/images/tipp.png" alt="Chlämmerli zeigt eine Merge-Weisheit in der Sprechblase" width="278">
  <img src="docs/images/frag-chlaemmerli.png" alt="Frag Chlämmerli beantwortet die Frage, was ein Merge-Konflikt ist" width="278">
</p>

Bis Version 0.10 hiess die App «Clippy». Beim ersten Start übernimmt Chlämmerli Einstellungen, Log, Sprachmodell und Autostart der alten Version (siehe [LegacyMigration.cs](src/Chlaemmerli/LegacyMigration.cs)).

## Herunterladen

Die neueste Version liegt unter [Releases](https://github.com/m411s/Chlaemmerli/releases/latest):

| System | Datei | So geht's |
| --- | --- | --- |
| Windows 10/11 (x64) | `Chlaemmerli-<Version>-win-x64.exe` | an einen festen Ort legen und starten |
| Linux (x86_64) | `Chlaemmerli-<Version>-x86_64.AppImage` | ausführbar machen (`chmod +x`) und starten |
| Linux (x86_64), ohne AppImage | `Chlaemmerli-<Version>-linux-x64.tar.gz` | entpacken und `./Chlaemmerli` starten |
| macOS, Apple Silicon (M1 und neuer) | `Chlaemmerli-<Version>-osx-arm64.zip` | entpacken, `Chlaemmerli.app` in den Ordner «Programme» ziehen und starten |
| macOS, Intel | `Chlaemmerli-<Version>-osx-x64.zip` | ebenso |

Die Pakete sind nicht signiert. Unter Windows fragt SmartScreen beim ersten Start nach: **Weitere Informationen** → **Trotzdem ausführen**. Unter macOS sind sie nicht notarisiert, und macOS meldet beim ersten Start, die App lasse sich nicht überprüfen. Dann unter **Systemeinstellungen** → **Datenschutz & Sicherheit** auf **Dennoch öffnen** klicken, oder im Terminal:

```bash
xattr -dr com.apple.quarantine /Applications/Chlaemmerli.app
```

Zieh die App unter macOS zuerst in «Programme»: Startet sie direkt aus «Downloads», führt macOS sie aus einer schreibgeschützten Kopie aus, und Updates klappen nicht. Chlämmerli erscheint dort nur in der Menüleiste, nicht im Dock. Was unter Linux sonst noch fehlen kann, steht unter [Installation](docs/deployment.md#installation). Prüfsummen stehen in `SHA256SUMS.txt`.

## Bedienung

- **Tray-Symbol anklicken** zeigt sofort eine Nachricht, darunter den Link **Frag Chlämmerli …**. Das Kontextmenü bietet **Tipp anzeigen**, **Witz erzählen**, **Weisheit des Tages**, **Frag Chlämmerli …**, **Letzte Nachrichten** (die letzten zehn), **Pause**, **Nach Updates suchen**, **Einstellungen …** und **Beenden**.
- **Kopieren** unter einem Tipp, Witz oder Spruch legt Titel und Text in die Zwischenablage, in der eingestellten Sprache. So lässt er sich per Teams oder Mail weiterschicken. Meldungen von Chlämmerli selbst (Updates, Fehler, Pausen-Erinnerungen) haben den Link nicht.
- **Diese Nachricht nicht mehr zeigen** unter den Knöpfen blendet einen Tipp, Witz oder Spruch für immer aus. In den Einstellungen holt **Ausgeblendete wieder zeigen** alle zurück.
- **Büroklammer anklicken** zeigt die nächste Nachricht oder schliesst die offene Blase. **Ziehen** verschiebt sie. Die App merkt sich die Position. Unter Windows beginnt Chlämmerli unten rechts, unter Linux oben rechts, wo GNOME und KDE die Tray-Symbole zeigen, unter macOS oben rechts bei der Menüleiste. Steht Chlämmerli in der oberen Bildschirmhälfte, öffnet sich die Blase nach unten.
- **Rechtsklick auf die Büroklammer** öffnet ein Menü mit **Tipp anzeigen**, **Animieren!**, **In den Tray verstecken**, **Einstellungen …** und **Beenden**.
- **OK** oder Esc schliesst die Blase. Danach zieht sich die Büroklammer in den Tray zurück, ausser **Büroklammer auch ohne Nachricht auf dem Desktop zeigen** ist eingeschaltet.
- Ein zweiter Start der App öffnet kein zweites Exemplar. Unter Windows zeigt die laufende Büroklammer dann eine Nachricht.

## Einstellungen

| Einstellung | Vorgabe |
| --- | --- |
| Sprache: Hochdeutsch, Bärndütsch, Seislerdütsch oder English | Hochdeutsch auf einem deutschsprachigen System, sonst English |
| Beim Anmelden automatisch starten | aus |
| Beim Start begrüssen | ein |
| Büroklammer auch ohne Nachricht auf dem Desktop zeigen | aus |
| Verkleiden an Weihnachten, Ostern, Halloween … | ein |
| Nicht stören bei Präsentation, Vollbild und Anrufen | ein |
| Chlämmerli anzeigen: alle 5, 10 oder 15 Minuten, jede Stunde, alle 4 Stunden oder nur bei Klick auf Icon | jede Stunde |
| Blase schliesst nach … Sekunden (0 = nie) | 60 |
| Tipps / Witze / Sprüche | alle ein |
| Passend zur Tageszeit und Pausen-Erinnerungen | ein |
| Team-Ordner | der Ordner, auf den `Deploy.ps1` veröffentlicht hat (Linux und eigene Builds: leer) |
| Auf neue Versionen hinweisen | ein |
| «Frag Chlämmerli» einschalten | ein |
| Eingebautes Sprachmodell oder eigener Server (Adresse, Modell, API-Schlüssel) | eingebautes Sprachmodell |

Die Einstellungen liegen in `settings.json` im Anwendungsdatenordner (`%APPDATA%\Chlaemmerli` unter Windows, `~/.config/Chlaemmerli` unter Linux und macOS). Fehler landen in `chlaemmerli.log` daneben.

### Sprache

Chlämmerli spricht Hochdeutsch, Bärndütsch, Seislerdütsch oder Englisch. Die Sprache gilt für Nachrichten, Menüs, Knöpfe und das Einstellungsfenster und wechselt sofort nach **Speichern**, auch in einer offenen Blase. Team-Tipps aus `tips.json` erscheinen so, wie sie geschrieben sind. Auf Englisch antwortet auch «Frag Chlämmerli» englisch. Seislerdütsch ist ein Entwurf und wartet auf Korrekturen von Muttersprachlern. Wie man Übersetzungen ergänzt, steht in [Neue Tipps, Witze und Sprüche](docs/content.md#bärndütsch-seislerdütsch-und-englisch).

### Autostart

Beim Einschalten kopiert sich Chlämmerli nach `%LOCALAPPDATA%\Programs\Chlaemmerli` (Linux: `~/.local/share/Programs/Chlaemmerli`, macOS: `~/Library/Application Support/Programs/Chlaemmerli`) und trägt diese lokale Kopie ein. So startet Chlämmerli bei der Anmeldung auch dann, wenn `S:` noch nicht verbunden ist oder ein alter Versionsordner gelöscht wurde. Startest du später eine neuere Version, etwa über `latest\Chlaemmerli.lnk`, ersetzt sie die lokale Kopie. Ausschalten entfernt Eintrag und Kopie.

- **Windows**: Wert `Chlaemmerli` unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
- **Linux**: `~/.config/autostart/chlaemmerli.desktop` (XDG, z. B. GNOME und KDE). Aus einem AppImage heraus kopiert Chlämmerli die AppImage-Datei selbst.
- **macOS**: `~/Library/LaunchAgents/ch.chlaemmerli.app.plist`. Kopiert wird die Programmdatei aus `Chlaemmerli.app/Contents/MacOS`.

Unter `dotnet run` ist der Autostart gesperrt, weil sich dort keine Einzeldatei kopieren lässt.

### Nicht stören

Chlämmerli hält automatische Nachrichten (Intervall und Begrüssung) zurück, solange Windows meldet, dass gerade präsentiert wird, eine Vollbild-Anwendung läuft oder der Bildschirm gesperrt ist, und solange eine App Mikrofon oder Kamera benutzt, etwa in einem Teams-Call. Die Nachricht erscheint, sobald das vorbei ist (Prüfung alle 30 Sekunden). Eine stehende Büroklammer verschwindet in dieser Zeit. Ein Klick auf das Tray-Symbol zeigt trotzdem sofort etwas. Den Windows-11-Modus «Nicht stören» erkennt Chlämmerli nicht. Unter Linux gibt es diese Erkennung nicht.

### Hell und dunkel

Einstellungen und Sprechblase folgen dem hellen oder dunklen Modus des Betriebssystems, auch wenn er wechselt. Hell ist die Blase klassisch gelb, dunkel neutral grau wie das Einstellungsfenster, die Büroklammer bleibt gleich. Als Akzentfarbe gilt überall das Violett aus dem Chlämmerli-AI-Logo, statt Orange unter Ubuntu oder Blau unter Windows: für Häkchen, den Knopf **Speichern**, das Darüberfahren und **Frag Chlämmerli …**. Dessen Symbol ist eine schlichte Büroklammer in dieser Farbe, im dunklen Modus heller. Das ganze Logo steht nur in der Frage-Blase und in den Einstellungen. Die Farben stehen als Theme-Ressourcen in [App.axaml](src/Chlaemmerli/App.axaml). Das Tray-Symbol ist eine schlichte Büroklammer in einer Farbe, für jede Grösse scharf gezeichnet ([TrayIconArt.cs](src/Chlaemmerli/Views/TrayIconArt.cs)): hell auf dunkler Leiste, dunkel auf heller. Unter Windows zählt dafür der Modus der Taskleiste («Standard-Windows-Modus»), der vom App-Modus abweichen kann. Unter GNOME ist die obere Leiste immer dunkel, das Symbol also immer hell. Unter KDE und anderen Desktops folgt es dem Modus des Systems.

### Verkleidung

Je nach Jahreszeit zieht sich die Büroklammer etwas an:

| Zeitraum | Verkleidung |
| --- | --- |
| 1.–30. Dezember | rote Zipfelmütze und blinkende Lichterkette um den Kopf |
| 31. Dezember – 2. Januar | Partyhut und Konfetti |
| Palmsonntag bis Ostermontag | Hasenohren |
| 25.–31. Oktober | Hexenhut und Kürbis |

Die Zeiträume stehen in [Seasons.cs](src/Chlaemmerli/Content/Seasons.cs), die Zeichnungen in [AssistantWindow.axaml](src/Chlaemmerli/Views/AssistantWindow.axaml).

### Pause

**Pause** im Tray-Menü bietet **1 Stunde**, **Bis morgen früh** (7 Uhr) und **Bis auf Weiteres**. Die Pause bleibt über einen Neustart erhalten. Der Tooltip des Tray-Symbols zeigt, bis wann. **Fortsetzen** beendet sie vorzeitig. Ein Klick auf das Symbol zeigt auch während der Pause eine Nachricht.

### Passend zur Situation

Mit **Passend zur Tageszeit und Pausen-Erinnerungen** kommt beim Intervall zuerst eine Nachricht zum Anlass, falls einer passt: Montagmorgen, Morgen, Mittag, Freitagnachmittag, Feierabend und Wochenende, jeder höchstens einmal am Tag. Auch die Begrüssung richtet sich nach der Tageszeit.

### Pausen-Erinnerung

Nach zwei Stunden ohne Pause streckt sich die Büroklammer und erinnert mit einem Augenzwinkern daran, aufzustehen. Als Pause zählen zehn Minuten ohne Maus und Tastatur. Die Erinnerung hat ihren eigenen Takt, unabhängig vom Intervall der Tipps. Sie kommt nicht bei **Nur bei Klick auf Icon**, während einer Pause von Chlämmerli, bei «Nicht stören» und solange eine Blase offen ist.

- **Bin schon weg** schliesst die Blase. Wird 15 Minuten später immer noch gearbeitet, ertappt Chlämmerli dich einmal.
- **Noch 15 Minuten** verschiebt die Erinnerung. Mit jedem Verschieben wird Chlämmerli etwas hartnäckiger.
- Eine echte Pause beendet das Nachfassen. Die nächste Erinnerung kommt frühestens zwei Stunden nach der letzten.

Die Texte stehen in [BreakCoach.cs](src/Chlaemmerli/Content/BreakCoach.cs). Die Pausen-Erkennung gibt es nur unter Windows.

### Team-Tipps und Updates

Im **Team-Ordner** liest Chlämmerli alle fünf Minuten die Datei `tips.json` mit Tipps, Witzen und Sprüchen des Teams. Sie erscheinen gemischt mit den eingebauten und tragen den Hinweis «Aus dem Team». Wie die Datei aussieht, steht in [Neue Tipps, Witze und Sprüche](docs/content.md).

Im selben Ordner schaut Chlämmerli eine Minute nach dem Start und danach alle vier Stunden nach einem neueren Versionsordner, wie ihn `Deploy.ps1` anlegt. Gibt es einen, bietet die Blase **Jetzt aktualisieren** an. Chlämmerli beendet sich dann und startet die neue Version. Mit eingeschaltetem Autostart ersetzt sie dabei die lokale Kopie. Jede Version bietet Chlämmerli nur einmal von selbst an, **Nach Updates suchen** im Tray-Menü fragt jederzeit nach.

Ist der Team-Ordner nicht erreichbar, läuft Chlämmerli ohne Team-Tipps und ohne Update-Hinweis.

Ist kein Team-Ordner eingetragen, etwa bei den Paketen aus den [GitHub-Releases](https://github.com/m411s/Chlaemmerli/releases), fragt Chlämmerli zu denselben Zeiten GitHub nach dem neuesten Release (`api.github.com`, Vorabversionen zählen nicht). Gibt es ein neueres, bietet die Blase **Jetzt aktualisieren** an. Chlämmerli lädt dann das Paket für sein System (Windows-EXE, AppImage, unter Linux sonst die Programmdatei aus dem tar-Archiv, unter macOS die Programmdatei aus `Chlaemmerli.app` in der ZIP), prüft es gegen `SHA256SUMS.txt` aus demselben Release und ersetzt die eigene Programmdatei an Ort und Stelle. Die alte bleibt bis zum nächsten Start als `.old` daneben. Klappt etwas nicht, bleibt alles, wie es war, und die Blase verlinkt die Download-Seite. Ohne Schreibrecht im Ordner der Programmdatei geht es nur von Hand. **Auf neue Versionen hinweisen** schaltet auch diese Abfrage aus.

### Chlämmerli AI (Prototyp)

**Frag Chlämmerli …** im Tray-Menü, im Kontextmenü der Büroklammer oder als Link unter einer Nachricht, die du selbst geöffnet hast, öffnet eine Blase mit Eingabefeld. Die Antwort kommt von einem kleinen Sprachmodell (Qwen2.5 1.5B), das nur auf dem eigenen Rechner läuft. Beim ersten Mal fragt Chlämmerli, ob es das Modell (ca. 1 GB) aus `ai\` im Team-Ordner kopieren darf. Liegt dort keins, etwa unter Linux ohne Freigabe, bietet es an, dasselbe Modell von Hugging Face herunterzuladen. Die Antworten kommen nach wenigen Sekunden und sind oft brauchbar, aber nicht verlässlich.

Statt des eingebauten Modells kann Chlämmerli einen eigenen OpenAI-kompatiblen Server fragen, etwa LM Studio, ollama oder llama.cpp (**Einstellungen → Eigener Server**). Dann lädt es kein Modell herunter, und die Fragen gehen an diesen Server. Details, Messungen und Modellwechsel stehen in [Chlämmerli AI](docs/ai.md).

## Lokal entwickeln

Die Befehle laufen aus der Projektwurzel. `global.json` wählt das .NET-11-SDK.

```powershell
dotnet run --project .\src\Chlaemmerli\Chlaemmerli.csproj
dotnet test .\tests\Chlaemmerli.Tests\Chlaemmerli.Tests.csproj
.\Publish.ps1 -OutputDirectory .\dist -ExecutableOnly
pwsh .\Deploy.ps1
```

Fertige Pakete für alle gibt es unter [Releases](https://github.com/m411s/Chlaemmerli/releases). Sie entstehen mit GitHub Actions, siehe [Build, Pakete und CI](docs/deployment.md#github-actions).

`Deploy.ps1` veröffentlicht in den Team-Ordner aus `-Destination` oder der Umgebungsvariable `CHLAEMMERLI_TEAM_DIRECTORY` und schreibt ihn als Vorgabe für den Team-Ordner in die App. Gestartet wird über `latest\Chlaemmerli.lnk`.

Die Tests rendern die Fenster headless. Die Bilder liegen danach zur Sichtkontrolle unter `tests\Chlaemmerli.Tests\bin\Debug\net11.0\screenshots`.

## Dokumentation

- [Build, Pakete und CI](docs/deployment.md)
- [Neue Tipps, Witze und Sprüche](docs/content.md)
- [Chlämmerli AI (Prototyp)](docs/ai.md)
- [Anleitung auf der Freigabe](docs/share-README.md) (kopiert `Deploy.ps1` als `README.md` in den Team-Ordner)

## Lizenz

[MIT](LICENSE). Die AppImage-Laufzeit in `build/appimage` steht ebenfalls unter MIT, siehe [LICENSE-type2-runtime.txt](build/appimage/LICENSE-type2-runtime.txt).
