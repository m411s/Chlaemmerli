using Chlaemmerli.Content;

namespace Chlaemmerli.Tests;

public class MessageCatalogTests
{
    [Theory]
    [InlineData(MessageKind.Tip, 30)]
    [InlineData(MessageKind.Joke, 15)]
    [InlineData(MessageKind.Saying, 10)]
    public void Catalog_HasEnoughMessagesOfEachKind(MessageKind kind, int minimum) =>
        Assert.True(MessageCatalog.All.Count(m => m.Kind == kind) >= minimum);

    [Fact]
    public void Catalog_HasNoDuplicateTexts() =>
        Assert.Equal(MessageCatalog.All.Count, MessageCatalog.All.Select(m => m.Text).Distinct().Count());

    [Fact]
    public void Messages_FitIntoTheBubble()
    {
        foreach (var message in MessageCatalog.All.Append(MessageCatalog.Greeting))
        {
            Assert.False(string.IsNullOrWhiteSpace(message.Title));
            Assert.True(message.Title.Length <= 40, message.Title);
            Assert.True(message.Text.Length <= 220, message.Title);
        }
    }

    [Fact]
    public void Messages_UseSwissSpelling() =>
        Assert.DoesNotContain(MessageCatalog.All, m => m.Title.Contains('ß') || m.Text.Contains('ß'));

    [Fact]
    public void Deck_ShowsEveryMessageOnceBeforeRepeating()
    {
        var deck = new MessageDeck(MessageCatalog.All, new Random(42));
        var all = new HashSet<MessageKind>(Enum.GetValues<MessageKind>());
        var seen = Enumerable.Range(0, MessageCatalog.All.Count).Select(_ => deck.Next(all)).ToList();
        Assert.Equal(MessageCatalog.All.Count, seen.Distinct().Count());
    }

    [Fact]
    public void Deck_DoesNotRepeatTheLastMessageAcrossRounds()
    {
        var messages = new[] { new Message(MessageKind.Tip, "A", "a"), new Message(MessageKind.Tip, "B", "b") };
        var deck = new MessageDeck(messages, new Random(1));
        var kinds = new HashSet<MessageKind> { MessageKind.Tip };
        Message? previous = null;
        for (var i = 0; i < 50; i++)
        {
            var next = deck.Next(kinds);
            Assert.NotSame(previous, next);
            previous = next;
        }
    }

    [Fact]
    public void Deck_ReturnsOnlyRequestedKinds()
    {
        var deck = new MessageDeck(MessageCatalog.All, new Random(7));
        var jokes = new HashSet<MessageKind> { MessageKind.Joke };
        for (var i = 0; i < 100; i++)
            Assert.Equal(MessageKind.Joke, deck.Next(jokes)!.Kind);
    }

    [Fact]
    public void Deck_ReturnsNullWithoutKinds() =>
        Assert.Null(new MessageDeck().Next(new HashSet<MessageKind>()));
}
