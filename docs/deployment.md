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

## Dateifreigabe

Einmalig einen Signaturschlüssel erzeugen und seinen Pfad hinterlegen:

```powershell
pwsh .\New-UpdateKey.ps1 -Path $HOME\chlaemmerli-update.key
[Environment]::SetEnvironmentVariable('CHLAEMMERLI_SIGNING_KEY', "$HOME\chlaemmerli-update.key", 'User')
```

Danach für jede Version, in einem neuen Terminal:

```powershell
pwsh .\Deploy.ps1
```

`Deploy.ps1` fragt nach dem Passwort des Schlüssels, baut den öffentlichen Teil in die App ein und signiert die Paketliste samt Version (`UPDATE.txt`, `UPDATE.sig`). Installierte Exemplare bieten nur Versionen an, die mit demselben Schlüssel signiert sind. Der Schlüssel gehört weder ins Repo noch in den Team-Ordner. Bewahre eine Kopie und das Passwort sicher auf. Geht er verloren oder wechselt er, müssen alle die nächste Version einmal von Hand über `latest\Chlaemmerli.lnk` starten.

Die Signatur schützt das Update aus der App. Die Verknüpfung in `latest` und die Pakete selbst startet Windows ungeprüft. Schreibrechte im Team-Ordner soll deshalb nur haben, wer veröffentlicht. Alle anderen brauchen höchstens Schreibrecht auf `tips.json`.

Version 0.15.0 und ältere prüfen noch keine Signatur. Der Schutz gilt auf jedem Rechner ab der ersten Version danach.

`Deploy.ps1` baut die App aus einem Quell-Snapshot und veröffentlicht sie im Team-Ordner, den `-Destination` angibt oder sonst die Umgebungsvariable `CHLAEMMERLI_TEAM_DIRECTORY` (ohne beides bricht es ab). Diesen Ordner schreibt es auch als Vorgabe für den Team-Ordner in die Windows-EXE (`Publish.ps1 -TeamDirectory`, Assembly-Metadatum `DefaultTeamDirectory`). Builds ohne diese Vorgabe, etwa aus der Pipeline oder mit `dotnet run`, beginnen mit leerem Team-Ordner. Die Produktversion aus `Chlaemmerli.csproj` bestimmt den Versionsordner. Darin liegen `Chlaemmerli.exe`, `Chlaemmerli-x86_64.AppImage`, `Chlaemmerli-linux-x64.tar.gz`, `Chlaemmerli-source-<Version>.zip`, `SHA256SUMS.txt`, `UPDATE.txt` und `UPDATE.sig`. Im Ordner `latest` liegt `Chlaemmerli.lnk` mit der EXE des Versionsordners als Ziel und Icon-Quelle. In den Wurzelordner kopiert es die Anleitung für Benutzer aus [share-README.md](share-README.md) als `README.md`. Änderungen daran gehören ins Repo, sonst überschreibt sie der nächste Deploy. Bei erneutem Ausführen wird der Ordner derselben Version ersetzt – Chlämmerli darf dann nicht aus diesem Ordner laufen. `-WindowsOnly` lässt die Linux-Pakete weg, `-Destination` ermöglicht einen Testlauf in einem anderen Ordner (die App zeigt dann auch dorthin), `-ExpectedVersion` bricht ab, wenn die Version nicht stimmt.

### Übergang von «Clippy»

Bis Version 0.10 hiess die App «Clippy», ihr Team-Ordner war der Ordner `Clippy` neben dem heutigen Team-Ordner. Den Ordner gibt es nicht mehr, Updates von 0.10 aus kommen deshalb keine an. Wer Chlämmerli über `latest\Chlaemmerli.lnk` startet, bekommt beim ersten Start trotzdem Einstellungen, Log, Sprachmodell und Autostart der alten Version, und die alte Vorgabe für den Team-Ordner wird zur neuen (siehe [LegacyMigration.cs](../src/Chlaemmerli/LegacyMigration.cs)). Das kann weg, wenn niemand mehr Clippy-Daten auf dem Rechner hat.

