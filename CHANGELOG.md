# Changelog

Alle wichtigen Änderungen an Chlämmerli. Die Einträge bis 0.14.0 stammen aus der Git-Historie und wurden am 2026-12-22 ergänzt. Ältere Versionen sind im öffentlichen Repository nicht enthalten.

## Unveröffentlicht

- **Sicherheit:** Der API-Schlüssel für den eigenen KI-Server liegt im Schlüsselbund des Systems statt unverschlüsselt in `settings.json`. Ein vorhandener Schlüssel wird beim ersten Start übernommen und danach aus der Datei entfernt.
- **Behoben (Linux, macOS):** Autostart und ein Start aus dem App-Menü öffnen nicht mehr zwei Büroklammern.

## 0.14.0 – 2026-12-12

- Pakete für macOS (Apple Silicon und Intel), nicht notarisiert. Chlämmerli läuft dort in der Menüleiste, mit Autostart und Updates.

## 0.13.0 – 2026-12-10

- Keine Änderungen an der App.

## 0.12.0 – 2026-12-10

- Erste Version auf GitHub, mit Paketen für Windows und Linux.
- Ohne Team-Ordner sucht Chlämmerli neue Versionen in den GitHub-Releases und aktualisiert sich nach Prüfung gegen `SHA256SUMS.txt` selbst.
