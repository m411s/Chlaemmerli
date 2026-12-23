# Sicherheitsprüfung

**Zuletzt geprüft:** 2026-12-23 · **Commit:** `c3f4ae2` (Version 0.17.0) · **Veröffentlichte Befunde:** 2, beide behoben

Eine Sicherheitslücke meldest du über die [Sicherheitsrichtlinie](../SECURITY.md).

## Umfang und Grenzen

Die erste Prüfung galt Version 0.15.0. Für 0.17.0 wurden die Änderungen seither und alle Befunde nachgeprüft. Beides waren KI-gestützte Code-Reviews. Das ist kein Penetrationstest und keine externe Prüfung.

**Geprüft:** App-Code unter `src/`, `Publish.ps1`, `build/`, die GitHub-Workflows, `azure-pipelines.yml` und die öffentlich sichtbaren Einstellungen des Repos. Dazu:

- `dotnet list package --vulnerable --include-transitive` für alle drei Projekte: keine Meldungen.
- Suche nach gängigen Mustern für Schlüssel und Passwörter in der ganzen Git-Historie bis 0.15.0 und in den Änderungen bis 0.17.0: keine Treffer. Ein eigenes Werkzeug wie gitleaks lief nicht.
- Eigene Prüftests unter Linux, mit Version 0.15.0, gegen die echten Klassen für Update, Modell, Server-Adresse und Weiterleitungen. Die Tests von 0.17.0 liefen durch, 2 wurden übersprungen.

**Nicht geprüft:** das Verhalten auf echtem Windows und macOS (nur gelesen), die fertigen Pakete aus dem Release, der Code von Avalonia, LLamaSharp, llama.cpp und KeySharp und die Einrichtung in Azure DevOps.

Dieses Dokument ist öffentlich und deshalb **nicht vollständig**: Offene Befunde kennt der Eigentümer, hier erscheinen sie erst nach der Korrektur. Das erklärt die Lücken in den Nummern.

## Bedrohungsmodell

- **Schützenswert:** das Benutzerkonto, unter dem Chlämmerli läuft, der API-Schlüssel des KI-Servers, Fragen und Gespräche, die Veröffentlichung neuer Versionen.
- **Nicht vertrauenswürdige Eingaben:** Dateien aus dem Team-Ordner (`tips.json`, Modelle), Antworten von GitHub, Hugging Face und dem KI-Server, das Netz dazwischen.
- **Angreifer:** jemand mit Schreibrechten im Team-Ordner, jemand im selben Netz, jemand mit Zugriff auf das GitHub-Konto oder eine Abhängigkeit.
- **Ausserhalb:** Programme, die schon unter demselben Benutzer laufen, und Administratoren des Rechners. Sie können die App und ihre Dateien ohnehin verändern.

## Ergebnis

Updates kommen seit 0.17.0 nur noch aus den GitHub-Releases. Die beiden Befunde unten sind behoben. Aus der ersten Prüfung sind weitere Befunde offen, keiner davon ist Critical oder High. Sie stehen hier, sobald sie behoben sind.

## Befunde

Schweregrad: **Critical**, **High**, **Medium**, **Low**, **Info**. Status: **Open**, **Fixed**, **Accepted**, **Rejected**. IDs sind dauerhaft.

