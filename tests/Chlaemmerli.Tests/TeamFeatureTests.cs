using Chlaemmerli.Content;
using Chlaemmerli.Settings;

namespace Chlaemmerli.Tests;

public sealed class TeamFeatureTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "chlaemmerli-tests-" + Guid.NewGuid().ToString("N"));

    public TeamFeatureTests() => Directory.CreateDirectory(directory);

    public void Dispose() => Directory.Delete(directory, recursive: true);

    // ── tips.json ──

    [Fact]
    public void Parse_ReadsKindsTitlesAndTexts()
    {
        var (messages, problems) = SharedTips.Parse("""
            {
              // Kommentare und Komma am Schluss sind erlaubt.
              "messages": [
                { "kind": "Tip", "title": "Build", "text": "Erst bauen, dann pushen." },
                { "Kind": "joke", "Title": "Witz", "Text": "Ein Witz." },
                { "title": "Ohne Art", "text": "Wird ein Tipp." },
              ]
            }
            """);
        Assert.Empty(problems);
        Assert.Equal([MessageKind.Tip, MessageKind.Joke, MessageKind.Tip], messages.Select(m => m.Kind));
        Assert.All(messages, m => Assert.True(m.FromTeam));
        Assert.Equal("Witz", messages[1].Title);
    }

    [Fact]
    public void Parse_SkipsInvalidEntriesAndReportsThem()
    {
        var tooLong = new string('x', MessageRules.MaxTextLength + 1);
        var (messages, problems) = SharedTips.Parse($$"""
            { "messages": [
                { "kind": "Rätsel", "title": "A", "text": "a" },
                { "title": "", "text": "b" },
                { "title": "C", "text": "{{tooLong}}" },
                42,
                { "title": "Gut", "text": "Bleibt." }
            ] }
            """);
        Assert.Equal("Gut", Assert.Single(messages).Title);
        Assert.Equal(4, problems.Count);
    }

    [Theory]
    [InlineData("kein json")]
    [InlineData("""{ "tips": [] }""")]
    public void Parse_BrokenFile_GivesNoMessages(string json)
    {
        var (messages, problems) = SharedTips.Parse(json);
        Assert.Empty(messages);
        Assert.Single(problems);
    }

    [Fact]
    public void SharedTips_ReloadsWhenTheFileChanges()
    {
        var path = Path.Combine(directory, SharedTips.FileName);
        var tips = new SharedTips(() => directory);
        tips.Refresh();
        Assert.Empty(tips.Messages);

        File.WriteAllText(path, """{ "messages": [ { "title": "Eins", "text": "1" } ] }""");
        tips.Refresh();
        Assert.Equal("Eins", Assert.Single(tips.Messages).Title);
        var revision = tips.Revision;

        tips.Refresh();
        Assert.Equal(revision, tips.Revision);

        File.WriteAllText(path, """{ "messages": [ { "title": "Zwei", "text": "2" }, { "title": "Drei", "text": "3" } ] }""");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));
        tips.Refresh();
        Assert.Equal(2, tips.Messages.Count);
        Assert.True(tips.Revision > revision);

        File.Delete(path);
        tips.Refresh();
        Assert.Empty(tips.Messages);
    }

    [Fact]
    public void SharedTips_WithoutFolder_IsEmpty()
    {
        var tips = new SharedTips(() => null);
        tips.Refresh();
        Assert.Empty(tips.Messages);
    }

    [Fact]
    public void ExampleTipsFile_IsValid()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "tips.example.json"));
        var (messages, problems) = SharedTips.Parse(json);
        Assert.Empty(problems);
        Assert.NotEmpty(messages);
        Assert.DoesNotContain(messages, m => m.Title.Contains('ß') || m.Text.Contains('ß'));
        Assert.Equal(messages.Count, messages.Select(m => m.Text).Distinct().Count());
    }

    // ── Stapel mit Team-Tipps und ausgeblendeten Nachrichten ──

    [Fact]
    public void Deck_SkipsHiddenMessages()
    {
        var a = new Message(MessageKind.Tip, "A", "a");
        var b = new Message(MessageKind.Tip, "B", "b");
        var deck = new MessageDeck([a, b], new Random(3));
        var kinds = new HashSet<MessageKind> { MessageKind.Tip };
        for (var i = 0; i < 20; i++)
            Assert.Same(b, deck.Next(kinds, m => m.Key != a.Key));
    }

    [Fact]
    public void Deck_AllHidden_ReturnsNull()
    {
        var deck = new MessageDeck([new Message(MessageKind.Tip, "A", "a")], new Random(3));
        Assert.Null(deck.Next(new HashSet<MessageKind> { MessageKind.Tip }, _ => false));
    }

    [Fact]
    public void Deck_PicksUpNewTeamTipsAfterReset()
    {
        List<Message> source = [new(MessageKind.Tip, "A", "a")];
        var deck = new MessageDeck(() => source, new Random(5));
        var kinds = new HashSet<MessageKind> { MessageKind.Tip };
        deck.Next(kinds);
        var team = new Message(MessageKind.Tip, "Team", "t", FromTeam: true);
        source = [.. source, team, new Message(MessageKind.Tip, "Doppelt", "a", FromTeam: true)];
        deck.Reset();
        var seen = Enumerable.Range(0, 2).Select(_ => deck.Next(kinds)).ToList();
        Assert.Contains(team, seen);
        Assert.Equal(2, seen.Distinct().Count()); // gleicher Text nur einmal
    }

    // ── Updates ──

    [Fact]
    public void FindNewer_PicksTheHighestVersionWithAPackage()
    {
        foreach (var version in new[] { "0.1.0", "0.2.0", "0.3.0", "latest", "0.10.0-beta" })
            Directory.CreateDirectory(Path.Combine(directory, version));
        File.WriteAllText(Path.Combine(directory, "0.1.0", "Chlaemmerli.exe"), "");
        File.WriteAllText(Path.Combine(directory, "0.2.0", "Chlaemmerli.exe"), "");
        // 0.3.0 ohne Paket (Deploy läuft noch) zählt nicht.

        var update = UpdateCheck.FindNewer(directory, new Version(0, 1, 3), "Chlaemmerli.exe");
        Assert.NotNull(update);
        Assert.Equal(new Version(0, 2, 0), update.Version);
        Assert.Equal(Path.Combine(directory, "0.2.0", "Chlaemmerli.exe"), update.ExecutablePath);

        Assert.Null(UpdateCheck.FindNewer(directory, new Version(0, 2, 0), "Chlaemmerli.exe"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"Z:\gibt\es\nicht")]
    public void FindNewer_WithoutFolder_ReturnsNull(string? folder) =>
        Assert.Null(UpdateCheck.FindNewer(folder, new Version(0, 1, 0)));

    // ── Kontext-Nachrichten ──

    private static readonly DateTime Tuesday = new(2026, 12, 1);
    private static readonly HashSet<string> None = [];

    [Theory]
    [InlineData(2026, 11, 30, 9, "montag")]
    [InlineData(2026, 12, 1, 8, "morgen")]
    [InlineData(2026, 12, 1, 12, "mittag")]
    [InlineData(2026, 12, 4, 15, "freitag")]
    [InlineData(2026, 12, 1, 19, "feierabend")]
    [InlineData(2026, 12, 5, 10, "wochenende")]
    public void Context_PicksTheOccasion(int year, int month, int day, int hour, string key)
    {
        var state = new ContextState(new DateTime(year, month, day, hour, 0, 0), None);
        Assert.Equal(key, ContextMessages.Pick(state, new Random(1))?.Key);
    }

    [Fact]
    public void Context_ShowsEachOccasionOncePerDay()
    {
        var state = new ContextState(Tuesday.AddHours(12), new HashSet<string> { "mittag" });
        Assert.Null(ContextMessages.Pick(state, new Random(1)));
    }

    [Fact]
    public void Context_NothingInTheAfternoon() =>
        Assert.Null(ContextMessages.Pick(new ContextState(Tuesday.AddHours(15), None), new Random(1)));

    [Fact]
    public void Context_GreetingDependsOnTheTime()
    {
        Assert.Equal("Guten Morgen!", ContextMessages.Greeting(Tuesday.AddHours(8)).Title);
        Assert.Equal("Guten Abend!", ContextMessages.Greeting(Tuesday.AddHours(20)).Title);
        Assert.Equal(MessageCatalog.Greeting, ContextMessages.Greeting(Tuesday.AddHours(14)));
    }

    [Fact]
    public void Context_MessagesFitIntoTheBubble()
    {
        var times = Enumerable.Range(0, 7 * 24).Select(h => new DateTime(2026, 11, 30).AddHours(h));
        foreach (var now in times)
        {
            var greeting = ContextMessages.Greeting(now);
            Assert.Null(MessageRules.Check(greeting.Title, greeting.Text));
            for (var seed = 0; seed < 5; seed++)
                if (ContextMessages.Pick(new ContextState(now, None), new Random(seed)) is { } pick)
                    Assert.Null(MessageRules.Check(pick.Message.Title, pick.Message.Text));
        }
    }

    // ── Pause ──

    [Fact]
    public void Pause_LabelDescribesTheEnd()
    {
        var now = DateTime.Today.AddHours(10).ToUniversalTime();
        Assert.Equal("", App.PauseLabel(null, now));
        Assert.Equal("", App.PauseLabel(now.AddMinutes(-1), now));
        Assert.Equal("bis auf Weiteres", App.PauseLabel(DateTime.MaxValue, now));
        Assert.Equal("bis 11:00", App.PauseLabel(now.AddHours(1), now));
        Assert.Equal("bis morgen 07:00", App.PauseLabel(DateTime.Today.AddDays(1).AddHours(7).ToUniversalTime(), now));
    }

    [Fact]
    public void Pause_IsPausedUntilTheGivenTime()
    {
        var now = DateTime.UtcNow;
        Assert.False(new AppSettings().IsPaused(now));
        Assert.True(new AppSettings { PausedUntil = now.AddMinutes(5) }.IsPaused(now));
        Assert.False(new AppSettings { PausedUntil = now.AddMinutes(-5) }.IsPaused(now));
        Assert.True(new AppSettings { PausedUntil = DateTime.MaxValue }.IsPaused(now));
    }
}
