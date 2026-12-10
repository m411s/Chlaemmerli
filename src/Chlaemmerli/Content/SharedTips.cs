using System.Text.Json;

namespace Chlaemmerli.Content;

/// <summary>Regeln, die jede Nachricht erfüllen muss, damit sie in die Sprechblase passt.</summary>
internal static class MessageRules
{
    internal const int MaxTitleLength = 40;
    internal const int MaxTextLength = 220;

    /// <summary>Fehlerbeschreibung, oder null wenn die Nachricht passt.</summary>
    internal static string? Check(string? title, string? text)
    {
        if (string.IsNullOrWhiteSpace(title))
            return "Titel fehlt";
        if (string.IsNullOrWhiteSpace(text))
            return "Text fehlt";
        if (title.Length > MaxTitleLength)
            return $"Titel länger als {MaxTitleLength} Zeichen";
        if (text.Length > MaxTextLength)
            return $"Text länger als {MaxTextLength} Zeichen";
        return null;
    }
}

/// <summary>
/// Tipps, Witze und Sprüche des Teams aus <c>tips.json</c> im Team-Ordner (Vorgabe: die Dateifreigabe).
/// <see cref="Refresh"/> liest die Datei neu, wenn sie sich geändert hat. Fehlt sie oder ist sie kaputt, bleibt der eingebaute Katalog.
/// Die App ruft <see cref="Refresh"/> im Hintergrund auf, damit ein hängendes Netzlaufwerk die Oberfläche nicht blockiert.
/// </summary>
internal sealed class SharedTips(Func<string?> directory)
{
    internal const string FileName = "tips.json";

    private string? loadedPath;
    private DateTime loadedWriteTime;
    private volatile IReadOnlyList<Message> messages = [];
    private volatile int revision;
    private int refreshing;

    /// <summary>Erhöht sich bei jeder neu gelesenen Datei, damit der Stapel neu gemischt werden kann.</summary>
    public int Revision => revision;

    /// <summary>Stand des letzten <see cref="Refresh"/>.</summary>
    public IReadOnlyList<Message> Messages => messages;

    /// <summary>Liest <c>tips.json</c> neu, falls sie sich geändert hat. Läuft schon ein Aufruf, kehrt er sofort zurück.</summary>
    public void Refresh()
    {
        if (Interlocked.Exchange(ref refreshing, 1) == 1)
            return;
        try
        {
            RefreshCore();
        }
        finally
        {
            Volatile.Write(ref refreshing, 0);
        }
    }

    private void RefreshCore()
    {
        var folder = directory();
        var path = string.IsNullOrWhiteSpace(folder) ? null : Path.Combine(folder, FileName);
        try
        {
            if (path is null || !File.Exists(path))
            {
                Replace(null, default, []);
                return;
            }
            var writeTime = File.GetLastWriteTimeUtc(path);
            if (path == loadedPath && writeTime == loadedWriteTime)
                return;
            var (parsed, problems) = Parse(File.ReadAllText(path));
            foreach (var problem in problems)
                Diagnostics.Write("Team-Tipps", $"{path}: {problem}");
            Replace(path, writeTime, parsed);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Netzlaufwerk weg: die zuletzt gelesenen Tipps behalten.
            Diagnostics.Write("Team-Tipps", error.Message);
        }
    }

    private void Replace(string? path, DateTime writeTime, IReadOnlyList<Message> value)
    {
        if (path == loadedPath && writeTime == loadedWriteTime)
            return;
        loadedPath = path;
        loadedWriteTime = writeTime;
        messages = value;
        revision++;
    }

    /// <summary>
    /// Format: <c>{ "messages": [ { "kind": "Tip" | "Joke" | "Saying", "title": "…", "text": "…" } ] }</c>.
    /// Ungültige Einträge werden übersprungen und gemeldet.
    /// </summary>
    internal static (IReadOnlyList<Message> Messages, IReadOnlyList<string> Problems) Parse(string json)
    {
        var result = new List<Message>();
        var problems = new List<string>();
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip
            });
            if (!document.RootElement.TryGetProperty("messages", out var list) || list.ValueKind != JsonValueKind.Array)
                return (result, ["Liste «messages» fehlt"]);

            var index = 0;
            foreach (var item in list.EnumerateArray())
            {
                index++;
                if (item.ValueKind != JsonValueKind.Object)
                {
                    problems.Add($"Eintrag {index}: kein Objekt");
                    continue;
                }
                var kindText = Text(item, "kind") ?? nameof(MessageKind.Tip);
                if (!Enum.TryParse<MessageKind>(kindText, ignoreCase: true, out var kind) || !Enum.IsDefined(kind))
                {
                    problems.Add($"Eintrag {index}: unbekannte Art «{kindText}» (erlaubt: Tip, Joke, Saying)");
                    continue;
                }
                var title = Text(item, "title")?.Trim();
                var text = Text(item, "text")?.Trim();
                if (MessageRules.Check(title, text) is { } problem)
                {
                    problems.Add($"Eintrag {index}: {problem}");
                    continue;
                }
                result.Add(new Message(kind, title!, text!, FromTeam: true));
            }
        }
        catch (JsonException error)
        {
            problems.Add("Kein gültiges JSON: " + error.Message);
        }
        return (result, problems);
    }

    private static string? Text(JsonElement item, string name)
    {
        foreach (var property in item.EnumerateObject())
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.String)
                return property.Value.GetString();
        return null;
    }
}
