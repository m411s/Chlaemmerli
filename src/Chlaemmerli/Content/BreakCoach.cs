namespace Chlaemmerli.Content;

/// <summary>
/// Erinnert nach zwei Stunden ohne Pause ans Aufstehen und fasst nach: Wer «Noch 15 Minuten» wählt, hört nach 15 Minuten
/// wieder von Chlämmerli, mit jedem Mal etwas eindringlicher. Wer «Bin schon weg» sagt und trotzdem weiterarbeitet, wird
/// einmal ertappt. Eine echte Pause (zehn Minuten ohne Eingabe) beendet das Nachfassen.
/// </summary>
internal sealed class BreakCoach(Random random)
{
    internal static readonly TimeSpan BreakAfter = TimeSpan.FromHours(2);
    internal static readonly TimeSpan SnoozeTime = TimeSpan.FromMinutes(15);

    internal const string SnoozeLabel = "Noch 15 Minuten";
    internal const string LeaveLabel = "Bin schon weg";

    private DateTime? lastReminder;
    private DateTime? followUpAt;
    private int snoozes;

    /// <summary>Gibt die Nachricht zurück, die jetzt fällig ist, oder null.</summary>
    /// <param name="activeSince">Seit wann ohne Pause gearbeitet wird. Null = gerade Pause oder unbekannt (Linux).</param>
    internal Message? Check(DateTime now, DateTime? activeSince)
    {
        if (activeSince is null || activeSince > lastReminder)
        {
            // Pause gemacht: nicht mehr nachfassen.
            followUpAt = null;
            snoozes = 0;
            if (activeSince is null)
                return null;
        }
        if (followUpAt is { } due)
        {
            if (now < due)
                return null;
            followUpAt = null;
            return snoozes > 0 ? Snoozed[Math.Min(snoozes, Snoozed.Length) - 1].Pick(random) : OneOf(StillHere);
        }
        if (now - activeSince < BreakAfter || now - lastReminder < BreakAfter)
            return null;
        lastReminder = now;
        // Ohne «Noch 15 Minuten» schaut Chlämmerli einmal nach, ob wirklich Pause ist.
        followUpAt = now + SnoozeTime;
        snoozes = 0;
        return OneOf(Reminders);
    }

    /// <summary>«Noch 15 Minuten»: Chlämmerli meldet sich nach 15 Minuten wieder.</summary>
    internal void Snooze(DateTime now)
    {
        snoozes++;
        followUpAt = now + SnoozeTime;
    }

    private Message OneOf(Message[] messages) => messages[random.Next(messages.Length)];

    /// <summary>Alle Texte, für die Tests.</summary>
    internal static IEnumerable<Message> AllMessages => [.. Reminders, .. StillHere, .. Snoozed.SelectMany(s => s.Messages)];

    private static readonly Message[] Reminders =
    [
        new(MessageKind.Tip, "Zeit für eine Pause", "Du arbeitest seit über zwei Stunden durch. Ich bin nur eine Büroklammer, aber selbst ich muss mich ab und zu strecken. Mach mit!"),
        new(MessageKind.Joke, "Pausen-Alarm", "Zwei Stunden ohne Pause. Dein Stuhl hat sich bei mir beschwert: Er möchte auch mal kurz allein sein."),
        new(MessageKind.Tip, "Kurzer Systemcheck", "Augen: trocken. Rücken: krumm. Kaffeetasse: leer. Empfehlung: zehn Minuten Pause. Ich halte hier so lange die Stellung."),
        new(MessageKind.Tip, "Blinzel-Rückstand", "Du hast seit zwei Stunden kaum geblinzelt. Ich auch nicht, aber ich bin aus Draht. Schau mal kurz aus dem Fenster, möglichst weit weg."),
        new(MessageKind.Saying, "Dein Code braucht Abstand", "Manche Bugs verstecken sich nur, solange du hinschaust. Geh kurz weg, dann werden sie übermütig und zeigen sich."),
        new(MessageKind.Saying, "Pausen-Weisheit", "Die besten Ideen kommen nicht vor dem Bildschirm, sondern auf dem Weg zur Kaffeemaschine. Wissenschaftlich nicht belegt, aber gefühlt wahr."),
        new(MessageKind.Joke, "Garbage Collection", "Auch Köpfe brauchen ab und zu eine Garbage Collection. Zehn Minuten weg vom Bildschirm geben erstaunlich viel Speicher frei."),
        new(MessageKind.Tip, "Wasserstand niedrig", "Wann hast du zuletzt etwas getrunken? Kaffee zählt nur halb. Hol dir ein Glas Wasser, ich passe so lange auf deine Tabs auf."),
        new(MessageKind.Joke, "Timeout", "Zwei Stunden am Stück: Jeder HTTP-Request hätte längst ein Timeout bekommen. Gönn dir auch eins."),
        new(MessageKind.Tip, "Augen auf, Augen zu", "Zwei Stunden Bildschirm. Schau 20 Sekunden lang etwas an, das mindestens sechs Meter weg ist. Der Bildschirm zählt nicht, auch wenn er gross ist.")
    ];

    /// <summary>Nach «Bin schon weg» (oder ohne Antwort) und trotzdem weitergearbeitet.</summary>
    private static readonly Message[] StillHere =
    [
        new(MessageKind.Joke, "Du bist ja noch da", "Du wolltest doch Pause machen? Ich sehe dich tippen. Ich habe zwar keine Brille, aber so viel sehe ich auch."),
        new(MessageKind.Joke, "Erwischt!", "Die Maus bewegt sich noch. Entweder machst du keine Pause, oder deine Katze programmiert gerade. Beides bedenklich."),
        new(MessageKind.Tip, "Kleine Erinnerung", "Das mit der Pause war ernst gemeint. Fünf Minuten reichen schon. Der Code wartet auf dich, versprochen.")
    ];

    /// <summary>Nach dem ersten, zweiten und ab dem dritten «Noch 15 Minuten».</summary>
    private static readonly MessagePool[] Snoozed =
    [
        new([
            new(MessageKind.Tip, "Die 15 Minuten sind um", "Ich habe mitgezählt. Die 15 Minuten sind vorbei. Zeit, dich zu strecken. Schau, ich mache es dir vor."),
            new(MessageKind.Joke, "Ding-dong!", "Dein Pausen-Wecker klingelt. Ich bin der Wecker. Schlummern geht noch, aber ich merke mir das.")
        ]),
        new([
            new(MessageKind.Tip, "Schon wieder ich", "Noch einmal 15 Minuten? Ich bin geduldig, aber dein Rücken ist es nicht. Steh kurz auf und beweg dich."),
            new(MessageKind.Joke, "Verhandlungssache", "Halbe Stunde zusätzlich, das ist schon fast ein Meeting. Und nach einem Meeting braucht jeder eine Pause.")
        ]),
        new([
            new(MessageKind.Joke, "Ticket eröffnet", "Ich habe ein Ticket erfasst: «Benutzer macht keine Pause». Priorität hoch, zugewiesen an dich. Lösung: aufstehen."),
            new(MessageKind.Joke, "Snooze-Rekord", "So oft hat noch kaum jemand «Noch 15 Minuten» gedrückt. Die Kaffeemaschine fragt schon, ob du noch lebst."),
            new(MessageKind.Saying, "Letzter Versuch", "Ich habe es mit Freundlichkeit versucht, dann mit Humor. Jetzt bleibt nur noch Hartnäckigkeit. Pause. Bitte. Jetzt.")
        ])
    ];

    private sealed record MessagePool(Message[] Messages)
    {
        public Message Pick(Random random) => Messages[random.Next(Messages.Length)];
    }
}
