# Sicherheitsrichtlinie

Chlämmerli läuft im Hintergrund, kopiert sich für den Autostart in den Benutzerordner, liest Tipps aus einem geteilten Team-Ordner, ersetzt sich durch neuere Versionen aus den GitHub-Releases, lädt ein Sprachmodell herunter und spricht auf Wunsch mit einem eigenen KI-Server samt API-Schlüssel. Hinweise auf Sicherheitslücken sind sehr willkommen.

## Eine Lücke melden

Bitte **kein öffentliches Issue** eröffnen. Melde sie stattdessen vertraulich über GitHub: im Repository den Reiter **Security** öffnen und **Report a vulnerability** wählen (oder direkt <https://github.com/m411s/Chlaemmerli/security/advisories/new>).

Hilfreich sind:

- was ein Angreifer tun kann und was er dafür braucht (zum Beispiel Schreibrechte im Team-Ordner, ein anderes Programm unter deinem Benutzer oder Kontrolle über den KI-Server),
- Betriebssystem und Paket (Windows-EXE, AppImage, tar.gz, macOS-ZIP),
- Schritte zum Nachstellen und die Chlämmerli-Version.

Ziel ist eine erste Antwort innert einer Woche, garantiert ist sie nicht. Sobald eine korrigierte Version erschienen ist, wird das Advisory veröffentlicht, mit deinem Namen, ausser du möchtest das nicht.

## Unterstützte Versionen

Sicherheitskorrekturen gibt es nur für die neueste Version.

## Umfang

Dazu gehört, wie Chlämmerli mit Dateien aus dem Team-Ordner (`tips.json`, Sprachmodelle), dem heruntergeladenen Sprachmodell und seiner Prüfsumme, Updates aus den GitHub-Releases (Download, Prüfung gegen `SHA256SUMS.txt`, Ersetzen der Programmdatei), dem Autostart-Eintrag und dem API-Schlüssel für den eigenen KI-Server umgeht. Fehler in Avalonia, LLamaSharp, llama.cpp oder im verwendeten KI-Server gehören zu den jeweiligen Projekten. Was ein Sprachmodell antwortet, ist keine Sicherheitslücke.

Behobene Befunde stehen in der [Sicherheitsprüfung](docs/security-review.md). Was Chlämmerli speichert und sendet, steht unter [Datenschutz](PRIVACY.md).
