Was neu ist, steht im [Changelog](https://github.com/m411s/Chlaemmerli/blob/main/CHANGELOG.md).

## Herunterladen

| System | Datei |
| --- | --- |
| Windows 10/11 (x64) | `Chlaemmerli-<Version>-win-x64.exe`, einfach starten |
| Linux (x86_64) | `Chlaemmerli-<Version>-x86_64.AppImage`, ausführbar machen (`chmod +x`) und starten |
| Linux (x86_64), ohne AppImage | `Chlaemmerli-<Version>-linux-x64.tar.gz`, entpacken und `./Chlaemmerli` starten |
| macOS, Apple Silicon (M1 und neuer) | `Chlaemmerli-<Version>-osx-arm64.zip`, entpacken und `Chlaemmerli.app` in den Ordner «Programme» ziehen |
| macOS, Intel | `Chlaemmerli-<Version>-osx-x64.zip`, ebenso |

Die Dateien sind nicht signiert. Windows SmartScreen fragt deshalb beim ersten Start nach: **Weitere Informationen** → **Trotzdem ausführen**. Unter macOS ist die App nicht notarisiert: Beim ersten Start meldet macOS, die App lasse sich nicht überprüfen. Dann unter **Systemeinstellungen** → **Datenschutz & Sicherheit** → **Dennoch öffnen** wählen (oder im Terminal `xattr -dr com.apple.quarantine /Applications/Chlaemmerli.app`). Erst in den Ordner «Programme» ziehen, sonst startet macOS sie aus einer schreibgeschützten Kopie, und Updates klappen nicht. Prüfsummen stehen in `SHA256SUMS.txt`.

Diese Pakete haben keinen Team-Ordner eingestellt. Neue Versionen findet Chlämmerli in den GitHub-Releases. Team-Tipps gibt es, wenn du in den Einstellungen einen Team-Ordner angibst. Updates kommen dann von dort (siehe [Benutzung](https://github.com/m411s/Chlaemmerli/blob/main/docs/usage.md#team-tipps-und-updates)).
