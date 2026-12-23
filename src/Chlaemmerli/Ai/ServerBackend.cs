using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chlaemmerli.Settings;

namespace Chlaemmerli.Ai;

/// <summary>
/// Ein OpenAI-kompatibler Server für «Frag Chlämmerli», etwa LM Studio, ollama oder llama.cpp. <see cref="BaseUrl"/> endet
/// auf dem Pfad vor <c>/chat/completions</c>, meist <c>…/v1</c>.
/// </summary>
internal sealed record AiServer(Uri BaseUrl, string Model, string? ApiKey)
{
    /// <summary>Für Meldungen: nur Rechner und Port, ohne Pfad.</summary>
    public string Host => BaseUrl.IsDefaultPort ? BaseUrl.Host : $"{BaseUrl.Host}:{BaseUrl.Port}";

    /// <summary>Läuft der Server auf diesem Rechner? Dann verlassen die Fragen den Rechner nicht.</summary>
    public bool IsLocal => BaseUrl.IsLoopback;

    /// <summary>Gehen Fragen und API-Schlüssel unverschlüsselt durchs Netz?</summary>
    public static bool IsExposed(Uri url) => url.Scheme == Uri.UriSchemeHttp && !url.IsLoopback;

    /// <summary>
    /// Entfernt Zugangsdaten aus einer Adresse (<c>http://name:passwort@server</c>). Sie gehören nicht in
    /// <c>settings.json</c>, und der HttpClient schickt sie ohnehin nicht mit. Geht auch mit halb getippten Adressen.
    /// </summary>
    public static string? WithoutCredentials(string? text)
    {
        if (text is null)
            return null;
        var scheme = text.IndexOf("://", StringComparison.Ordinal);
        var start = scheme < 0 ? 0 : scheme + 3;
        // Ein @ im Pfad einer gültigen Adresse gehört nicht zu den Zugangsdaten. Ist die Adresse ungültig, könnte es
        // ein Passwort mit / sein, dann lieber zu viel entfernen.
        var valid = Uri.TryCreate(scheme < 0 ? "http://" + text : text, UriKind.Absolute, out _);
        var end = valid ? text.IndexOfAny(['/', '\\', '?', '#'], start) : -1;
        var at = (end < 0 ? text : text[..end]).LastIndexOf('@');
        return at < start ? text : text[..start] + text[(at + 1)..];
    }

    public static bool HasCredentials(string? text) => WithoutCredentials(text) != text;

    public static AiServer? Create(string? url, string? model, string? apiKey) =>
        TryParseUrl(url, out var baseUrl) && !string.IsNullOrWhiteSpace(model)
            ? new AiServer(baseUrl, model.Trim(), string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim())
            : null;

    /// <summary>
    /// Nimmt die Adresse so, wie man sie aus LM Studio oder ollama abschreibt: <c>localhost:1234</c> wird zu
    /// <c>http://localhost:1234/v1</c>, eine kopierte <c>…/v1/chat/completions</c> zu <c>…/v1</c>.
    /// </summary>
    public static bool TryParseUrl(string? text, out Uri url)
    {
        url = null!;
        text = text?.Trim();
        if (string.IsNullOrEmpty(text) || HasCredentials(text))
            return false;
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "http://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var parsed) || parsed.Scheme is not ("http" or "https") ||
            string.IsNullOrEmpty(parsed.Host) || !string.IsNullOrEmpty(parsed.Query) || !string.IsNullOrEmpty(parsed.Fragment))
            return false;
        var path = parsed.AbsolutePath.TrimEnd('/');
        foreach (var suffix in new[] { "/chat/completions", "/models" })
            if (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                path = path[..^suffix.Length];
        if (path.Length == 0)
            path = "/v1";
        url = new UriBuilder(parsed) { Path = path }.Uri;
        return true;
    }

    /// <summary>Adresse eines Endpunkts, etwa <c>chat/completions</c>.</summary>
    public Uri Endpoint(string relative) => new(BaseUrl.AbsoluteUri.TrimEnd('/') + "/" + relative);
}

