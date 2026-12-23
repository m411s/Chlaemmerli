# Sicherheitsprüfung

**Zuletzt geprüft:** 2026-12-23 · **Commit:** `a411312` (Version 0.18.0) · **Veröffentlichte Befunde:** 5, alle behoben

Eine Sicherheitslücke meldest du über die [Sicherheitsrichtlinie](../SECURITY.md).

## Umfang und Grenzen

Die erste Prüfung galt Version 0.15.0. Für 0.17.0 und 0.18.0 wurden die Änderungen seither und alle Befunde nachgeprüft. Das waren KI-gestützte Code-Reviews, die Korrekturen in 0.16.0 bis 0.18.0 entstanden ebenfalls mit KI. Das ist kein Penetrationstest und keine externe Prüfung.

**Geprüft:** App-Code unter `src/`, `Publish.ps1`, `build/`, die GitHub-Workflows, `azure-pipelines.yml` und die öffentlich sichtbaren Einstellungen des Repos. Dazu:

- `dotnet list package --vulnerable --include-transitive` für alle drei Projekte: keine Meldungen.
- Suche nach gängigen Mustern für Schlüssel und Passwörter in der ganzen Git-Historie bis 0.15.0 und in den Änderungen bis 0.18.0: keine Treffer. Ein eigenes Werkzeug wie gitleaks lief nicht.
- Eigene Prüftests unter Linux, mit Version 0.15.0, gegen die echten Klassen für Update, Modell, Server-Adresse und Weiterleitungen. Die Tests von 0.18.0 liefen durch, 2 wurden übersprungen.

**Nicht geprüft:** das Verhalten auf echtem Windows und macOS (nur gelesen), die fertigen Pakete aus dem Release, der Code von Avalonia, LLamaSharp, llama.cpp und KeySharp und die Einrichtung in Azure DevOps.

Dieses Dokument ist öffentlich und deshalb **nicht vollständig**: Offene Befunde kennt der Eigentümer, hier erscheinen sie erst nach der Korrektur. Das erklärt die Lücken in den Nummern.

## Bedrohungsmodell

- **Schützenswert:** das Benutzerkonto, unter dem Chlämmerli läuft, der API-Schlüssel des KI-Servers, Fragen und Gespräche, die Veröffentlichung neuer Versionen.
- **Nicht vertrauenswürdige Eingaben:** Dateien aus dem Team-Ordner (`tips.json`, Modelle), Antworten von GitHub, Hugging Face und dem KI-Server, das Netz dazwischen.
- **Angreifer:** jemand mit Schreibrechten im Team-Ordner, jemand im selben Netz, jemand mit Zugriff auf das GitHub-Konto oder eine Abhängigkeit.
- **Ausserhalb:** Programme, die schon unter demselben Benutzer laufen, und Administratoren des Rechners. Sie können die App und ihre Dateien ohnehin verändern.

## Ergebnis

Updates kommen seit 0.17.0 nur noch aus den GitHub-Releases. Version 0.18.0 behebt drei Befunde rund um das Sprachmodell und den KI-Server. Alle Befunde unten sind damit behoben. Aus der ersten Prüfung sind weitere Befunde offen, keiner davon ist Critical oder High. Sie stehen hier, sobald sie behoben sind.

## Befunde

Schweregrad: **Critical**, **High**, **Medium**, **Low**, **Info**. Status: **Open**, **Fixed**, **Accepted**, **Rejected**. IDs sind dauerhaft.

