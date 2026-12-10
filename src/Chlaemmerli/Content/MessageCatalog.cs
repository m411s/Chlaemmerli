namespace Chlaemmerli.Content;

/// <summary>Art einer Nachricht. In den Einstellungen lässt sich jede Art einzeln ein- und ausschalten.</summary>
public enum MessageKind
{
    Tip,
    Joke,
    Saying
}

/// <param name="FromTeam">Stammt aus der gemeinsamen <c>tips.json</c> des Teams.</param>
public sealed record Message(MessageKind Kind, string Title, string Text, bool FromTeam = false)
{
    /// <summary>Schlüssel für «Nicht mehr zeigen». Der Text ist stabil, auch wenn sich die Reihenfolge ändert.</summary>
    public string Key => Text;
}

/// <summary>Alle Tipps, Witze und Sprüche, die die Büroklammer kennt.</summary>
internal static class MessageCatalog
{
    internal static readonly Message Greeting =
        new(MessageKind.Tip, "Hallo!", "Es sieht so aus, als würdest du gerade Software entwickeln. Soll ich dir ab und zu ein paar Tipps geben?");

    internal static readonly IReadOnlyList<Message> All =
    [
        // ── Git ──
        Tip("Kleine Commits", "Ein Commit sollte genau eine Sache ändern. Dann lässt er sich einfach reviewen, zurücknehmen und per «git bisect» finden."),
        Tip("Commit-Nachrichten", "Schreib in die erste Zeile, was der Commit bewirkt, nicht was du getan hast. «Behebe Absturz beim Speichern» schlägt «Fix» um Längen."),
        Tip("git bisect", "Seit wann ist der Fehler da? «git bisect start», einen guten und einen schlechten Commit markieren – Git findet den Schuldigen per Binärsuche."),
        Tip("git reflog", "Commit verloren, Branch gelöscht, Rebase verbockt? «git reflog» zeigt, wo HEAD überall war. Fast nichts ist in Git wirklich weg."),
        Tip("git add -p", "Mit «git add -p» stellst du Änderungen stückweise bereit. So landen Debug-Ausgaben nicht aus Versehen im Commit."),
        Tip("git stash", "Schnell den Branch wechseln, aber die Arbeit ist halbfertig? «git stash» legt sie beiseite, «git stash pop» holt sie zurück."),
        Tip("Force-Push mit Sicherung", "Wenn schon Force-Push, dann mit «--force-with-lease». Das bricht ab, falls jemand anderes inzwischen gepusht hat."),
        Tip("git switch", "«git switch» wechselt Branches, «git restore» setzt Dateien zurück. Beides ist klarer als das vielseitige «git checkout»."),
        Tip("Wer war das?", "«git blame -w -C» ignoriert Leerzeichen und findet verschobenen Code. Danach ist es meistens man selbst."),
        Tip("Aufräumen vor dem Push", "Mit «git commit --fixup» und «git rebase --autosquash» bringst du Korrekturen in den richtigen Commit, bevor andere sie sehen."),
        Tip("git log -S", "«git log -S Suchtext» findet den Commit, der einen Text eingeführt oder entfernt hat. Ideal für «Wer hat diese Methode gelöscht?»."),
        Tip("git worktree", "Mit «git worktree add ../hotfix main» arbeitest du in einem zweiten Ordner an einem anderen Branch, ohne etwas zu stashen."),
        Tip(".gitignore", "bin, obj und .vs gehören in die .gitignore. «dotnet new gitignore» legt dir eine passende Vorlage an."),

        // ── Testen ──
        Tip("Erst rot, dann grün", "Schreib den Test für einen Bug, bevor du ihn behebst. Wenn er erst rot und dann grün wird, weisst du, dass er wirklich etwas prüft."),
        Tip("Ein Grund zum Scheitern", "Ein guter Unit-Test scheitert aus genau einem Grund. Sein Name sagt, welcher: «Speichern_OhneName_ZeigtFehler»."),
        Tip("Flaky Tests", "Ein Test, der manchmal scheitert, ist schlimmer als keiner – irgendwann ignoriert ihn jeder. Repariere ihn oder lösche ihn."),
        Tip("Zeit testbar machen", "Statt DateTime.Now direkt zu verwenden, gib einen TimeProvider hinein. Dann kannst du im Test die Zeit anhalten."),
        Tip("Testdaten", "Testdaten gehören in den Test. Wer im Test erst in einer Datenbank nachschauen muss, versteht ihn in einem Jahr nicht mehr."),
        Tip("Grenzfälle", "Null, leer, eins, viele, zu viele. Wer diese fünf Fälle testet, findet die meisten Fehler."),
        Tip("Arrange, Act, Assert", "Gliedere Tests in drei Teile: vorbereiten, ausführen, prüfen. Eine Leerzeile dazwischen macht jeden Test lesbarer."),
        Tip("Theory statt Kopie", "Fünf fast gleiche Tests? Mit [Theory] und [InlineData] wird daraus einer mit fünf Datenzeilen."),

        // ── Clean Code und Design ──
        Tip("Namen", "Ein guter Name spart einen Kommentar. Wenn du eine Variable erklären musst, benenne sie um."),
        Tip("Kommentare", "Kommentiere das Warum, nicht das Was. Was der Code tut, steht schon im Code."),
        Tip("Frühe Rückkehr", "Prüfe Sonderfälle am Anfang und kehre früh zurück. Das spart Einrückungsebenen und Nerven."),
        Tip("YAGNI", "You Aren't Gonna Need It: Bau nicht heute die Erweiterung, die vielleicht nächstes Jahr gebraucht wird."),
        Tip("Pfadfinder-Regel", "Hinterlasse den Code etwas sauberer, als du ihn vorgefunden hast. Kleine Schritte, jeden Tag."),
        Tip("Duplikate", "Dreimal das Gleiche? Jetzt lohnt sich eine Abstraktion. Bei zweimal ist Abwarten oft klüger."),
        Tip("Magische Zahlen", "Was bedeutet «86400»? Eine Konstante «SekundenProTag» oder TimeSpan.FromDays(1) erklärt sich selbst."),
        Tip("Fehler nicht verschlucken", "Ein leeres catch-Block versteckt Fehler, bis sie in Produktion auftauchen. Fang nur, was du wirklich behandeln kannst."),
        Tip("Unveränderlich", "Objekte, die sich nicht ändern, kann man gefahrlos teilen. In C# helfen «record» und «init»."),
        Tip("Kurze Methoden", "Passt eine Methode nicht mehr auf den Bildschirm, macht sie vermutlich zu viel. Zieh einen gut benannten Teil heraus."),
        Tip("Bool-Parameter", "«Speichern(true, false)» – was heisst das? Benannte Argumente oder ein enum machen den Aufruf verständlich."),

        // ── .NET und C# ──
        Tip("Nullable einschalten", "Mit <Nullable>enable</Nullable> findet der Compiler NullReferenceExceptions, bevor deine Benutzer es tun."),
        Tip("async bis oben", "Vermeide .Result und .Wait() auf Tasks. Das blockiert Threads und führt in UI-Apps schnell zum Deadlock."),
        Tip("CancellationToken", "Gib langen Operationen ein CancellationToken mit. Dann kann der Benutzer abbrechen, statt die App abzuschiessen."),
        Tip("using", "Was IDisposable ist, gehört in ein «using». Sonst bleiben Dateien gesperrt und Verbindungen offen."),
        Tip("StringBuilder", "Viele Strings in einer Schleife zusammensetzen? Ein StringBuilder spart Speicher und Zeit."),
        Tip("Pattern Matching", "«if (obj is Kunde { Aktiv: true } kunde)» prüft Typ und Eigenschaft in einem Schritt."),
        Tip("dotnet watch", "«dotnet watch» baut und startet neu, sobald du speicherst. Ideal für schnelle Experimente."),
        Tip("Warnungen ernst nehmen", "Mit <TreatWarningsAsErrors>true</TreatWarningsAsErrors> sammeln sich keine Warnungen mehr an, die niemand liest."),
        Tip("Collection Expressions", "Seit C# 12 schreibst du Listen kurz: «int[] zahlen = [1, 2, 3];». Das geht auch für List<T> und Spans."),
        Tip("Any statt Count", "«.Count() > 0» zählt alles durch. «.Any()» hört beim ersten Treffer auf."),
        Tip("Strukturiertes Logging", "Gib Log-Werte als Parameter mit, nicht als fertigen String. Dann kannst du später nach der Kunden-ID filtern, statt Text zu durchsuchen."),

        // ── Debugging ──
        Tip("Gummiente", "Erklär das Problem Zeile für Zeile einer Gummiente. Oder einer Büroklammer. Oft fällt die Lösung beim Erklären auf."),
        Tip("Bedingte Haltepunkte", "Ein Haltepunkt kann eine Bedingung haben, etwa «id == 4711». So musst du nicht 4710-mal F5 drücken."),
        Tip("Lies die Fehlermeldung", "Ganz. Bis zum Ende. Inklusive InnerException. Sie verrät öfter, als man denkt."),
        Tip("Reproduzieren", "Ein Fehler, den du nicht zuverlässig auslösen kannst, ist kaum zu beheben. Investiere zuerst in die Reproduktion."),
        Tip("Logs mit Kontext", "Ein Log-Eintrag «Fehler!» hilft niemandem. Schreib dazu, welcher Datensatz, welcher Benutzer, welcher Schritt."),
        Tip("Ausnahmen fangen", "In den Ausnahmeeinstellungen von Visual Studio kannst du bei jeder geworfenen Exception anhalten, auch wenn sie später gefangen wird."),
        Tip("Tracepoints", "Ein Haltepunkt mit Aktion schreibt eine Meldung ins Ausgabefenster, ohne anzuhalten. Debug-Ausgaben, die du nie aufräumen musst."),

        // ── Zusammenarbeit ──
        Tip("Code-Review", "Im Review geht es um den Code, nicht um die Person. «Was hältst du von …?» kommt besser an als «Das ist falsch»."),
        Tip("Kleine Pull Requests", "Ein Pull Request mit 50 Zeilen bekommt 10 Kommentare. Einer mit 500 Zeilen bekommt «Sieht gut aus»."),
        Tip("Dokumentation", "Die beste Dokumentation ist ein README, das beschreibt, wie man das Projekt baut, startet und testet."),
        Tip("Fragen", "Wenn du länger als 30 Minuten feststeckst, frag jemanden. Das ist kein Zeichen von Schwäche, sondern von Effizienz."),
        Tip("Automatisieren", "Was du dreimal von Hand gemacht hast, gehört in ein Skript. Beim vierten Mal dankst du dir selbst."),
        Tip("Pause", "Du sitzt schon lange dran? Steh auf, hol dir einen Kaffee. Die Lösung kommt oft auf dem Weg zur Kaffeemaschine."),
        Tip("Review in Ruhe", "Lies einen Pull Request zuerst ganz, bevor du kommentierst. Manche Frage beantwortet sich drei Dateien weiter unten."),
        Tip("Entscheidungen festhalten", "Warum habt ihr euch für diese Lösung entschieden? Ein paar Sätze im Repo ersparen später lange Diskussionen."),
        Tip("Tastenkürzel", "Strg+. schlägt in Visual Studio und VS Code Korrekturen vor: Usings ergänzen, Methode extrahieren, umbenennen."),
        Tip("Augen entspannen", "Die 20-20-20-Regel: Alle 20 Minuten für 20 Sekunden etwas anschauen, das 6 Meter weit weg ist. Deine Augen danken es dir."),

        // ── Sicherheit ──
        Tip("Keine Geheimnisse im Repo", "Passwörter und API-Schlüssel gehören nicht ins Repository. Nutze User Secrets, Umgebungsvariablen oder einen Key Vault."),
        Tip("SQL-Parameter", "Baue SQL nie mit String-Verkettung zusammen. Parameter schützen vor SQL-Injection und sind auch noch schneller."),
        Tip("Abhängigkeiten", "«dotnet list package --vulnerable» zeigt, ob deine NuGet-Pakete bekannte Sicherheitslücken haben."),
        Tip("Eingaben prüfen", "Alles, was von aussen kommt, ist verdächtig: Formulare, Dateien, URLs. Prüfe es, bevor du es verwendest."),
        Tip("HTTPS überall", "Auch im Firmennetz: Verbindungen ohne TLS kann jeder im gleichen Netz mitlesen."),

        // ── Witze ──
        Joke("Wusstest du schon?", "Es gibt 10 Arten von Menschen: Die, die Binär verstehen, und die, die es nicht tun."),
        Joke("Dunkelmodus", "Warum bevorzugen Entwickler den Dark Mode? Weil Licht Bugs anzieht."),
        Joke("Einkaufen", "Die Frau des Programmierers sagt: «Hol ein Brot. Wenn es Eier gibt, bring sechs.» Er kommt mit sechs Broten zurück."),
        Joke("Glühbirne", "Wie viele Programmierer braucht man, um eine Glühbirne zu wechseln? Keinen. Das ist ein Hardware-Problem."),
        Joke("Schwierige Dinge", "Die zwei schwierigsten Dinge in der Informatik: Cache-Invalidierung, Namensgebung und Off-by-one-Fehler."),
        Joke("Bar-Test", "Ein Tester geht in eine Bar. Bestellt 1 Bier. 0 Bier. 999999 Bier. -1 Bier. Eine Eidechse. Der erste Kunde fragt, wo das WC ist. Die Bar brennt ab."),
        Joke("Regex", "Du hast ein Problem und denkst: «Ich nehme einen regulären Ausdruck.» Jetzt hast du zwei Probleme."),
        Joke("Java-Brille", "Warum tragen Java-Entwickler Brillen? Weil sie nicht C# sehen."),
        Joke("Weihnachten", "Warum verwechseln Programmierer Halloween und Weihnachten? Weil OCT 31 gleich DEC 25 ist."),
        Joke("Unendlichkeit", "Ein Programmierer bleibt ewig unter der Dusche. Auf der Shampooflasche stand: Einschäumen, ausspülen, wiederholen."),
        Joke("Hunde", "Was sagt ein Programmierer zu seinem Hund? «Sitz. Platz. Commit.»"),
        Joke("Kaffee", "Ein Programmierer ist eine Maschine, die Kaffee in Code verwandelt. Ich bin eine Büroklammer, die Papier zusammenhält. Wir sind beide wichtig."),
        Joke("Debugging", "Debugging: Detektiv in einem Krimi sein, in dem man auch der Mörder ist."),
        Joke("Es läuft!", "Die zwei Phasen eines Bugs: «Das kann gar nicht passieren.» – «Wieso hat das je funktioniert?»"),
        Joke("Asynchron", "Ich würde dir einen Witz über UDP erzählen, aber du würdest ihn vielleicht nicht bekommen."),
        Joke("TCP", "Ich würde dir einen Witz über TCP erzählen. Hast du ihn bekommen? Ich erzähle ihn dir so lange, bis du ihn bekommst."),
        Joke("Null", "Ich wollte einen Witz über null erzählen, aber er hat keine Referenz."),
        Joke("Ein SQL-Statement", "Ein SQL-Statement geht in eine Bar, sieht zwei Tabellen und fragt: «Darf ich mich JOINen?»"),
        Joke("Rekursion", "Um Rekursion zu verstehen, musst du zuerst Rekursion verstehen."),
        Joke("Stack Overflow", "Mein Code funktioniert und ich weiss nicht warum. Mein Code funktioniert nicht und ich weiss nicht warum. Willkommen im Beruf."),
        Joke("Damals", "Früher war ich Assistent in Office. Heute halte ich Merges zusammen. Karriere ist, was man draus macht."),
        Joke("Schätzung", "Wie lange dauert das? Zwei Tage. Also zwei Wochen. Wahrscheinlich ein Sprint. Sagen wir: bis es fertig ist."),
        Joke("Works on my machine", "«Bei mir läuft's.» – «Gut, dann liefern wir deinen Rechner an den Kunden aus.»"),
        Joke("Git", "Ich habe einen Witz über Git, aber er hat einen Merge-Konflikt."),
        Joke("Hardware", "Hardware: der Teil des Computers, den man treten kann."),
        Joke("Off-by-one", "Ich habe dir zehn Witze über Off-by-one-Fehler mitgebracht. Das hier ist der elfte."),
        Joke("Das Glas", "Der Optimist: Das Glas ist halb voll. Der Pessimist: halb leer. Die Entwicklerin: Das Glas ist doppelt so gross wie nötig."),
        Joke("Meeting", "Dieses Meeting hätte eine E-Mail sein können. Diese E-Mail hätte ein Commit sein können. Dieser Commit hätte nie passieren dürfen."),
        Joke("Sprint", "Warum heisst es Sprint? Weil man am Ende genauso ausser Atem ist. Nur nicht so weit gekommen."),
        Joke("Büroklammer-Alltag", "Weisst du, was an meinem Job das Schwierigste ist? Man beachtet mich erst, wenn alles auseinanderfällt."),
        Joke("Passwort", "Mein Passwort musste mindestens acht Zeichen haben. Also habe ich «Schneewittchen und die sieben Zwerge» genommen."),
        Joke("Cloud", "Die Cloud ist nur der Computer von jemand anderem. Und der hat auch keine Lust, ihn neu zu starten."),
        Joke("Backup", "Es gibt zwei Arten von Menschen: die, die Backups machen, und die, die bald Backups machen werden."),
        Joke("Tabs oder Leerzeichen", "Tabs oder Leerzeichen? Ich bin neutral. Ich bin eine Büroklammer, ich halte beides zusammen."),
        Joke("Kein Bug", "Das ist kein Bug, das ist ein undokumentiertes Feature. Ab morgen steht es auch in der Doku."),
        Joke("Neustart", "Hast du es schon mit Aus- und wieder Einschalten versucht? Bei mir hilft das auch nach dem Mittagessen."),
        Joke("Schreibtisch", "Mein Schreibtisch ist wie ein Git-Repository: Jeder Stapel ist ein Branch, und gemergt wird nie."),
        Joke("Produktion", "Testen in Produktion ist wie Bungee-Jumping: Man merkt sofort, ob das Seil gehalten hat."),
        Joke("Copy & Paste", "Code aus dem Internet kopieren ist völlig in Ordnung. Nur halt aus der Antwort, nicht aus der Frage."),

        // ── Sprüche ──
        Saying("Merge-Weisheit", "Ein Merge ohne Konflikte ist wie ein Montag ohne Meetings: selten, aber wunderschön."),
        Saying("Freitag", "Never deploy on Friday. Ausser du magst Wochenend-Bereitschaft."),
        Saying("Alte Regel", "Code wird viel öfter gelesen als geschrieben. Schreib für den Leser."),
        Saying("Knuth", "Vorzeitige Optimierung ist die Wurzel allen Übels. Erst messen, dann optimieren."),
        Saying("Zwei Hälften", "Die ersten 90 Prozent des Codes brauchen 90 Prozent der Zeit. Die restlichen 10 Prozent die anderen 90 Prozent."),
        Saying("Einfachheit", "Einfach ist nicht leicht. Aber einfacher Code ist leichter zu warten."),
        Saying("Legacy", "Legacy-Code ist Code, der Geld verdient. Behandle ihn mit Respekt – und mit Tests."),
        Saying("Wartung", "Schreib Code so, als würde ihn ein gewalttätiger Psychopath warten, der weiss, wo du wohnst."),
        Saying("Fertig?", "Fertig ist es nicht, wenn es kompiliert. Fertig ist es, wenn es getestet, reviewt und ausgeliefert ist."),
        Saying("Lösch-Freude", "Der beste Code ist der, den man löschen konnte."),
        Saying("Lernen", "Jeder Bug ist eine Lektion. Manche Lektionen wiederholt man allerdings gerne mehrmals."),
        Saying("Montagmorgen", "Ein guter Tag beginnt mit einem grünen Build."),
        Saying("Technische Schulden", "Technische Schulden sind wie Kreditkarten-Schulden: Die Zinsen kommen immer, und meistens im falschen Moment."),
        Saying("Ehrlich", "Kein Code ist schneller als kein Code."),
        Saying("Ein Wort unter uns", "Ich kann leider nicht programmieren. Ich bin nur eine Büroklammer. Aber ich glaube an dich!"),
        Saying("Murphy", "Alles, was schiefgehen kann, geht schief. Meistens während der Demo."),
        Saying("Für Menschen", "Code, den der Computer versteht, kann jeder schreiben. Die Kunst ist Code, den Menschen verstehen."),
        Saying("Kleine Schritte", "Wer in kleinen Schritten geht, kann jederzeit umkehren. Das gilt für Commits genauso wie für Bergtouren."),
        Saying("Zweimal messen", "Zweimal messen, einmal deployen."),
        Saying("Mut", "Mutige löschen Code. Weise haben vorher Tests geschrieben."),
        Saying("Bauchgefühl", "Fühlt sich ein Stück Code komisch an, ist es das meistens auch. Schau nochmals hin."),
        Saying("Perfekt", "Perfekt ist der Feind von fertig. Und fertig ist der beste Freund vom Feierabend."),
        Saying("Wissen teilen", "Wissen, das nur in einem Kopf steckt, geht mit diesem Kopf in die Ferien."),
        Saying("Später", "«Das räume ich später auf» ist der älteste TODO-Kommentar der Welt."),
        Saying("Teamarbeit", "Fehler machen ist menschlich. Sie bis in die Produktion zu bringen, schafft nur ein ganzes Team."),
        Saying("Zeitgefühl", "Zehn Minuten Build fühlen sich an wie eine Stunde. Eine Stunde Debugging fühlt sich an wie zehn Minuten."),
        Saying("Vertrauen", "Vertrauen ist gut, ein grüner Build ist besser."),
        Saying("Lebensmotto", "Halte zusammen, was zusammengehört. Mein Lebensmotto als Büroklammer – und nebenbei gutes Software-Design."),
    ];