/// <summary>
/// «Frag Chlämmerli» über einen OpenAI-kompatiblen Server. Die Antwort kommt gestreamt (Server-Sent Events). Was ein Modell
/// vorher «denkt» (<c>&lt;think&gt;</c>, <c>reasoning_content</c>), landet nicht in der Blase.
/// </summary>
internal sealed class ServerBackend(AiServer server, HttpClient? client = null) : IChatBackend
{
    /// <summary>Grosszügig, weil denkende Modelle die Tokens fürs Denken mitzählen. Die Blase begrenzt <see cref="MaxAnswerChars"/>.</summary>
    internal const int MaxTokens = 1024;

    /// <summary>Ungefähr so viel wie die 160 Tokens des eingebauten Modells.</summary>
    internal const int MaxAnswerChars = 700;

    private static readonly Lazy<HttpClient> SharedClient = new(() => CreateClient(TimeSpan.FromMinutes(2)));

    private readonly HttpClient http = client ?? SharedClient.Value;

    /// <summary>
    /// Bittet Qwen3 und Verwandte, nicht laut nachzudenken. Ein Server, der das Feld nicht kennt und mit 400 antwortet,
    /// bekommt die Frage nochmals ohne.
    /// </summary>
    private bool askWithoutThinking = true;

    public AiServer Server => server;

    internal static HttpClient CreateClient(TimeSpan timeout)
    {
        // Die Zeitgrenze gilt bis zu den Kopfzeilen der Antwort. Ein Server, der sein Modell erst laden muss, braucht etwas.
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Chlaemmerli", LocalInstall.CurrentVersion.ToString()));
        return http;
    }

    public async IAsyncEnumerable<string> GenerateAsync(IReadOnlyList<ChatTurn> conversation,
        [EnumeratorCancellation] CancellationToken cancellation)
    {
        using var response = await SendAsync(conversation, cancellation);
        var think = new ThinkFilter();
        var length = 0;
        await foreach (var piece in ReadPiecesAsync(response, cancellation))
        {
            var text = think.Push(piece);
            if (text.Length == 0)
                continue;
            if (length + text.Length >= MaxAnswerChars)
            {
                yield return text[..(MaxAnswerChars - length)];
                yield break; // Die Antwort schliessen bricht auch auf dem Server ab.
            }
            length += text.Length;
            yield return text;
        }
        var rest = think.Flush();
        if (rest.Length > 0)
            yield return rest[..Math.Min(rest.Length, MaxAnswerChars - length)];
    }

