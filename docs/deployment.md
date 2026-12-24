# Build, Pakete und CI

Führe die Befehle in der Projektwurzel mit dem .NET-11-SDK aus. Windows x64 und Linux x64 baut Windows, macOS (Apple Silicon und Intel) nur ein Mac, weil nur er die Programmdatei signieren kann. Ohne Signatur startet sie auf Apple Silicon nicht. Für die Linux-Pakete braucht es PowerShell 7 (`pwsh`), weil nur dort tar-Archive mit Ausführungsrechten geschrieben werden können. Das AppImage baut [build/AppImageBuilder](../build/AppImageBuilder/Program.cs) mit .NET, ohne Linux-Werkzeuge (Details in [build/appimage/README.md](../build/appimage/README.md)).

```powershell
.\Publish.ps1 -OutputDirectory .\dist -ExecutableOnly
```

```powershell
pwsh .\Publish.ps1 -OutputDirectory .\dist -Runtime all
```

```bash
pwsh ./Publish.ps1 -OutputDirectory ./dist -Runtime macos
```

`-Runtime` nimmt `win-x64`, `linux-x64`, `osx-arm64`, `osx-x64`, `all` (Windows und Linux) oder `macos` (beide macOS-Pakete), mehrere mit Komma. Vorgabe ist `win-x64`. Jedes Paket enthält eine eigenständige Einzeldatei mit eingebetteter .NET-Runtime:

| Plattform | Paket | Inhalt |
| --- | --- | --- |
| Windows x64 | `Chlaemmerli-win-x64.zip` | `Chlaemmerli.exe` (mit `-ExecutableOnly` direkt die EXE) |
| Linux x64 | `Chlaemmerli-x86_64.AppImage` | AppImage mit Icon und Desktop-Eintrag, läuft ohne Installation |
| Linux x64 | `Chlaemmerli-linux-x64.tar.gz` | ausführbare Datei `Chlaemmerli` |
| macOS Apple Silicon | `Chlaemmerli-osx-arm64.zip` | `Chlaemmerli.app` mit Symbol, ad-hoc signiert, nicht notarisiert |
| macOS Intel | `Chlaemmerli-osx-x64.zip` | ebenso |

## Installation

**Windows**: `Chlaemmerli.exe` an einen festen Ort kopieren und starten. Autostart in den Einstellungen einschalten.

**Linux**: Am einfachsten `Chlaemmerli-x86_64.AppImage` ausführbar machen (`chmod +x Chlaemmerli-x86_64.AppImage`) und starten. Das AppImage braucht FUSE (Paket `libfuse2` bzw. `fuse`). Ohne FUSE startet es mit `APPIMAGE_EXTRACT_AND_RUN=1`. Alternativ das tar-Archiv entpacken und `Chlämmerli` z. B. nach `~/.local/bin` legen. Avalonia braucht die X11-Bibliotheken `libICE` und `libSM`, die auf Desktop-Systemen installiert sind. Auf schlanken Systemen wie WSL fehlen sie: `sudo apt install libice6 libsm6`. «Frag Chlämmerli» braucht zusätzlich OpenMP (`libgomp1`), das ebenfalls nicht überall installiert ist. Fehlt es, sagt Chlämmerli das in der Blase. Alles zusammen unter Ubuntu 24.04: `sudo apt install libice6 libsm6 libgomp1 libfuse2t64`. Das Tray-Symbol braucht einen StatusNotifier-Host. Unter GNOME ist das die Erweiterung «AppIndicator and KStatusNotifierItem Support», KDE bringt ihn mit.

**macOS**: ZIP entpacken, `Chlaemmerli.app` in «Programme» ziehen und starten. Beim ersten Start blockiert Gatekeeper die nicht notarisierte App: unter **Systemeinstellungen** → **Datenschutz & Sicherheit** → **Dennoch öffnen**, oder `xattr -dr com.apple.quarantine /Applications/Chlaemmerli.app`. Aus «Downloads» gestartet, läuft sie aus einer schreibgeschützten Kopie (App Translocation), und Updates schlagen fehl. Chlämmerli zeigt sich nur in der Menüleiste, ohne Symbol im Dock. Der Autostart legt `~/Library/LaunchAgents/ch.chlaemmerli.app.plist` an.

