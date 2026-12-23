# Chlämmerli

Eine Büroklammer für den Desktop, die dir in regelmässigen Abständen Tipps rund um Software-Entwicklung gibt – zu Git, Tests, Clean Code, .NET, Debugging und Zusammenarbeit. Dazwischen erzählt sie Witze und Sprüche. Die App läuft im Hintergrund mit einem Symbol im Tray, unter Windows, Linux und macOS. Gebaut mit Avalonia und .NET 11.

<p>
  <img src="docs/images/tipp.png" alt="Chlämmerli zeigt eine Merge-Weisheit in der Sprechblase" width="278">
  <img src="docs/images/frag-chlaemmerli.png" alt="Frag Chlämmerli beantwortet die Frage, was ein Merge-Konflikt ist" width="278">
</p>

Bis Version 0.10 hiess die App «Clippy». Beim ersten Start übernimmt Chlämmerli Einstellungen, Log, Sprachmodell und Autostart der alten Version (siehe [LegacyMigration.cs](src/Chlaemmerli/LegacyMigration.cs)).

## Status

In Entwicklung, vor Version 1.0. «Frag Chlämmerli» ist ein Prototyp, und die Pakete sind nicht signiert. Was sich geändert hat, steht im [Changelog](CHANGELOG.md).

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

## Benutzung

Nach dem Start grüsst Chlämmerli und zieht sich in den Tray zurück. Ein Klick auf das Tray-Symbol zeigt sofort eine Nachricht, ein Rechtsklick öffnet das Menü mit **Frag Chlämmerli …**, **Pause** und **Einstellungen …**. Alles Weitere steht unter [Benutzung](docs/usage.md).

### Team-Tipps und Updates

Chlämmerli zeigt auf Wunsch eigene Tipps aus einem gemeinsamen **Team-Ordner** und findet dort neue Versionen. Ohne Team-Ordner sucht es neue Versionen in den GitHub-Releases. Einzelheiten stehen unter [Team-Tipps und Updates](docs/usage.md#team-tipps-und-updates).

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

| Dokument | Inhalt |
| --- | --- |
| [Benutzung](docs/usage.md) | Bedienung, Einstellungen, Team-Ordner und Updates |
| [Architektur](docs/architecture.md) | Aufbau, Abläufe, gespeicherte Daten und Risiken |
| [Chlämmerli AI (Prototyp)](docs/ai.md) | Sprachmodell, eigener Server und Messungen |
| [Neue Tipps, Witze und Sprüche](docs/content.md) | Nachrichten und Übersetzungen ergänzen |
| [Build, Pakete und CI](docs/deployment.md) | Pakete bauen, installieren und veröffentlichen |
| [Anleitung auf der Freigabe](docs/share-README.md) | kopiert `Deploy.ps1` als `README.md` in den Team-Ordner |
| [Changelog](CHANGELOG.md) | Änderungen pro Version |
| [Datenschutz](PRIVACY.md) | Was gespeichert und gesendet wird |
| [Sicherheitsrichtlinie](SECURITY.md) | Sicherheitslücken melden |

## Sicherheit und Datenschutz

Sicherheitslücken bitte vertraulich melden, wie in der [Sicherheitsrichtlinie](SECURITY.md) beschrieben. Eine vollständige Sicherheitsanalyse gibt es noch nicht.

Ab Version 0.15.0 liegt der API-Schlüssel für einen eigenen KI-Server im Schlüsselbund des Systems. Bis und mit Version 0.14.0 steht er unverschlüsselt in `settings.json`. Mehr dazu steht unter [Datenschutz](PRIVACY.md).

## Lizenz

[MIT](LICENSE). Die AppImage-Laufzeit in `build/appimage` steht ebenfalls unter MIT, siehe [LICENSE-type2-runtime.txt](build/appimage/LICENSE-type2-runtime.txt).