    private async Task<HttpResponseMessage> SendAsync(IReadOnlyList<ChatTurn> conversation, CancellationToken cancellation)
    {
        while (true)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, server.Endpoint("chat/completions"))
            {
                Content = new StringContent(RequestBody(server.Model, conversation, askWithoutThinking), Encoding.UTF8, "application/json")
            };
            Authorize(request);
            var response = await SendOrExplainAsync(http, server, request, cancellation);
            if (response.IsSuccessStatusCode)
                return response;
            var detail = await ErrorDetailAsync(response, cancellation);
            response.Dispose();
            if (response.StatusCode == HttpStatusCode.BadRequest && askWithoutThinking)
            {
                Diagnostics.Write("Chlämmerli AI", $"{server.Host} lehnt chat_template_kwargs ab ({detail}), frage ohne");
                askWithoutThinking = false;
                continue;
            }
            throw Explain(server, response.StatusCode, detail);
        }
    }

    internal static string RequestBody(string model, IReadOnlyList<ChatTurn> conversation, bool askWithoutThinking)
    {
        var messages = new JsonArray();
        foreach (var turn in conversation)
            messages.Add(new JsonObject { ["role"] = turn.Role.ToString().ToLowerInvariant(), ["content"] = turn.Text });
        var body = new JsonObject
        {
            ["model"] = model,
            ["messages"] = messages,
            ["stream"] = true,
            ["max_tokens"] = MaxTokens,
            ["temperature"] = 0.3,
            ["top_p"] = 0.9
        };
        if (askWithoutThinking)
            body["chat_template_kwargs"] = new JsonObject { ["enable_thinking"] = false };
        return body.ToJsonString();
    }

    /// <summary>Liest die Antwort als Server-Sent Events, oder als ganzes JSON, falls der Server nicht streamt.</summary>
    private static async IAsyncEnumerable<string> ReadPiecesAsync(HttpResponseMessage response,
        [EnumeratorCancellation] CancellationToken cancellation)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellation);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        if (response.Content.Headers.ContentType?.MediaType == "application/json")
        {
            var whole = await reader.ReadToEndAsync(cancellation);
            if (Text(Field(Field(First(Field(Parse(whole), "choices")), "message"), "content")) is { } content)
                yield return content;
            yield break;
        }
        while (await reader.ReadLineAsync(cancellation) is { } line)
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal))
                continue;
            var data = line[5..].Trim();
            if (data == "[DONE]")
                yield break;
            var json = Parse(data);
            if (Field(json, "error") is { } error)
                throw new AiUnavailableException(Texts.F("Der Server {0} meldet einen Fehler: {1}", Host(response), Message(error)));
            // Nur «content». Was ein Modell vorher denkt, steht in «reasoning_content» (LM Studio) oder «reasoning» (ollama).
            if (Text(Field(Field(First(Field(json, "choices")), "delta"), "content")) is { Length: > 0 } text)
                yield return text;
        }
    }

    private static string Host(HttpResponseMessage response) =>
        response.RequestMessage?.RequestUri is { } uri ? (uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}") : "?";

    private static JsonNode? Parse(string json)
    {
        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Message(JsonNode error) =>
        Text(Field(error, "message")) ?? Text(error) ?? error.ToJsonString();

    // Was der Server schickt, kann jede Form haben. Der Indexer von JsonNode wirft, wenn sie nicht passt (etwa «[]» statt
    // «{…}»), darum hier: passt es nicht, ist es null.

    private static JsonNode? Field(JsonNode? node, string name)
    {
        try
        {
            return node is JsonObject json && json.TryGetPropertyValue(name, out var value) ? value : null;
        }
        catch (ArgumentException)
        {
            return null; // Derselbe Name kommt doppelt vor.
        }
    }

    private static JsonNode? First(JsonNode? node) => node is JsonArray { Count: > 0 } array ? array[0] : null;

    private static string? Text(JsonNode? node)
    {
        try
        {
            return node?.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : null;
        }
        catch (InvalidOperationException)
        {
            return null; // Ungültiges Unicode, etwa ein halbes Ersatzzeichenpaar.
        }
    }

    private void Authorize(HttpRequestMessage request)
    {
        if (server.ApiKey is { } key)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
    }

    /// <summary>Die Modelle, die der Server anbietet (<c>GET …/models</c>), für «Verbindung testen».</summary>
    public static async Task<IReadOnlyList<string>> ListModelsAsync(AiServer server, HttpClient? client, CancellationToken cancellation)
    {
        var http = client ?? SharedClient.Value;
        using var request = new HttpRequestMessage(HttpMethod.Get, server.Endpoint("models"));
        if (server.ApiKey is { } key)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var response = await SendOrExplainAsync(http, server, request, cancellation);
        string body;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancellation);
        }
        catch (Exception error) when (error is HttpRequestException or IOException or InvalidOperationException)
        {
            // Die Verbindung bricht mitten in der Antwort ab, oder der Server nennt einen Zeichensatz, den es nicht gibt.
            Diagnostics.Write("Chlämmerli AI", error.ToString());
            throw NotCompatible(server);
        }
        if (!response.IsSuccessStatusCode)
            throw Explain(server, response.StatusCode, Detail(body));
        if (Field(Parse(body), "data") is not JsonArray data)
            throw NotCompatible(server);
        return data.Select(m => Text(Field(m, "id"))).OfType<string>().Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static AiUnavailableException NotCompatible(AiServer server) =>
        new(Texts.F("{0} antwortet, aber nicht wie ein OpenAI-kompatibler Server. Stimmt die Adresse?", server.Host));

    private static async Task<HttpResponseMessage> SendOrExplainAsync(HttpClient http, AiServer server, HttpRequestMessage request,
        CancellationToken cancellation)
    {
        try
        {
            return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
        }
        catch (HttpRequestException error)
        {
            Diagnostics.Write("Chlämmerli AI", error.ToString());
            throw new AiUnavailableException(Texts.F("Ich erreiche den Server {0} nicht. Läuft er, und stimmt die Adresse in den Einstellungen?",
                server.Host));
        }
        catch (TaskCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new AiUnavailableException(Texts.F("Der Server {0} antwortet nicht. Vielleicht lädt er gerade das Modell, versuch es gleich nochmals.",
                server.Host));
        }
    }

    private static async Task<string> ErrorDetailAsync(HttpResponseMessage response, CancellationToken cancellation)
    {
        try
        {
            return Detail(await response.Content.ReadAsStringAsync(cancellation));
        }
        catch (Exception error) when (error is HttpRequestException or IOException)
        {
            return "";
        }
    }

    /// <summary>Die Fehlermeldung des Servers, gekürzt. OpenAI und ollama schreiben <c>{"error": {"message": …}}</c>.</summary>
    private static string Detail(string body)
    {
        var text = Field(Parse(body), "error") is { } error ? Message(error) : body.Trim();
        return text.Length > 200 ? text[..200] + " …" : text;
    }

    internal static AiUnavailableException Explain(AiServer server, HttpStatusCode status, string detail)
    {
        Diagnostics.Write("Chlämmerli AI", $"{server.Host}: {(int)status} {detail}");
        return status switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                new AiUnavailableException(Texts.F("Der Server {0} lässt mich nicht hinein ({1}). Stimmt der API-Schlüssel in den Einstellungen?",
                    server.Host, (int)status)),
            HttpStatusCode.NotFound =>
                new AiUnavailableException(Texts.F("Der Server {0} kennt das Modell «{1}» oder die Adresse nicht (404). " +
                                                   "«Verbindung testen» in den Einstellungen zeigt, welche Modelle er hat.",
                    server.Host, server.Model)),
            _ => new AiUnavailableException(Texts.F("Der Server {0} meldet einen Fehler ({1}): {2}", server.Host, (int)status,
                detail.Length > 0 ? detail : status.ToString()))
        };
    }

    public void Dispose()
    {
        // Der HttpClient gehört allen Gesprächen.
    }
}