Unter WSL (WSLg) startet das AppImage, grüsst und trägt das Kostüm der Jahreszeit. Die Darstellung taugt dort aber nur zum Testen: WSLg kennt keine durchsichtigen Fenster, Chlämmerli steht auf einem dunklen Rechteck, und beim Bewegen bleiben Reste alter Bilder stehen. Zudem kennt WSLg die Windows-Taskleiste nicht, Chlämmerli rutscht deshalb teilweise dahinter. Auf einem Linux-Desktop mit Compositor (GNOME, KDE) sollte das nicht auftreten, ausprobiert ist es dort noch nicht.

## Übergang von «Clippy»

Bis Version 0.10 hiess die App «Clippy». Chlämmerli übernimmt beim ersten Start Einstellungen, Log, Sprachmodell und Autostart der alten Version (siehe [LegacyMigration.cs](../src/Chlaemmerli/LegacyMigration.cs)). Das kann weg, wenn niemand mehr Clippy-Daten auf dem Rechner hat.

## GitHub Actions

Die Workflows in [.github/workflows](../.github/workflows) bauen und veröffentlichen die Pakete:

| Workflow | Wann | Was |
| --- | --- | --- |
| [CI](../.github/workflows/ci.yml) | jeder Push und Pull Request | Tests unter Windows, Linux und macOS, die Screenshots der Fenster als Artefakt |
| [Dependency audit](../.github/workflows/audit.yml) | jeder Push, Pull Request und montags | bekannte Sicherheitslücken in NuGet-Paketen, auch indirekten |
| [Release](../.github/workflows/release.yml) | Tag `v*`, von Hand oder von Auto release | Tests, `Publish.ps1` unter Windows und auf einem Mac, dann ein GitHub-Entwurf mit `Chlaemmerli-<Version>-win-x64.exe`, `-x86_64.AppImage`, `-linux-x64.tar.gz`, `-osx-arm64.zip`, `-osx-x64.zip` und `SHA256SUMS.txt`. Ohne Version (von Hand oder bei Änderungen an `Publish.ps1` und `build/`) ein Probelauf: nur die Artefakte `packages-windows-linux` und `packages-macos`, kein Release |
| [Prepare release PR](../.github/workflows/bump-version.yml) | von Hand im Reiter **Actions** | erhöht `<Version>` in `Chlaemmerli.csproj` (patch, minor oder major), erstellt einen Branch und zeigt den PR-Link in der Zusammenfassung |
| [Auto release](../.github/workflows/auto-release.yml) | Push auf `main`, der `Chlaemmerli.csproj` ändert | erstellt einen Entwurf, wenn es für die `<Version>` noch kein Tag gibt |

Verschiebe vor jedem Release die Einträge unter **Unveröffentlicht** im [Changelog](../CHANGELOG.md) zur neuen Version, mit Datum. Die Workflows machen das nicht. Passe auch die Stellen mit «noch nicht veröffentlicht» in README, `PRIVACY.md` und [ai.md](ai.md) an.

Starte **Prepare release PR**, öffne den PR über den Link und prüfe die Änderungen. Nach dem Merge erstellt **Auto release** einen Entwurf. Prüfe Pakete, Prüfsummen und Hinweise vor der Veröffentlichung. Tag und `<Version>` müssen übereinstimmen, sonst bricht der Workflow ab. Der Workflow ersetzt nie einen bestehenden Entwurf oder ein Release. Lösche den Entwurf, um dieselbe Version neu zu bauen. Erlaubt sind nur stabile Versionen: Eine installierte Vorabversion würde die fertige Version nicht als Update erkennen. Jeder Pull Request braucht einen Titel nach Conventional Commits, etwa `fix: …`, `feat: …` oder `docs: …`, bei inkompatiblen Änderungen mit `!` vor dem Doppelpunkt. Die SemVer-Prüfung lehnt andere Titel ab und schlägt die Erhöhung vor. Pull Requests von Bots prüft sie nicht. Der Text über den Änderungen steht in [release-notes.md](../.github/release-notes.md). Installationen finden neue Releases von selbst und aktualisieren sich daraus (siehe [Team-Tipps und Updates](usage.md#team-tipps-und-updates)). Die Dateinamen der Pakete und `SHA256SUMS.txt` gehören deshalb zur Schnittstelle: [GitHubUpdate.cs](../src/Chlaemmerli/Settings/GitHubUpdate.cs) sucht genau diese Namen.

## Azure DevOps

[azure-pipelines.yml](../azure-pipelines.yml) läuft im Windows-Agent-Pool aus der Pipeline-Variable `WindowsPool` (in Azure DevOps unter **Variables** setzen), verwendet das SDK aus `global.json`, führt die Tests aus und veröffentlicht alle Pakete als Build-Artefakt `Chlaemmerli`.
