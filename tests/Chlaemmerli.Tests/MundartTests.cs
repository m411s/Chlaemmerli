using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Chlaemmerli.Ai;
using Chlaemmerli.Content;
using Chlaemmerli.Settings;
using Chlaemmerli.Views;

namespace Chlaemmerli.Tests;

/// <summary>
/// Bärndütsch, Seislerdütsch und Englisch: Jeder hochdeutsche Text aus Code, Fenstern und Nachrichten braucht in
/// Mundart.json alle Übersetzungen, und jeder Eintrag dort muss noch gebraucht werden.
/// </summary>
/// <remarks>
/// Eigene Sammlung ohne Parallelität: Assistant_SwitchesLanguageWhileOpen stellt die Sprache für die ganze App um.
/// Liefe dabei ein anderer Test, sähe er Bärndütsch statt Hochdeutsch.
/// </remarks>
[Collection(nameof(GlobalLanguage))]
public partial class MundartTests
{
    private static readonly string SourceDirectory = FindSourceDirectory();

    [Fact]
    public void EveryTextHasAllTranslations()
    {
        var entries = Texts.Entries.ToDictionary(e => e.De);
        var missing = UsedTexts().Where(text => !entries.TryGetValue(text, out var entry)
                                                || string.IsNullOrWhiteSpace(entry.Be) || string.IsNullOrWhiteSpace(entry.Sense)
                                                || string.IsNullOrWhiteSpace(entry.En))
            .ToList();
        // Liste zum Nachtragen, im selben Format wie Mundart.json.
        var list = Path.Combine(AppContext.BaseDirectory, "mundart-missing.json");
        File.WriteAllText(list, JsonSerializer.Serialize(missing.Select(de => entries.TryGetValue(de, out var e) ? e : new Texts.Entry(de, "", "", "")),
            new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Assert.True(missing.Count == 0, $"{missing.Count} Texte ohne Übersetzung, siehe {list}:\n" + string.Join("\n", missing.Take(20)));
    }

    [Fact]
    public void EveryEntryIsStillUsed()
    {
        var used = UsedTexts().ToHashSet();
        var unused = Texts.Entries.Select(e => e.De).Where(de => !used.Contains(de)).ToList();
        Assert.True(unused.Count == 0, "Nicht mehr gebraucht (Text geändert?):\n" + string.Join("\n", unused));
        Assert.Equal(Texts.Entries.Count, Texts.Entries.Select(e => e.De).Distinct().Count());
    }

    [Fact]
    public void TranslationsKeepPlaceholdersAndRules()
    {
        foreach (var entry in Texts.Entries)
            foreach (var translated in new[] { entry.Be, entry.Sense, entry.En })
            {
                if (string.IsNullOrEmpty(translated))
                    continue;
                Assert.Equal(Placeholders(entry.De), Placeholders(translated));
                Assert.DoesNotContain("ß", translated);
                Assert.Equal(entry.De.StartsWith('_'), translated.StartsWith('_'));
                Assert.Equal(entry.De.Contains('\n'), translated.Contains('\n'));
            }
    }

    [Fact]
    public void MessagesFitIntoTheBubbleInEveryDialect()
    {
        foreach (var dialect in new[] { Dialect.Baerndutsch, Dialect.Seislerdutsch, Dialect.English })
            foreach (var message in AllMessages())
            {
                var title = Texts.Translate(message.Title, dialect);
                var text = Texts.Translate(message.Text, dialect);
                Assert.True(MessageRules.Check(title, text) is null, $"{dialect}: «{title}» ist zu lang ({MessageRules.Check(title, text)}).");
            }
    }

    [Fact]
    public void HochdeutschStaysAsWritten()
    {
        var message = MessageCatalog.All[0];
        Assert.Equal((message.Title, message.Text), Texts.Show(message));
        var team = new Message(MessageKind.Tip, "Pause", "Steh auf!", FromTeam: true);
        using (Texts.Scope(Dialect.Baerndutsch))
        {
            Assert.Equal(("Pause", "Steh auf!"), Texts.Show(team));
            Assert.NotEqual(message.Text, Texts.Show(message).Text);
        }
    }

    [Fact]
    public void Settings_RememberTheLanguage()
    {
        var path = Path.Combine(Path.GetTempPath(), $"chlaemmerli-lang-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SettingsStore(path);
            store.Save(new AppSettings { Language = Dialect.Seislerdutsch });
            Assert.Contains("\"Seislerdutsch\"", File.ReadAllText(path));
            Assert.Equal(Dialect.Seislerdutsch, store.Load().Language);
            Assert.Equal(Texts.DefaultFor(CultureInfo.CurrentUICulture), new AppSettings().Language);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("de-CH", Dialect.Hochdeutsch)]
    [InlineData("de-DE", Dialect.Hochdeutsch)]
    [InlineData("en-US", Dialect.English)]
    [InlineData("fr-CH", Dialect.English)]
    public void NewSettings_FollowTheSystemLanguage(string culture, Dialect expected) =>
        Assert.Equal(expected, Texts.DefaultFor(CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void AskChlaemmerli_AnswersInTheChosenLanguage()
    {
        Assert.Contains("Answer in English", AiAssistant.SystemPromptFor(Dialect.English));
        Assert.Equal(AiAssistant.SystemPrompt, AiAssistant.SystemPromptFor(Dialect.Baerndutsch));
        Assert.Equal(AiAssistant.SystemPrompt, AiAssistant.SystemPromptFor(Dialect.Hochdeutsch));
    }

    [Fact]
    public void English_IsInTheList() =>
        Assert.Contains((Dialect.English, "English"), Texts.Choices);

    [AvaloniaTheory]
    [InlineData(Dialect.Baerndutsch, "be")]
    [InlineData(Dialect.Seislerdutsch, "sense")]
    [InlineData(Dialect.English, "en")]
    public void Windows_SpeakTheDialect(Dialect dialect, string code)
    {
        using var _ = Texts.Scope(dialect);
        var settings = new SettingsWindow(new AppSettings { Language = dialect });
        settings.Show();
        Capture(settings, $"settings-{code}");
        Assert.Equal(Texts.Translate("Speichern", dialect), FindButton(settings, "Speichern")?.Content);
        Assert.Equal(dialect, Texts.Choices[settings.FindControl<ComboBox>("LanguageBox")!.SelectedIndex].Dialect);
        settings.Close();

        var assistant = new AssistantWindow { StartsAtTop = false };
        var message = MessageCatalog.All.First(m => m.Title == "Merge-Weisheit");
        assistant.Say(message, TimeSpan.Zero, canHide: true, offerAsk: true);
        Capture(assistant, $"assistant-{code}");
        Assert.Equal(Texts.Translate(message.Text, dialect), assistant.BubbleText);
        Assert.Equal(Texts.Translate("Noch ein Tipp", dialect), assistant.FindControl<Button>("NextTipButton")!.Content);
        assistant.Close();
    }

    [AvaloniaFact]
    public void Assistant_SwitchesLanguageWhileOpen()
    {
        var assistant = new AssistantWindow { StartsAtTop = false };
        var message = MessageCatalog.All.First(m => m.Title == "Merge-Weisheit");
        assistant.Say(message, TimeSpan.Zero);
        Assert.Equal(message.Text, assistant.BubbleText);
        try
        {
            Texts.Use(Dialect.Baerndutsch);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(Texts.Translate(message.Text, Dialect.Baerndutsch), assistant.BubbleText);
            Assert.Equal(Texts.Translate("Nicht mehr zeigen", Dialect.Baerndutsch), assistant.FindControl<Button>("HideTipButton")!.Content);
        }
        finally
        {
            Texts.Use(Dialect.Hochdeutsch);
            Dispatcher.UIThread.RunJobs();
        }
        Assert.Equal(message.Text, assistant.BubbleText);
        Assert.Equal("Nicht mehr zeigen", assistant.FindControl<Button>("HideTipButton")!.Content);
        assistant.Close();
    }

    // ── Texte einsammeln ──

    private static IEnumerable<Message> AllMessages() =>
        MessageCatalog.All.Append(MessageCatalog.Greeting).Concat(BreakCoach.AllMessages).Concat(ContextMessages.AllMessages);

    /// <summary>Alle hochdeutschen Texte, die Chlämmerli anzeigen kann.</summary>
    internal static IEnumerable<string> UsedTexts()
    {
        var texts = new List<string>();
        foreach (var message in AllMessages())
            texts.AddRange([message.Title, message.Text]);
        texts.AddRange(AppSettings.IntervalChoices.Select(c => c.Label));
        texts.AddRange([BreakCoach.SnoozeLabel, BreakCoach.LeaveLabel, App.AskIntro, App.AskIntroServer]);

        foreach (var file in Directory.EnumerateFiles(SourceDirectory, "*.cs", SearchOption.AllDirectories).Where(IsSource))
            texts.AddRange(CodeTexts(File.ReadAllText(file)));
        foreach (var file in Directory.EnumerateFiles(SourceDirectory, "*.axaml", SearchOption.AllDirectories).Where(IsSource))
            texts.AddRange(XamlTexts(File.ReadAllText(file)));
        return texts.Where(t => !string.IsNullOrWhiteSpace(t) && t.Any(char.IsLetter)).Distinct(StringComparer.Ordinal);
    }

    private static bool IsSource(string path) =>
        !Path.GetRelativePath(SourceDirectory, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(part => part is "bin" or "obj");

    /// <summary>Texte in Texts.L(…), Texts.F(…), TrayItem(…) und new Message(MessageKind.…, Titel, Text).</summary>
    internal static IEnumerable<string> CodeTexts(string code)
    {
        foreach (Match match in CallStart().Matches(code))
        {
            var position = match.Index + match.Length;
            foreach (var text in ArgumentTexts(code, ref position))
                yield return text;
            if (match.Value.StartsWith("MessageKind", StringComparison.Ordinal) && position < code.Length && code[position] == ',')
            {
                position++;
                foreach (var text in ArgumentTexts(code, ref position))
                    yield return text;
            }
        }
    }

    /// <summary>
    /// Liest ein Argument bis zum nächsten Komma oder zur schliessenden Klammer. Mit + verbundene Literale ergeben einen
    /// Text, die beiden Seiten von «? :» je einen eigenen.
    /// </summary>
    private static List<string> ArgumentTexts(string code, ref int position)
    {
        var texts = new List<string>();
        var current = new StringBuilder();
        var joining = false;
        var depth = 0;
        while (position < code.Length)
        {
            var c = code[position];
            if (c == '"')
            {
                var literal = ReadLiteral(code, ref position);
                if (!joining && current.Length > 0)
                {
                    texts.Add(current.ToString());
                    current.Clear();
                }
                current.Append(literal);
                joining = false;
                continue;
            }
            if (c is '(' or '[' or '{')
                depth++;
            else if (c is ')' or ']' or '}')
            {
                if (depth == 0)
                    break;
                depth--;
            }
            else if (c == ',' && depth == 0)
                break;
            else if (c == '+')
                joining = true;
            else if (!char.IsWhiteSpace(c))
                joining = joining && c == '+';
            position++;
        }
        if (current.Length > 0)
            texts.Add(current.ToString());
        return texts;
    }

    private static string ReadLiteral(string code, ref int position)
    {
        var text = new StringBuilder();
        position++; // "
        while (position < code.Length && code[position] != '"')
        {
            if (code[position] == '\\' && position + 1 < code.Length)
            {
                position++;
                text.Append(code[position] switch { 'n' => '\n', 't' => '\t', var other => other });
            }
            else
                text.Append(code[position]);
            position++;
        }
        position++; // "
        return text.ToString();
    }

    internal static IEnumerable<string> XamlTexts(string xaml) =>
        XamlAttribute().Matches(xaml).Select(m => System.Net.WebUtility.HtmlDecode(m.Groups[2].Value));

    [GeneratedRegex(@"\bTexts\.[LF]\(|\bTrayItem\(|MessageKind\.\w+,")]
    private static partial Regex CallStart();

    [GeneratedRegex(@"\s(Text|Content|Header|ToolTip\.Tip|PlaceholderText|Title)=""([^""{][^""]*)""")]
    private static partial Regex XamlAttribute();

    private static string Placeholders(string text) =>
        string.Join(",", Regex.Matches(text, @"\{\d+(:[^}]*)?\}").Select(m => m.Value).Order());

    /// <summary>Die Kopie des Quelltexts im Testverzeichnis (siehe Chlaemmerli.Tests.csproj).</summary>
    private static string FindSourceDirectory()
    {
        var copy = Path.Combine(AppContext.BaseDirectory, "source");
        return Directory.Exists(copy) ? copy : throw new DirectoryNotFoundException($"{copy} fehlt.");
    }

    private static Button? FindButton(Window window, string german) =>
        window.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => b.Content as string == Texts.L(german));

    private static void Capture(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Kein Frame gerendert.");
        var directory = Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(directory);
        frame.Save(Path.Combine(directory, name + ".png"), new PngBitmapEncoderOptions());
    }
}

/// <summary>Tests, die die Sprache der ganzen App umstellen, laufen allein.</summary>
[CollectionDefinition(nameof(GlobalLanguage), DisableParallelization = true)]
public sealed class GlobalLanguage;