/// <summary>Lässt weg, was zwischen <c>&lt;think&gt;</c> und <c>&lt;/think&gt;</c> steht, auch wenn die Marke über zwei Stücke verteilt ist.</summary>
internal sealed class ThinkFilter
{
    private const string Open = "<think>";
    private const string Close = "</think>";
    private readonly StringBuilder pending = new();
    private bool thinking;

    public string Push(string piece)
    {
        pending.Append(piece);
        var text = pending.ToString();
        var output = new StringBuilder();
        while (true)
        {
            var marker = thinking ? Close : Open;
            var index = text.IndexOf(marker, StringComparison.Ordinal);
            if (index >= 0)
            {
                if (!thinking)
                    output.Append(text[..index]);
                text = text[(index + marker.Length)..];
                if (thinking)
                    text = text.TrimStart();
                thinking = !thinking;
                continue;
            }
            // Ein möglicher Anfang der Marke am Ende bleibt zurück.
            var keep = 0;
            for (var length = Math.Min(text.Length, marker.Length - 1); length > 0; length--)
                if (marker.StartsWith(text[^length..], StringComparison.Ordinal))
                {
                    keep = length;
                    break;
                }
            if (!thinking)
                output.Append(text[..^keep]);
            pending.Clear().Append(text[^keep..]);
            return output.ToString();
        }
    }

    public string Flush()
    {
        var rest = thinking ? "" : pending.ToString();
        pending.Clear();
        return rest;
    }
}