| ID | Befund | Schweregrad | Status | Massnahme | Beleg |
| --- | --- | --- | --- | --- | --- |
| [SEC-001](#sec-001-update-aus-dem-team-ordner-startet-ungeprüft) | Update aus dem Team-Ordner startet ungeprüft | Medium | Fixed | Keine im Code. Version 0.15.0 und ältere von Hand ersetzen | [#14](https://github.com/m411s/Chlaemmerli/pull/14), [#15](https://github.com/m411s/Chlaemmerli/pull/15) |
| [SEC-008](#sec-008-verbindung-testen-stürzt-bei-unerwarteter-antwort-ab) | «Verbindung testen» stürzt bei unerwarteter Antwort ab | Low | Fixed | Keine | [#15](https://github.com/m411s/Chlaemmerli/pull/15), `ServerBackendTests.cs` |

### SEC-001: Update aus dem Team-Ordner startet ungeprüft

Bis Version 0.15.0 startete Chlämmerli die Datei aus dem Ordner mit der höchsten Versionsnummer im Team-Ordner, ohne sie zu prüfen. Wer dort schreiben durfte, konnte allen mit diesem Team-Ordner ein eigenes Programm als neue Version anbieten. Nach einem Klick auf **Jetzt aktualisieren** lief es unter ihrem Benutzer.

**Behoben in 0.16.0, entfernt in 0.17.0:** Die Pakete von 0.16.0 aus den GitHub-Releases nutzen den Team-Ordner nicht mehr für Updates. Seit 0.17.0 gibt es diesen Weg gar nicht mehr, auch `Deploy.ps1` ist weg. Aus dem Team-Ordner liest Chlämmerli nur noch `tips.json` und das Sprachmodell.

**Was bleibt:** Version 0.15.0 und ältere sind mit eingetragenem Team-Ordner weiterhin betroffen. Sie suchen neue Versionen nur dort und melden deshalb kein neues Release: Die neueste Version muss einmal von Hand heruntergeladen werden. Bis dahin soll im alten Ordner nur schreiben dürfen, wer es braucht.

**Nachweis:** [#14](https://github.com/m411s/Chlaemmerli/pull/14) und [#15](https://github.com/m411s/Chlaemmerli/pull/15). Im Code von 0.17.0 startet nur noch `GitHubUpdate` eine neue Version.

### SEC-008: «Verbindung testen» stürzt bei unerwarteter Antwort ab

Antwortete der KI-Server mit gültigem JSON in unerwarteter Form, etwa `[]`, oder brach die Verbindung mitten in der Antwort ab, beendete ein nicht abgefangener Fehler die App. Betroffen sind Versionen bis und mit 0.16.0.

**Risiko:** Ein falsch eingestellter oder böswilliger Server kann Chlämmerli zum Absturz bringen. Dafür muss der Benutzer dessen Adresse eintragen und auf **Verbindung testen** klicken. Dabei gehen nur nicht gespeicherte Änderungen in den Einstellungen verloren.

**Behoben in 0.17.0:** `ServerBackend` prüft jedes Feld der Antwort, bevor es den Wert liest, und erklärt im Einstellungsfenster, was nicht stimmt. Dasselbe gilt für Fehlermeldungen und gestreamte Antworten.

**Nachweis:** [#15](https://github.com/m411s/Chlaemmerli/pull/15), Tests `Models_ExplainsAnUnexpectedAnswer`, `Models_ExplainsABrokenConnection` und `SettingsWindow_SurvivesAnUnexpectedAnswer`. Ohne die Korrektur schlagen sie fehl.

## Vorhandene Schutzmassnahmen

- **Update von GitHub:** Suche nur über HTTPS an einer festen Adresse, Paket-Links nur mit HTTPS. Ohne passende SHA-256-Prüfsumme bleibt die alte Programmdatei. Aus Archiven schreibt die App nur festgelegte Einträge an festgelegte Orte, Pfade aus dem Archiv übernimmt sie nicht. Ältere Versionen bietet sie nicht an.
- **Bestätigung:** Updates und Modelle kommen erst nach einem Klick.
- **Team-Tipps:** `tips.json` enthält nur Text mit begrenzter Länge. Links oder Befehle führt Chlämmerli daraus nicht aus.
- **API-Schlüssel:** liegt im Schlüsselbund, gebunden an die gespeicherte Serveradresse. Leitet der Server auf eine andere Adresse um, sendet Chlämmerli den Schlüssel nicht mit (im Prüftest bestätigt).
- **Sprachmodell:** Antworten erscheinen als reiner Text. Das Modell kann keine Werkzeuge aufrufen und keine Dateien lesen.
- **Zwischenablage:** Chlämmerli schreibt nur nach einem Klick auf **Kopieren** hinein und liest sie nicht selbst aus.
- **Lokale Daten:** Fragen und Antworten speichert die App nicht. Fehlermeldungen des KI-Servers können ins Log gelangen, siehe [Datenschutz](../PRIVACY.md#was-auf-deinem-rechner-liegt).
- **CI:** Alle Actions sind auf einen Commit festgelegt. Tests und Build laufen nur mit Leserechten, Schreibrechte haben nur das Veröffentlichen und das Erhöhen der Version. `pull_request_target` und eigene Secrets kommen nicht vor.
- **AppImage-Laufzeit:** liegt im Repo, `Publish.ps1` prüft vor jedem Build ihre Prüfsumme.

## Restrisiken

Der Eigentümer hat noch kein Risiko akzeptiert. Diese Punkte folgen aus dem Aufbau und sind bereits dokumentiert:

- Die Pakete sind [nicht signiert](architecture.md#9-risiken-und-technische-schulden). Die Prüfsumme liegt im selben Release wie das Paket. Sie erkennt beschädigte Downloads, belegt aber nicht die Herkunft.
- Programme unter demselben Benutzer können die lokale Kopie, die entpackten Bibliotheken und je nach System auch den Schlüsselbund erreichen.
- Ist der Schlüsselbund beim Wechsel von Version 0.14.0 nicht verfügbar, bleibt der alte Schlüssel im Klartext in `settings.json`, bis die Übernahme klappt. Chlämmerli weist darauf hin, dass der Schlüsselbund fehlt.

## Verlauf

| Datum | Umfang | Commit |
| --- | --- | --- |
| 2026-12-23 | Erste Prüfung, Version 0.15.0 | `a02eb40` |
| 2026-12-23 | Änderungen und Befunde nachgeprüft, Version 0.17.0 | `c3f4ae2` |
