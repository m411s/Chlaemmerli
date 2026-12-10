namespace Chlaemmerli.Content;

/// <summary>Was Chlämmerli über die aktuelle Situation weiss.</summary>
/// <param name="Now">Lokale Zeit.</param>
/// <param name="ShownToday">Anlässe, die heute schon dran waren.</param>
internal sealed record ContextState(DateTime Now, IReadOnlySet<string> ShownToday);

/// <summary>
/// Nachrichten, die zur Tageszeit passen: Morgen, Mittag, Freitagnachmittag, Feierabend. Jeder Anlass kommt höchstens
/// einmal am Tag. Die Pausen-Erinnerung hat ihren eigenen Takt, siehe <see cref="BreakCoach"/>.
/// </summary>
internal static class ContextMessages
{
    internal static (string Key, Message Message)? Pick(ContextState state, Random random)
    {
        foreach (var (key, applies, messages) in Occasions)
            if (!state.ShownToday.Contains(key) && applies(state.Now))
                return (key, OneOf(random, messages));
        return null;
    }

    /// <summary>Begrüssung beim Start, passend zur Tageszeit.</summary>
    internal static Message Greeting(DateTime now) => now switch
    {
        { DayOfWeek: DayOfWeek.Monday, Hour: < 11 } =>
            new(MessageKind.Tip, "Guten Morgen!", "Neue Woche, neue Bugs. Soll ich dir ab und zu ein paar Tipps geben?"),
        { DayOfWeek: DayOfWeek.Friday, Hour: >= 14 } =>
            new(MessageKind.Tip, "Hallo!", "Freitagnachmittag und du startest noch Chlämmerli? Respekt. Ich halte dir den Rücken frei."),
        { Hour: < 11 } =>
            new(MessageKind.Tip, "Guten Morgen!", "Es sieht so aus, als würdest du gerade Software entwickeln. Soll ich dir ab und zu ein paar Tipps geben?"),
        { Hour: >= 18 } =>
            new(MessageKind.Tip, "Guten Abend!", "Noch eine Runde Code? Ich leiste dir Gesellschaft und gebe ab und zu einen Tipp."),
        _ => MessageCatalog.Greeting
    };

    /// <summary>Alle Texte, für die Tests: Anlässe und Begrüssungen zu jeder Tageszeit.</summary>
    internal static IEnumerable<Message> AllMessages =>
        Occasions.SelectMany(o => o.Messages)
            .Concat(new DateTime[]
            {
                new(2026, 11, 30, 9, 0, 0), // Montagmorgen
                new(2026, 12, 4, 15, 0, 0), // Freitagnachmittag
                new(2026, 12, 1, 8, 0, 0),
                new(2026, 12, 1, 20, 0, 0),
                new(2026, 12, 1, 14, 0, 0)
            }.Select(Greeting))
            .Distinct();

    private static Message OneOf(Random random, Message[] messages) => messages[random.Next(messages.Length)];

    private static readonly (string Key, Func<DateTime, bool> Applies, Message[] Messages)[] Occasions =
    [
        ("montag", now => now is { DayOfWeek: DayOfWeek.Monday, Hour: >= 8 and < 11 },
        [
            new(MessageKind.Saying, "Montag", "Montagmorgen: Erst die Pull Requests vom Freitag reviewen, dann Neues anfangen."),
            new(MessageKind.Joke, "Montag", "Ein Montag ohne Merge-Konflikt ist wie ein Einhorn: Alle reden davon, keiner hat es gesehen.")
        ]),
        ("morgen", now => now.Hour is >= 7 and < 10,
        [
            new(MessageKind.Tip, "Guter Start", "Bevor du loslegst: «git pull» und ein grüner Build ersparen dir den Ärger am Nachmittag."),
            new(MessageKind.Saying, "Morgenstund", "Morgenstund hat Gold im Mund. Und den frischesten Stand von Main.")
        ]),
        ("mittag", now => now.Hour == 12 || now is { Hour: 11, Minute: >= 45 },
        [
            new(MessageKind.Tip, "Mittagspause", "Es ist Mittag. Commit, Push, und dann ab zum Essen. Mit leerem Magen debuggt es sich schlecht."),
            new(MessageKind.Joke, "Mittagspause", "Warum gehen Entwickler so ungern essen? Weil sie Angst haben, dass der Build ohne sie grün wird.")
        ]),
        ("freitag", now => now is { DayOfWeek: DayOfWeek.Friday, Hour: >= 14 },
        [
            new(MessageKind.Saying, "Freitagnachmittag", "Freitagnachmittag. Du weisst, was das heisst: Heute wird nichts mehr deployt."),
            new(MessageKind.Joke, "Freitag", "Wer am Freitag um 16 Uhr deployt, plant offenbar ein spannendes Wochenende.")
        ]),
        ("feierabend", now => now.Hour >= 18 && now.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday),
        [
            new(MessageKind.Tip, "Feierabend?", "Schon spät. Schreib dir kurz auf, wo du stehst, und pushe deinen Branch. Morgen findest du so schneller rein."),
            new(MessageKind.Saying, "Feierabend", "Der Bug ist morgen auch noch da. Versprochen.")
        ]),
        ("wochenende", now => now.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday,
        [
            new(MessageKind.Saying, "Wochenende", "Programmieren am Wochenende? Dann aber nur zum Spass. Keine Tickets, keine Deadlines.")
        ])
    ];
}
