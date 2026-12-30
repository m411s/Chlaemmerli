# Changelog

Alle wichtigen Änderungen an Chlämmerli. Die Einträge bis 0.14.0 stammen aus der Git-Historie und wurden am 2026-12-22 ergänzt. Ältere Versionen sind im öffentlichen Repository nicht enthalten.

## Unveröffentlicht

## 0.18.1 – 2026-12-30

- **Geändert:** «Frag Chlämmerli» nutzt für das lokale Sprachmodell eine neuere Version von llama.cpp (LLamaSharp 1.1.2). Vorhandene Modelle funktionieren weiterhin.

## 0.18.0 – 2026-12-23

- **Sicherheit:** Das Standardmodell aus dem Team-Ordner behält Chlämmerli nur, wenn die Prüfsumme stimmt. Bei anderen Modellen sagt die Blase, dass sie ungeprüft sind.
- **Sicherheit:** Die Einstellungen warnen, wenn Fragen und API-Schlüssel unverschlüsselt an einen KI-Server auf einem anderen Rechner gehen.
- **Sicherheit:** Benutzername und Passwort in der Adresse des KI-Servers nimmt Chlämmerli nicht mehr an und entfernt bereits gespeicherte beim Start aus `settings.json`. Im Log steht nur noch der Name des Servers. Wer solche Zugangsdaten eingetragen hatte, ändert sie am besten: Kopien der alten Datei, etwa in Backups, enthalten sie weiterhin.

## 0.17.0 – 2026-12-23

- **Entfernt:** Updates über den Team-Ordner, samt `Deploy.ps1`. Neue Versionen kommen immer aus den GitHub-Releases, auch mit eingetragenem Team-Ordner. Team-Tipps und Sprachmodell liest Chlämmerli weiterhin von dort. Wer Version 0.15.0 oder älter mit Team-Ordner nutzt, lädt die neueste Version einmal von Hand herunter.
- **Behoben:** «Verbindung testen» bringt Chlämmerli nicht mehr zum Absturz, wenn der KI-Server unerwartet antwortet. Stattdessen steht dort, was nicht stimmt.

## 0.16.0 – 2026-12-23

- **Sicherheit:** Updates aus dem Team-Ordner sind signiert. Chlämmerli prüft Signatur und Prüfsumme und startet nur eine geprüfte lokale Kopie. `Deploy.ps1` braucht dafür einmalig einen Schlüssel aus `New-UpdateKey.ps1`.
- **Geändert:** Pakete ohne eingebauten Schlüssel, etwa aus den GitHub-Releases, holen Updates immer von GitHub, auch mit eingetragenem Team-Ordner.
- **Behoben (macOS):** Mit eingetragenem Team-Ordner bietet Chlämmerli nicht mehr das Linux-Paket als Update an.

## 0.15.0 – 2026-12-22

- **Sicherheit:** Der API-Schlüssel für den eigenen KI-Server liegt im Schlüsselbund des Systems statt unverschlüsselt in `settings.json`. Ein vorhandener Schlüssel wird beim ersten Start übernommen und danach aus der Datei entfernt. Kopien der alten Datei, etwa in Backups, enthalten ihn weiterhin: Erneuere den Schlüssel im Zweifel beim KI-Server.
- **Behoben (Linux, macOS):** Autostart und ein Start aus dem App-Menü öffnen nicht mehr zwei Büroklammern.

## 0.14.0 – 2026-12-12

- Pakete für macOS (Apple Silicon und Intel), nicht notarisiert. Chlämmerli läuft dort in der Menüleiste, mit Autostart und Updates.

## 0.13.0 – 2026-12-10

- Keine Änderungen an der App.

## 0.12.0 – 2026-12-10

- Erste Version auf GitHub, mit Paketen für Windows und Linux.
- Ohne Team-Ordner sucht Chlämmerli neue Versionen in den GitHub-Releases und aktualisiert sich nach Prüfung gegen `SHA256SUMS.txt` selbst.