| ID | Befund | Schweregrad | Status | Massnahme | Beleg |
| --- | --- | --- | --- | --- | --- |
| [SEC-001](#sec-001-update-aus-dem-team-ordner-startet-ungeprüft) | Update aus dem Team-Ordner startet ungeprüft | Medium | Fixed | Keine im Code. Version 0.15.0 und ältere von Hand ersetzen | [#14](https://github.com/m411s/Chlaemmerli/pull/14), [#15](https://github.com/m411s/Chlaemmerli/pull/15) |
| [SEC-003](#sec-003-modell-aus-dem-team-ordner-ohne-prüfsumme) | Modell aus dem Team-Ordner ohne Prüfsumme | Low | Fixed | Früher kopierte Modelle im Zweifel neu holen | [#17](https://github.com/m411s/Chlaemmerli/pull/17), `AiTests.cs` |
| [SEC-004](#sec-004-unverschlüsselte-verbindung-zum-ki-server-ohne-warnung) | Unverschlüsselte Verbindung zum KI-Server ohne Warnung | Low | Fixed | Keine | [#17](https://github.com/m411s/Chlaemmerli/pull/17), `ServerBackendTests.cs` |
| [SEC-005](#sec-005-zugangsdaten-in-der-serveradresse-landen-in-datei-und-log) | Zugangsdaten in der Serveradresse landen in Datei und Log | Low | Fixed | Betroffene Passwörter ändern, altes Log löschen | [#17](https://github.com/m411s/Chlaemmerli/pull/17), `ServerBackendTests.cs`, `SettingsTests.cs` |
| [SEC-008](#sec-008-verbindung-testen-stürzt-bei-unerwarteter-antwort-ab) | «Verbindung testen» stürzt bei unerwarteter Antwort ab | Low | Fixed | Keine | [#15](https://github.com/m411s/Chlaemmerli/pull/15), `ServerBackendTests.cs` |

### SEC-001: Update aus dem Team-Ordner startet ungeprüft

Bis Version 0.15.0 startete Chlämmerli die Datei aus dem Ordner mit der höchsten Versionsnummer im Team-Ordner, ohne sie zu prüfen. Wer dort schreiben durfte, konnte allen mit diesem Team-Ordner ein eigenes Programm als neue Version anbieten. Nach einem Klick auf **Jetzt aktualisieren** lief es unter ihrem Benutzer.

**Behoben in 0.16.0, entfernt in 0.17.0:** Die Pakete von 0.16.0 aus den GitHub-Releases nutzen den Team-Ordner nicht mehr für Updates. Seit 0.17.0 gibt es diesen Weg gar nicht mehr, auch `Deploy.ps1` ist weg. Aus dem Team-Ordner liest Chlämmerli nur noch `tips.json` und das Sprachmodell.

**Was bleibt:** Version 0.15.0 und ältere sind mit eingetragenem Team-Ordner weiterhin betroffen. Sie suchen neue Versionen nur dort und melden deshalb kein neues Release: Die neueste Version muss einmal von Hand heruntergeladen werden. Bis dahin soll im alten Ordner nur schreiben dürfen, wer es braucht.

**Nachweis:** [#14](https://github.com/m411s/Chlaemmerli/pull/14) und [#15](https://github.com/m411s/Chlaemmerli/pull/15). Im Code von 0.17.0 startet nur noch `GitHubUpdate` eine neue Version.

### SEC-003: Modell aus dem Team-Ordner ohne Prüfsumme

Bis und mit Version 0.17.0 prüfte Chlämmerli die SHA-256-Prüfsumme des Sprachmodells nur beim Download von Hugging Face. Beim Kopieren aus dem Team-Ordner fehlte die Prüfung, auch wenn die Datei hiess wie das Standardmodell. llama.cpp liest die Datei danach im Prozess von Chlämmerli, also in nativem Code.

**Angriff:** Jemand mit Schreibrechten im Team-Ordner legt eine präparierte `.gguf`-Datei ab. Sie kann falsche Ratschläge geben oder eine Lücke im Einleseteil von llama.cpp ausnutzen. Der Benutzer muss das Kopieren bestätigen. Eine passende offene Lücke war am 2026-12-23 nicht bekannt.

**Behoben in 0.18.0:** Heisst die Datei wie das Standardmodell, muss ihre Prüfsumme stimmen, sonst behält Chlämmerli sie nicht. Bei jedem anderen Modell sagt die Blase vor dem Kopieren, dass Chlämmerli es nicht prüfen kann.

**Was bleibt:** Andere Modelle lassen sich nach diesem Hinweis weiterhin ungeprüft kopieren. Modelle, die eine ältere Version schon kopiert hat, prüft Chlämmerli nicht nachträglich. Im Zweifel die Datei im Ordner [`ai/models`](architecture.md#8-gespeicherte-daten) löschen, dann holt Chlämmerli sie neu. Schreibrechte im Team-Ordner soll nur haben, wer sie braucht.

**Nachweis:** [#17](https://github.com/m411s/Chlaemmerli/pull/17), Tests `CopyAsync_StandardModelWithOtherContent_KeepsNothing` und `CopyOffer_SaysWhenTheModelIsUnverified`. Ohne die Korrektur schlagen sie fehl.

### SEC-004: Unverschlüsselte Verbindung zum KI-Server ohne Warnung

Fehlt in der Serveradresse das Schema, ergänzt Chlämmerli `http://`. Das passt für LM Studio oder ollama auf dem eigenen Rechner. Bei einem anderen Rechner gehen API-Schlüssel, Fragen und Antworten dann im Klartext durchs Netz. Das stand im [Datenschutz](../PRIVACY.md), bis und mit Version 0.17.0 warnte das Einstellungsfenster aber nicht.

**Angriff:** Jemand im selben Netz liest den Schlüssel mit oder verändert Antworten.

**Behoben in 0.18.0:** Das Einstellungsfenster warnt schon beim Tippen, sobald eine Adresse mit `http://` auf einen anderen Rechner zeigt. Mit eingetragenem Schlüssel nennt die Warnung auch ihn.

**Was bleibt:** Chlämmerli warnt, verhindert die Verbindung aber nicht. Wer den Server schon früher eingetragen hat, sieht die Warnung erst beim Öffnen der Einstellungen.

**Nachweis:** [#17](https://github.com/m411s/Chlaemmerli/pull/17), Tests `Url_IsExposed` und `SettingsWindow_WarnsAboutUnencryptedServers`. Ohne die Korrektur schlagen sie fehl.

### SEC-005: Zugangsdaten in der Serveradresse landen in Datei und Log

Bis und mit Version 0.17.0 nahm das Einstellungsfenster eine Adresse wie `http://benutzer:passwort@server/v1` an und speicherte sie unverändert in `settings.json`. Antwortete der Server mit einem Fehler, stand die ganze Adresse auch im Log. Der Schutz durch den Schlüsselbund galt nur für das Feld **API-Schlüssel**.

**Risiko:** Das Passwort steht im Klartext in zwei Dateien und geht mit, wenn jemand sein Log für eine Fehlermeldung verschickt.

**Behoben in 0.18.0:** Chlämmerli lehnt solche Adressen ab und verweist auf das Feld für den Schlüssel. Bereits gespeicherte Zugangsdaten entfernt es beim Start aus `settings.json`, der API-Schlüssel bleibt erhalten. Ist der Schlüsselbund gesperrt, versucht es das beim nächsten Start wieder. Im Log stehen nur noch Rechner und Port.

**Was bleibt:** Bestehende Logs und Kopien der alten Dateien, etwa in Backups, enthalten die Zugangsdaten weiterhin. Wer solche eingetragen hatte, ändert das Passwort und löscht `chlaemmerli.log`.

**Nachweis:** [#17](https://github.com/m411s/Chlaemmerli/pull/17), Tests `Url_RejectsNonsense`, `Url_WithoutCredentials`, `SettingsWindow_RejectsCredentialsInTheAddress` und `Load_RemovesCredentialsFromTheServerAddressAndKeepsTheKey`. Der Schlüsselbund ist darin nachgebaut. Die Änderung am Log ist nur im Code geprüft.

### SEC-008: «Verbindung testen» stürzt bei unerwarteter Antwort ab

Antwortete der KI-Server mit gültigem JSON in unerwarteter Form, etwa `[]`, oder brach die Verbindung mitten in der Antwort ab, beendete ein nicht abgefangener Fehler die App. Betroffen sind Versionen bis und mit 0.16.0.

**Risiko:** Ein falsch eingestellter oder böswilliger Server kann Chlämmerli zum Absturz bringen. Dafür muss der Benutzer dessen Adresse eintragen und auf **Verbindung testen** klicken. Dabei gehen nur nicht gespeicherte Änderungen in den Einstellungen verloren.

**Behoben in 0.17.0:** `ServerBackend` prüft jedes Feld der Antwort, bevor es den Wert liest, und erklärt im Einstellungsfenster, was nicht stimmt. Dasselbe gilt für Fehlermeldungen und gestreamte Antworten.

**Nachweis:** [#15](https://github.com/m411s/Chlaemmerli/pull/15), Tests `Models_ExplainsAnUnexpectedAnswer`, `Models_ExplainsABrokenConnection` und `SettingsWindow_SurvivesAnUnexpectedAnswer`. Ohne die Korrektur schlagen sie fehl.

## Vorhandene Schutzmassnahmen

- **Update von GitHub:** Suche nur über HTTPS an einer festen Adresse, Paket-Links nur mit HTTPS. Ohne passende SHA-256-Prüfsumme bleibt die alte Programmdatei. Aus Archiven schreibt die App nur festgelegte Einträge an festgelegte Orte, Pfade aus dem Archiv übernimmt sie nicht. Ältere Versionen bietet sie nicht an.
- **Bestätigung:** Updates und Modelle kommen erst nach einem Klick.
- **Team-Tipps:** `tips.json` enthält nur Text mit begrenzter Länge. Links oder Befehle führt Chlämmerli daraus nicht aus.
- **Standardmodell:** Chlämmerli behält es nur mit der im Code festgelegten SHA-256-Prüfsumme, beim Download und beim Kopieren aus dem Team-Ordner.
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
| 2026-12-23 | Änderungen und Befunde nachgeprüft, Version 0.18.0 | `a411312` |
