using System.Runtime.CompilerServices;
using System.Text;
using Chlaemmerli.Content;

namespace Chlaemmerli.Ai;

/// <summary>Freundliche Meldung, warum «Frag Chlämmerli» gerade nicht geht (kein Modell, kein Team-Ordner …).</summary>
internal sealed class AiUnavailableException(string message) : Exception(message);

/// <summary>
/// «Frag Chlämmerli»: hält ein kleines Gespräch mit dem lokalen Sprachmodell oder mit einem eigenen Server
/// (<paramref name="server"/>, siehe <see cref="ServerBackend"/>). Lädt das lokale Modell beim ersten Gebrauch
/// und gibt es nach einer Weile ohne Frage wieder frei. Geholt wird es nur über <see cref="InstallAsync"/>,
/// also erst, wenn der Benutzer zugestimmt hat (das Modell ist rund 1 GB gross).
/// </summary>
internal sealed class AiAssistant(ModelStore store, Func<string?> teamDirectory,
    Func<string, CancellationToken, Task<IChatBackend>>? loader = null,
    Func<AiServer?>? server = null,
    Func<AiServer, IChatBackend>? connect = null) : IDisposable
{
    internal const string SystemPrompt =
        "Du bist Chlämmerli, eine hilfsbereite Büroklammer für Software-Entwickler. " +
        "Antworte auf Deutsch, duze den Benutzer und antworte in höchstens zwei kurzen Sätzen mit einem konkreten Rat. " +
        "Wenn du etwas nicht weisst, sag es ehrlich.";

    internal const string EnglishSystemPrompt =
        "You are Chlämmerli, a helpful paperclip for software developers. " +
        "Answer in English, in at most two short sentences with one concrete piece of advice. " +
        "If you don't know something, say so honestly.";

    /// <summary>Kleine Modelle antworten in der Sprache des Prompts. Die Mundarten bekommen den hochdeutschen.</summary>
    internal static string SystemPromptFor(Dialect language) => language == Dialect.English ? EnglishSystemPrompt : SystemPrompt;

    /// <summary>So viele Frage-Antwort-Paare bleiben im Gespräch. Kleine Modelle verlieren sonst den Faden.</summary>
    internal const int MaxExchanges = 3;

    internal static readonly TimeSpan IdleUnload = TimeSpan.FromMinutes(10);

    private static readonly string[] StopMarkers = ["<|im_end|>", "<|im_start|>", "<|eot_id|>", "<end_of_turn>", "<|endoftext|>"];

    private readonly Func<string, CancellationToken, Task<IChatBackend>> load = loader ?? LlamaBackend.LoadAsync;
    private readonly Func<AiServer, IChatBackend> connectTo = connect ?? (s => new ServerBackend(s));
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly List<ChatTurn> history = [];
    private IChatBackend? backend;
    /// <summary>Der Server hinter <see cref="backend"/>, oder null für das lokale Modell.</summary>
    private AiServer? backendServer;
    private DateTime lastUsed = DateTime.UtcNow;

    public bool IsLoaded => backend is not null;

    /// <summary>Der eingestellte Server, oder null: dann antwortet das lokale Modell.</summary>
    public AiServer? Server => server?.Invoke();

    public string LocalDirectory => store.LocalDirectory;

    /// <summary>Liegt schon ein Modell auf diesem Rechner?</summary>
    public bool HasLocalModel => store.FindLocal() is not null;

    /// <summary>Neues oder noch nie kopiertes Modell im Team-Ordner. Greift aufs Netz zu, also nicht im UI-Thread aufrufen.</summary>
    public FileInfo? PendingCopy() => store.PendingCopy(teamDirectory());

    /// <summary>Kopiert das Modell aus dem Team-Ordner, siehe <see cref="InstallAsync"/>.</summary>
    public Task CopyAsync(FileInfo shared, IProgress<double>? progress, CancellationToken cancellation) =>
        InstallAsync(ModelSource.FromFile(shared), progress, cancellation);

    /// <summary>Holt ein Modell aus dem Team-Ordner oder dem Internet. Ein schon geladenes altes Modell wird vorher freigegeben.</summary>
    public async Task InstallAsync(ModelSource source, IProgress<double>? progress, CancellationToken cancellation)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            backend?.Dispose();
            backend = null;
            history.Clear();
            await store.InstallAsync(source, progress, cancellation);
            Diagnostics.Write("Chlämmerli AI", $"{source.Origin} nach {store.LocalDirectory} {(source.IsDownload ? "heruntergeladen" : "kopiert")}");
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Neues Gespräch: Chlämmerli vergisst die bisherigen Fragen.</summary>
    public void StartConversation()
    {
        gate.Wait();
        try
        {
            history.Clear();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Stellt eine Frage und liefert die Antwort Stück für Stück. <paramref name="status"/> meldet,
    /// was vorher passiert (Modell laden). Kann <see cref="AiUnavailableException"/> werfen.
    /// </summary>
    public async IAsyncEnumerable<string> AskAsync(string question, Action<string> status,
        [EnumeratorCancellation] CancellationToken cancellation)
    {
        await gate.WaitAsync(cancellation);
        var answer = new StringBuilder();
        var completed = false;
        try
        {
            var model = await BackendAsync(status, cancellation);
            history.Add(new ChatTurn(ChatRole.User, question.Trim()));
            var conversation = new List<ChatTurn> { new(ChatRole.System, SystemPromptFor(Texts.Current)) };
            conversation.AddRange(history.TakeLast(MaxExchanges * 2 - 1));

            var filter = new MarkerFilter(StopMarkers);
            await foreach (var piece in model.GenerateAsync(conversation, cancellation))
            {
                var text = filter.Push(piece);
                if (text.Length > 0)
                {
                    text = Swiss(text);
                    answer.Append(text);
                    yield return text;
                }
                if (filter.Stopped)
                    break;
            }
            var rest = Swiss(filter.Flush());
            if (rest.Length > 0)
            {
                answer.Append(rest);
                yield return rest;
            }
            completed = true;
        }
        finally
        {
            // Abgebrochen oder fehlgeschlagen: die Frage ohne fertige Antwort nicht im Gespräch lassen.
            if (completed && answer.Length > 0)
                history.Add(new ChatTurn(ChatRole.Assistant, answer.ToString().Trim()));
            else if (history.Count > 0 && history[^1].Role == ChatRole.User)
                history.RemoveAt(history.Count - 1);
            if (history.Count > MaxExchanges * 2)
                history.RemoveRange(0, history.Count - MaxExchanges * 2);
            lastUsed = DateTime.UtcNow;
            gate.Release();
        }
    }

    /// <summary>Das passende Backend. Wurde in den Einstellungen gewechselt, beginnt ein neues Gespräch.</summary>
    private async Task<IChatBackend> BackendAsync(Action<string> status, CancellationToken cancellation)
    {
        var wanted = Server;
        if (backend is not null && Equals(wanted, backendServer))
            return backend;
        if (backend is not null)
        {
            backend.Dispose();
            backend = null;
            history.Clear();
        }
        backendServer = wanted;
        return backend = wanted is null ? await LoadAsync(status, cancellation) : connectTo(wanted);
    }

    private async Task<IChatBackend> LoadAsync(Action<string> status, CancellationToken cancellation)
    {
        var path = store.FindLocal()?.FullName
                   ?? throw new AiUnavailableException(
                       Texts.L("Ich habe noch kein Sprachmodell auf diesem Rechner. Öffne «Frag Chlämmerli» noch einmal, dann biete ich an, es zu holen."));
        status(Texts.L("Moment, ich wache auf …"));
        Diagnostics.Write("Chlämmerli AI", "Lade " + path);
        return await load(path, cancellation);
    }

    /// <summary>Gibt das Modell frei, wenn länger niemand gefragt hat. Gibt true zurück, wenn es entladen wurde.</summary>
    public bool UnloadIfIdle(DateTime utcNow)
    {
        if (backend is null || utcNow - lastUsed < IdleUnload || !gate.Wait(0))
            return false;
        try
        {
            backend.Dispose();
            backend = null;
            history.Clear();
            return true;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Dispose()
    {
        backend?.Dispose();
        backend = null;
    }

    /// <summary>Kleine Modelle schreiben gern «ß». Chlämmerli schreibt Schweizerisch.</summary>
    internal static string Swiss(string text) => text.Replace("ß", "ss", StringComparison.Ordinal);

}

/// <summary>
/// Hält Text zurück, der der Anfang eines Steuerzeichens wie <c>&lt;|im_end|&gt;</c> sein könnte, damit es nie in der Blase
/// erscheint. Sobald ein ganzes Steuerzeichen kommt, ist die Antwort fertig.
/// </summary>
internal sealed class MarkerFilter(IReadOnlyList<string> markers)
{
    private readonly StringBuilder pending = new();

    public bool Stopped { get; private set; }

    public string Push(string piece)
    {
        if (Stopped)
            return "";
        pending.Append(piece);
        var text = pending.ToString();
        foreach (var marker in markers)
        {
            var index = text.IndexOf(marker, StringComparison.Ordinal);
            if (index >= 0)
            {
                Stopped = true;
                pending.Clear();
                return text[..index];
            }
        }
        // Ein möglicher Anfang eines Steuerzeichens am Ende bleibt zurück.
        var keep = 0;
        for (var length = Math.Min(text.Length, markers.Max(m => m.Length) - 1); length > 0; length--)
        {
            var tail = text[^length..];
            if (markers.Any(m => m.StartsWith(tail, StringComparison.Ordinal)))
            {
                keep = length;
                break;
            }
        }
        pending.Clear().Append(text[^keep..]);
        return text[..^keep];
    }

    public string Flush()
    {
        var rest = Stopped ? "" : pending.ToString();
        pending.Clear();
        return rest;
    }
}