    private static Message Tip(string title, string text) => new(MessageKind.Tip, title, text);
    private static Message Joke(string title, string text) => new(MessageKind.Joke, title, text);
    private static Message Saying(string title, string text) => new(MessageKind.Saying, title, text);
}

/// <summary>
/// Zieht zufällig Nachrichten der gewählten Arten, ohne sich zu wiederholen, bis alle einmal dran waren.
/// Die Quelle darf sich ändern (Team-Tipps); neue Nachrichten kommen ab der nächsten Runde dazu.
/// </summary>
internal sealed class MessageDeck(Func<IReadOnlyList<Message>> source, Random random)
{
    private readonly Queue<Message> pending = new();
    private Message? last;

    public MessageDeck(IReadOnlyList<Message> messages, Random random) : this(() => messages, random) { }

    public MessageDeck() : this(MessageCatalog.All, Random.Shared) { }

    /// <param name="allowed">Filter, etwa für Nachrichten, die jemand nicht mehr sehen will.</param>
    public Message? Next(IReadOnlySet<MessageKind> kinds, Func<Message, bool>? allowed = null)
    {
        if (kinds.Count == 0)
            return null;
        for (var round = 0; round < 2; round++)
        {
            while (pending.TryDequeue(out var candidate))
                if (kinds.Contains(candidate.Kind) && (allowed is null || allowed(candidate)))
                    return last = candidate;
            Shuffle();
        }
        return null;
    }

    /// <summary>Verwirft die laufende Runde, etwa wenn neue Team-Tipps da sind.</summary>
    public void Reset() => pending.Clear();

    private void Shuffle()
    {
        // Gleicher Text aus Katalog und Team-Datei nur einmal.
        var order = source().DistinctBy(m => m.Key).ToArray();
        random.Shuffle(order);
        // Nach dem Mischen nicht gleich wieder die letzte Nachricht zeigen.
        if (order.Length > 1 && ReferenceEquals(order[0], last))
            (order[0], order[^1]) = (order[^1], order[0]);
        foreach (var message in order)
            pending.Enqueue(message);
    }
}
