using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chlaemmerli.Content;

/// <summary>Sprache von Oberfläche und Nachrichten. Neue Sprachen kommen ans Ende, der Name steht in settings.json.</summary>
public enum Dialect
{
    Hochdeutsch,
    Baerndutsch,
    Seislerdutsch,
    English
}

/// <summary>
/// Übersetzt Texte in die gewählte Sprache. Der hochdeutsche Text ist zugleich der Schlüssel: Im Code und in den
/// Fenstern steht Hochdeutsch, Mundarten und Englisch stehen daneben in <c>Mundart.json</c>. Fehlt eine Übersetzung, bleibt der
/// hochdeutsche Text. Der Schlüssel für «Nicht mehr zeigen» ist immer der hochdeutsche Text, damit ein Wechsel der
/// Sprache nichts wieder einblendet.
/// </summary>
internal static class Texts
{
    /// <summary>Die Namen stehen in der jeweiligen Sprache, damit jeder seine findet.</summary>
    internal static IReadOnlyList<(Dialect Dialect, string Name)> Choices { get; } =
    [
        (Dialect.Hochdeutsch, "Hochdeutsch"),
        (Dialect.Baerndutsch, "Bärndütsch"),
        (Dialect.Seislerdutsch, "Seislerdütsch"),
        (Dialect.English, "English")
    ];

    /// <summary>Vorgabe für neue Einstellungen: Hochdeutsch auf einem deutschsprachigen System, sonst Englisch.</summary>
    internal static Dialect DefaultFor(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "de" ? Dialect.Hochdeutsch : Dialect.English;

    private static Dialect current;
    private static readonly AsyncLocal<Dialect?> Scoped = new();

    /// <summary>Die gewählte Sprache. Tests können sie mit <see cref="Scope"/> nur für sich ändern.</summary>
    internal static Dialect Current => Scoped.Value ?? current;

    /// <summary>Die Sprache hat gewechselt: Fenster und Menüs übersetzen sich neu.</summary>
    internal static event EventHandler? Changed;

    internal static void Use(Dialect dialect)
    {
        if (!Enum.IsDefined(dialect))
            dialect = Dialect.Hochdeutsch;
        if (dialect == current)
            return;
        current = dialect;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Nur für Tests: eine Sprache für den laufenden Ablauf, ohne andere Tests zu stören.</summary>
    internal static IDisposable Scope(Dialect dialect)
    {
        var before = Scoped.Value;
        Scoped.Value = dialect;
        return new Restore(() => Scoped.Value = before);
    }

    /// <summary>Der Text in der gewählten Sprache.</summary>
    internal static string L(string german) => Translate(german, Current);

    /// <summary>Wie <see cref="string.Format(string, object?[])"/>, mit der Vorlage in der gewählten Sprache.</summary>
    internal static string F(string german, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, L(german), args);

    internal static string Translate(string german, Dialect dialect)
    {
        if (dialect == Dialect.Hochdeutsch || string.IsNullOrEmpty(german) || !ByGerman.Value.TryGetValue(german, out var entry))
            return german;
        var translated = dialect switch
        {
            Dialect.Baerndutsch => entry.Be,
            Dialect.Seislerdutsch => entry.Sense,
            Dialect.English => entry.En,
            _ => null
        };
        return string.IsNullOrEmpty(translated) ? german : translated;
    }

    /// <summary>Titel und Text einer Nachricht für die Anzeige. Team-Tipps bleiben, wie sie geschrieben wurden.</summary>
    internal static (string Title, string Text) Show(Message message) =>
        message.FromTeam ? (message.Title, message.Text) : (L(message.Title), L(message.Text));

    /// <summary>Alle Einträge aus Mundart.json, in der Reihenfolge der Datei.</summary>
    internal static IReadOnlyList<Entry> Entries => AllEntries.Value;

    internal sealed record Entry(
        [property: JsonPropertyName("de")] string De,
        [property: JsonPropertyName("be")] string? Be,
        [property: JsonPropertyName("sense")] string? Sense,
        [property: JsonPropertyName("en")] string? En);

    private static readonly Lazy<IReadOnlyList<Entry>> AllEntries = new(Load);

    private static readonly Lazy<Dictionary<string, Entry>> ByGerman = new(() =>
    {
        var map = new Dictionary<string, Entry>(StringComparer.Ordinal);
        foreach (var entry in Entries)
            map.TryAdd(entry.De, entry);
        return map;
    });

    private static IReadOnlyList<Entry> Load()
    {
        using var stream = typeof(Texts).Assembly.GetManifestResourceStream("Chlaemmerli.Mundart.json");
        if (stream is null)
            return [];
        var options = new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        return JsonSerializer.Deserialize<List<Entry>>(stream, options) ?? [];
    }

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