Ist der Autostart eingeschaltet, startet Chlämmerli aus der lokalen Kopie in `%LOCALAPPDATA%\Programs\Chlaemmerli`. Laufende Exemplare finden eine neue Version im Team-Ordner von selbst (eine Minute nach dem Start, dann alle vier Stunden) und bieten **Jetzt aktualisieren** an. Chlämmerli beendet sich dann, die neue Version wartet darauf (`--wait-for <PID>`) und ersetzt die lokale Kopie. Von Hand genügt ein Start über `latest\Chlaemmerli.lnk`, nachdem Chlämmerli über das Tray-Symbol beendet wurde. Ein Versionsordner zählt erst als Update, wenn das Paket (`Chlaemmerli.exe` bzw. `Chlaemmerli-x86_64.AppImage`) darin liegt und die Signatur stimmt. Alte Versionsordner auf der Freigabe lassen sich gefahrlos löschen.

`tips.json` und der Ordner `ai` mit dem Sprachmodell für «Frag Chlämmerli» liegen direkt im Team-Ordner, neben den Versionsordnern. `Deploy.ps1` fasst sie nicht an. Die Vorlage steht in [tips.example.json](tips.example.json).

```powershell
$root = $env:CHLAEMMERLI_TEAM_DIRECTORY
$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $root 'latest\Chlaemmerli.lnk'))
$shortcut | Select-Object TargetPath, WorkingDirectory, IconLocation
(Get-Item -LiteralPath $shortcut.TargetPath).VersionInfo.ProductVersion
```

## GitHub Actions

Die Workflows in [.github/workflows](../.github/workflows) bauen ohne Team-Ordner, die Pakete sind also für alle gedacht:

| Workflow | Wann | Was |
| --- | --- | --- |
| [CI](../.github/workflows/ci.yml) | jeder Push und Pull Request | Tests unter Windows, Linux und macOS, die Screenshots der Fenster als Artefakt |
| [Dependency audit](../.github/workflows/audit.yml) | jeder Push, Pull Request und montags | bekannte Sicherheitslücken in NuGet-Paketen, auch indirekten |
| [Release](../.github/workflows/release.yml) | Tag `v*`, von Hand oder von den beiden unten | Tests, `Publish.ps1` unter Windows und auf einem Mac, dann ein GitHub-Release mit `Chlaemmerli-<Version>-win-x64.exe`, `-x86_64.AppImage`, `-linux-x64.tar.gz`, `-osx-arm64.zip`, `-osx-x64.zip` und `SHA256SUMS.txt`. Ohne Version (von Hand oder bei Änderungen an `Publish.ps1` und `build/`) ein Probelauf: nur die Artefakte `packages-windows-linux` und `packages-macos`, kein Release |
| [Bump version and release](../.github/workflows/bump-version.yml) | von Hand im Reiter **Actions** | erhöht `<Version>` in `Chlaemmerli.csproj` (patch, minor oder major), committet auf `main` und veröffentlicht |
| [Auto release](../.github/workflows/auto-release.yml) | Push auf `main`, der `Chlaemmerli.csproj` ändert | veröffentlicht, wenn es für die `<Version>` noch kein Tag gibt |

Verschiebe vor jedem Release die Einträge unter **Unveröffentlicht** im [Changelog](../CHANGELOG.md) zur neuen Version, mit Datum. Die Workflows machen das nicht. Passe auch die Stellen mit «noch nicht veröffentlicht» in README, `PRIVACY.md` und [ai.md](ai.md) an.

Ein Release geht auf drei Wegen: **Bump version and release** starten, `<Version>` selbst erhöhen und auf `main` pushen, oder ein Tag `v<Version>` pushen. Tag und `<Version>` müssen übereinstimmen, sonst bricht der Workflow ab. Versionen mit Bindestrich (`1.0.0-beta.1`) erscheinen als Vorabversion. Der Text über den Änderungen steht in [release-notes.md](../.github/release-notes.md). Installationen ohne Team-Ordner finden neue Releases von selbst und aktualisieren sich daraus (siehe [Team-Tipps und Updates](usage.md#team-tipps-und-updates)). Die Dateinamen der Pakete und `SHA256SUMS.txt` gehören deshalb zur Schnittstelle: [GitHubUpdate.cs](../src/Chlaemmerli/Settings/GitHubUpdate.cs) sucht genau diese Namen.

## Azure DevOps

[azure-pipelines.yml](../azure-pipelines.yml) läuft im Windows-Agent-Pool aus der Pipeline-Variable `WindowsPool` (in Azure DevOps unter **Variables** setzen), verwendet das SDK aus `global.json`, führt die Tests aus und veröffentlicht alle Pakete als Build-Artefakt `Chlaemmerli`.
