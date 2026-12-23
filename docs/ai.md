# Chlämmerli AI (Prototyp)

«Frag Chlämmerli …» im Tray-Menü, im Kontextmenü der Büroklammer oder als Link unter einer von Hand geöffneten Nachricht (Klick aufs Tray-Symbol, auf die Figur, «Noch ein Tipp») öffnet eine Blase mit Eingabefeld. Die Antwort kommt von einem kleinen Sprachmodell, das nur auf dem eigenen Rechner läuft. Nichts geht ins Internet. Wer schon einen eigenen Server mit einem grösseren Modell hat, kann stattdessen diesen fragen (siehe [Eigener Server](#eigener-server)).

## So funktioniert es

| Teil | Wo |
| --- | --- |
| Laufzeit | [LLamaSharp](https://github.com/SciSharp/LLamaSharp) 0.30.0 (llama.cpp), nur CPU. Die nativen Bibliotheken für Windows bzw. Linux stecken als ZIP in der App und werden beim ersten Gebrauch nach `%LOCALAPPDATA%\Chlaemmerli\ai\llama-<Prüfsumme>` entpackt (unter Linux `~/.local/share/Chlaemmerli/ai`). Der Ordner heisst nach der SHA-256-Prüfsumme der ZIP, weil LLamaSharp keine Assembly-Version hat. Ordner früherer Versionen löscht Chlämmerli, sobald sie nicht mehr geladen sind. Chlämmerli wählt die beste AVX-Stufe des Prozessors. |
| Modell | Eine `.gguf`-Datei im Team-Ordner unter `ai\`. Beim Öffnen von «Frag Chlämmerli» fragt Chlämmerli, ob es sie nach `%LOCALAPPDATA%\Chlaemmerli\ai\models` kopieren darf (**Kopieren (1.0 GB)** / **Später**), und prüft vorher den freien Platz. Heisst die Datei wie das Standardmodell (`qwen2.5-1.5b-instruct-q4_k_m.gguf`), muss auch die SHA-256-Prüfsumme stimmen, sonst behält Chlämmerli sie nicht. Bei jedem anderen Modell steht in der Blase, dass Chlämmerli es nicht prüfen kann. Schliessen der Blase bricht das Kopieren ab. Liegt im Team-Ordner später ein anderes Modell, fragt Chlämmerli wieder. Wer **Später** wählt und schon ein altes Modell hat, wird bis zum nächsten Start nicht mehr gefragt. Ohne Modell im Team-Ordner (kein Team-Ordner, Freigabe nicht erreichbar) bietet Chlämmerli **Herunterladen (1.0 GB)** an: dieselbe Datei direkt von [Hugging Face](https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF). Chlämmerli behält sie nur, wenn Grösse und SHA-256 stimmen (fest in [ModelSource.cs](../src/Chlaemmerli/Ai/ModelSource.cs)). Kommt eine Minute lang nichts an, bricht es ab. |
| Gespräch | Systemanweisung plus die letzten drei Fragen und Antworten. «Frag Chlämmerli …» beginnt ein neues Gespräch. Höchstens 160 Tokens pro Antwort. |
| Speicher | Geladen braucht das Modell rund 1.5 GB Arbeitsspeicher. Nach 10 Minuten ohne Frage gibt Chlämmerli es frei. |
| Code | [src/Chlaemmerli/Ai](../src/Chlaemmerli/Ai) |

Ausschalten lässt sich das unter **Einstellungen → Chlämmerli AI (Prototyp)**. Dann verschwindet «Frag Chlämmerli …» aus den Menüs.

## Eigener Server

Unter **Einstellungen → Chlämmerli AI → Eigener Server (OpenAI-kompatibel)** fragt Chlämmerli einen Server statt des eingebauten Modells. Es lädt dann kein Modell herunter und kopiert keins.

| Feld | Inhalt |
| --- | --- |
| Adresse | Basisadresse der OpenAI-Schnittstelle, etwa `http://localhost:1234/v1` (LM Studio) oder `http://localhost:11434/v1` (ollama). `localhost:1234` reicht, Chlämmerli ergänzt `http://` und `/v1`. Eine kopierte Adresse mit `/chat/completions` oder `/models` am Ende kürzt es. Bei `http://` zu einem anderen Rechner warnt das Fenster, dass die Verbindung nicht verschlüsselt ist. Adressen mit Benutzername und Passwort (`http://name:passwort@…`) nimmt es nicht an. Stehen sie schon in `settings.json`, entfernt Chlämmerli sie beim nächsten Start. |
| Modell | Modell-ID auf dem Server. **Verbindung testen** holt die Liste von `GET …/models` und trägt das erste ein, wenn das Feld leer ist. |
| API-Schlüssel | Nur falls der Server einen verlangt. Geht als `Authorization: Bearer …` mit. Bis und mit Version 0.14.0 steht er unverschlüsselt in `settings.json`. Ab Version 0.15.0 liegt er im Systemschlüsselbund. In `settings.json` steht nur eine Referenz. Beim ersten Start wird ein alter Schlüssel nach bestätigter Übernahme aus der Datei entfernt. Bei gesperrtem Schlüsselbund bleibt die bisherige Datei erhalten. Schlüsselbund entsperren und App neu starten. Unter Linux werden libsecret und ein Secret-Service-Dienst benötigt. |

Die Frage geht als `POST …/chat/completions` mit `stream: true`, dieselbe Systemanweisung und dieselben drei Fragen und Antworten wie beim eingebauten Modell. Chlämmerli zeigt die Antwort, während sie kommt, und schneidet sie nach 700 Zeichen ab (ungefähr die 160 Tokens des eingebauten Modells). Antwortet ein Server nicht gestreamt, nimmt es die ganze Antwort.

Denkende Modelle (Qwen3, Qwen3.5, Bonsai) überlegen sonst laut, bevor sie antworten. Chlämmerli bittet sie mit `chat_template_kwargs: {"enable_thinking": false}` darum, es zu lassen. Ein Server, der das Feld nicht kennt und mit 400 antwortet, bekommt die Frage nochmals ohne. Was ein Modell trotzdem denkt, landet nicht in der Blase: weder Text zwischen `<think>` und `</think>` noch die Felder `reasoning_content` (LM Studio) und `reasoning` (ollama). Damit das Denken die Antwort nicht abschneidet, erlaubt Chlämmerli 1024 Tokens.

Chlämmerli wechselt nie still zum eingebauten Modell. Fehlen Adresse oder Modell, ist der Server nicht erreichbar, verlangt er einen Schlüssel oder kennt er das Modell nicht, sagt es das in der Blase. Die Zeitgrenze bis zur ersten Antwort ist 2 Minuten, weil LM Studio und ollama ein Modell beim ersten Aufruf erst laden. Die Blase zeigt im Schild, welcher Server antwortet.

Code: [ServerBackend.cs](../src/Chlaemmerli/Ai/ServerBackend.cs). Die Tests in [ServerBackendTests.cs](../tests/Chlaemmerli.Tests/ServerBackendTests.cs) bauen den Server nach, einmal auch über ein echtes Socket mit gestreamten Stücken. Mit echtem LM Studio oder ollama ist es noch nicht ausprobiert.

Die Ternary-Bonsai-Modelle von PrismML im Format PQ2_0 laufen nur mit dem llama.cpp-Fork von PrismML, nicht mit dem eingebauten LLamaSharp. Über einen Server, der sie laden kann, funktionieren sie wie jedes andere Modell.

## Modell

Im Team-Ordner liegt `ai\qwen2.5-1.5b-instruct-q4_k_m.gguf` (1.0 GB, SHA-256 `6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e`) aus [Qwen/Qwen2.5-1.5B-Instruct-GGUF](https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF), Lizenz Apache 2.0.

Ein anderes Modell im GGUF-Format funktioniert ebenso: die alte Datei aus `ai\` entfernen und die neue hineinlegen. Chlämmerli nimmt die alphabetisch erste `.gguf`-Datei. Das Chat-Format liest LLamaSharp aus der Datei. Das kleinere `qwen2.5-0.5b-instruct-q4_k_m.gguf` (469 MB) aus [Qwen/Qwen2.5-0.5B-Instruct-GGUF](https://huggingface.co/Qwen/Qwen2.5-0.5B-Instruct-GGUF) war der erste Versuch (siehe unten).

## Erste Messungen

Auf dem Entwicklungsrechner (Windows, CPU, halbe Kernzahl), dieselben drei Fragen:

| | Qwen2.5 0.5B (469 MB) | Qwen2.5 1.5B (1.0 GB) |
| --- | --- | --- |
| Laden und erste Antwort | 2.6–8 s | 4.5 s |
| Weitere Antwort | 2–2.5 s | 1–3 s |
| «Was ist ein Merge-Konflikt?» | vage, erfundene Begriffe | im Kern richtig, kurz |
| «Und wie vermeide ich ihn?» | Unsinn | brauchbar, allgemein |
| «Wie benenne ich in C# eine private Methode?» | halb richtig | falsch |

Unter Linux (WSL, Ubuntu 24.04, gleicher Rechner) antwortet das 1.5B-Modell gleich gut: erste Antwort inklusive Laden 5–9 s, weitere 2–9 s (zwei Läufe, stark schwankend).

Das 1.5B-Modell ist klar besser und kaum langsamer, bleibt aber unzuverlässig. Für einfache Fragen reicht es, als Nachschlagewerk taugt es nicht. Deshalb steht in der Blase «Prototyp» und Chlämmerli sagt beim Öffnen, dass man prüfen soll.

## Testen

Die Tests laufen ohne Modell mit einer Attrappe. Mit echtem Modell:

```powershell
$env:CLIPPY_TEST_MODEL = 'C:\Pfad\zu\qwen2.5-1.5b-instruct-q4_k_m.gguf'
dotnet test .\tests\Chlaemmerli.Tests\Chlaemmerli.Tests.csproj --filter FullyQualifiedName~RealModel
```

Die Antworten mit Zeiten stehen danach in `tests\Chlaemmerli.Tests\bin\Debug\net11.0\ai-answer.txt`.

Unter Linux (etwa in WSL) ohne installiertes .NET: das Testprojekt eigenständig bauen und das Programm direkt starten.

```powershell
dotnet publish .\tests\Chlaemmerli.Tests\Chlaemmerli.Tests.csproj -r linux-x64 --self-contained -o .\dist\linux-tests
wsl -d Ubuntu -- bash -c "cd dist/linux-tests && chmod +x Chlaemmerli.Tests && ./Chlaemmerli.Tests -noColor"
```

## Offen

- Unter Linux braucht llama.cpp `libgomp.so.1` (OpenMP aus GCC, Paket `libgomp1`). Chlämmerli prüft das vor dem Laden und nennt den Installationsbefehl, statt mit «native library cannot be loaded» abzubrechen. Getestet unter WSL (Ubuntu 24.04): Die ganze Testsuite läuft für linux-x64 durch, auch mit dem echten Modell. Auf einem echten Linux-Desktop ist «Frag Chlämmerli» noch nicht ausprobiert.
- llama.cpp macht die App grösser: `Chlaemmerli.exe` um 9 MB (49 → 58 MB), die Linux-Pakete um 12 MB.
- Ob sich das lohnt, zeigt erst der Alltag. Mit einem grösseren Modell werden die Antworten besser, aber langsamer und speicherhungriger.
