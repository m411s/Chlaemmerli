using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Chlaemmerli.Content;

namespace Chlaemmerli.Settings;

/// <summary>Benutzereinstellungen. Autostart steht nicht hier, denn er lebt im Betriebssystem (siehe <see cref="Autostart"/>).</summary>
public sealed record AppSettings
{
    /// <summary>Intervall «Nur bei Klick auf Icon»: Chlämmerli meldet sich nie von selbst.</summary>
    public const int OnlyOnClick = 0;

    /// <summary>Wählbare Abstände in Minuten, in der Reihenfolge der Auswahlliste.</summary>
    public static IReadOnlyList<(int Minutes, string Label)> IntervalChoices { get; } =
    [
        (5, "Alle 5 Minuten"),
        (10, "Alle 10 Minuten"),
        (15, "Alle 15 Minuten"),
        (60, "Jede Stunde"),
        (240, "Alle 4 Stunden"),
        (OnlyOnClick, "Nur bei Klick auf Icon")
    ];

    /// <summary>Minuten zwischen zwei Nachrichten, oder <see cref="OnlyOnClick"/>.</summary>
    public int IntervalMinutes { get; init; } = 60;

    [JsonIgnore]
    public bool ShowsAutomatically => IntervalMinutes != OnlyOnClick;

    public bool ShowTips { get; init; } = true;
    public bool ShowJokes { get; init; } = true;
    public bool ShowSayings { get; init; } = true;

    /// <summary>Bei Präsentation, Vollbild, gesperrtem Bildschirm oder Anruf mit automatischen Nachrichten warten.</summary>
    public bool QuietWhenBusy { get; init; } = true;

    /// <summary>Nachrichten passend zur Tageszeit und Pausen-Erinnerungen.</summary>
    public bool ShowContextMessages { get; init; } = true;

    /// <summary>
    /// Vorgabe für den Team-Ordner: die Dateifreigabe, auf die Deploy.ps1 veröffentlicht. Deploy.ps1 schreibt sie beim Bauen
    /// als Assembly-Metadatum <c>DefaultTeamDirectory</c> in die App (siehe Chlaemmerli.csproj). Ohne sie (CI, dotnet run) null.
    /// </summary>
    public static string? DefaultTeamDirectory { get; } = Trimmed(typeof(AppSettings).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == nameof(DefaultTeamDirectory))?.Value);

    /// <summary>Name des Team-Ordners bis Version 0.10 («Clippy»), neben dem heutigen. Kann weg, wenn niemand mehr 0.10 hat.</summary>
    private const string LegacyTeamFolderName = "Clippy";

    /// <summary>
    /// Team-Ordner mit <c>tips.json</c> und den Versionsordnern für Updates. Leer = ohne Team-Tipps und ohne Update-Hinweis.
    /// </summary>
    public string? TeamDirectory { get; init; } = OperatingSystem.IsWindows() ? DefaultTeamDirectory : null;

    /// <summary>Beim Start und alle vier Stunden im Team-Ordner nach einer neueren Version schauen.</summary>
    public bool CheckForUpdates { get; init; } = true;

    /// <summary>Texte der Nachrichten, die über «Nicht mehr zeigen» ausgeblendet wurden.</summary>
    public IReadOnlyList<string> HiddenMessages { get; init; } = [];

    /// <summary>Pause bis zu diesem Zeitpunkt (UTC). <see cref="DateTime.MaxValue"/> = bis auf Weiteres.</summary>
    public DateTime? PausedUntil { get; init; }

    public bool IsPaused(DateTime utcNow) => PausedUntil is { } until && until > utcNow;

    /// <summary>Verkleidung zu Weihnachten, Neujahr, Ostern und Halloween.</summary>
    public bool SeasonalLook { get; init; } = true;

    /// <summary>«Frag Chlämmerli» (Prototyp).</summary>
    public bool AiEnabled { get; init; } = true;

    /// <summary>«Frag Chlämmerli» fragt einen eigenen OpenAI-kompatiblen Server statt des eingebauten Sprachmodells.</summary>
    public bool AiUseServer { get; init; }

    /// <summary>Adresse des Servers, etwa <c>http://localhost:1234/v1</c> (LM Studio) oder <c>http://localhost:11434/v1</c> (ollama).</summary>
    public string? AiServerUrl { get; init; }

    /// <summary>Modell-ID auf dem Server.</summary>
    public string? AiServerModel { get; init; }

    /// <summary>API-Schlüssel, falls der Server einen verlangt. Nur im Arbeitsspeicher und im Systemschlüsselbund.</summary>
    [JsonIgnore]
    public string? AiServerKey { get; init; }

    /// <summary>Der eingestellte Server, oder null für das eingebaute Sprachmodell (auch wenn Adresse oder Modell fehlen).</summary>
    internal Ai.AiServer? AiServer => AiUseServer ? Ai.AiServer.Create(AiServerUrl, AiServerModel, AiServerKey) : null;

    /// <summary>Sprache von Oberfläche und Nachrichten.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<Dialect>))]
    public Dialect Language { get; init; } = Texts.DefaultFor(CultureInfo.CurrentUICulture);

    /// <summary>Begrüssung beim Start.</summary>
    public bool GreetOnStart { get; init; } = true;

    /// <summary>Die Büroklammer bleibt nach «OK» auf dem Desktop stehen, statt sich in den Tray zurückzuziehen.</summary>
    public bool StayVisible { get; init; }

    /// <summary>Wie lange die Sprechblase ohne Klick offen bleibt (Sekunden, 0 = bis zum Klick).</summary>
    public int AutoCloseSeconds { get; init; } = 60;

    /// <summary>Letzte Position (Bildschirmpixel, rechte untere Ecke der Figur). Null = unten rechts über der Taskleiste.</summary>
    public int? AnchorX { get; init; }
    public int? AnchorY { get; init; }

    [JsonIgnore]
    public IReadOnlySet<MessageKind> Kinds
    {
        get
        {
            var kinds = new HashSet<MessageKind>();
            if (ShowTips) kinds.Add(MessageKind.Tip);
            if (ShowJokes) kinds.Add(MessageKind.Joke);
            if (ShowSayings) kinds.Add(MessageKind.Saying);
            return kinds;
        }
    }

    public AppSettings Normalized() => this with
    {
        IntervalMinutes = NearestInterval(IntervalMinutes),
        AutoCloseSeconds = Math.Clamp(AutoCloseSeconds, 0, 3600),
        TeamDirectory = NormalizedTeamDirectory(TeamDirectory),
        AiServerUrl = Trimmed(AiServerUrl),
        AiServerModel = Trimmed(AiServerModel),
        AiServerKey = Trimmed(AiServerKey),
        HiddenMessages = HiddenMessages?.Distinct().ToList() ?? [],
        Language = Enum.IsDefined(Language) ? Language : Dialect.Hochdeutsch
    };

    /// <summary>Leer wird null. Die alte Vorgabe aus «Clippy»-Zeiten (der Ordner «Clippy» neben <paramref name="defaultDirectory"/>) wird zur neuen.</summary>
    internal static string? NormalizedTeamDirectory(string? directory, string? defaultDirectory = null)
    {
        defaultDirectory ??= DefaultTeamDirectory;
        var trimmed = Trimmed(directory);
        return trimmed is not null && defaultDirectory is not null && LegacyTeamDirectory(defaultDirectory) is { } legacy &&
               string.Equals(trimmed.TrimEnd('\\', '/'), legacy, StringComparison.OrdinalIgnoreCase)
            ? defaultDirectory
            : trimmed;
    }

    /// <summary>Der Ordner «Clippy» neben <paramref name="defaultDirectory"/>. Von Hand zerlegt, weil Windows-Pfade auch unter Linux getestet werden.</summary>
    private static string? LegacyTeamDirectory(string defaultDirectory)
    {
        var path = defaultDirectory.TrimEnd('\\', '/');
        var separator = path.LastIndexOfAny(['\\', '/']);
        return separator <= 0 ? null : path[..(separator + 1)] + LegacyTeamFolderName;
    }

    private static string? Trimmed(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Bildet einen beliebigen Wert (etwa aus einer älteren settings.json) auf die nächste wählbare Stufe ab.</summary>
    internal static int NearestInterval(int minutes) =>
        minutes <= OnlyOnClick
            ? OnlyOnClick
            : IntervalChoices.Where(c => c.Minutes != OnlyOnClick)
                .MinBy(c => Math.Abs(Math.Log((double)c.Minutes / minutes))).Minutes;
}

/// <summary>Liest und schreibt <c>settings.json</c> im Anwendungsdatenordner des Benutzers.</summary>
public sealed class SettingsStore
{
    private readonly string path;
    private readonly IServerKeys keys;
    private string? keyId;
    private string? loadedKey;
    private string? loadedUrl;
    internal bool KeyUnavailable { get; private set; }

    public SettingsStore(string path) : this(path, new ServerKeys()) { }

    internal SettingsStore(string path, IServerKeys keys)
    {
        this.path = path;
        this.keys = keys;
    }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public SettingsStore() : this(DefaultPath) { }

    public static string DefaultPath { get; } = Path.Combine(AppFolders.Roaming, "settings.json");

    public string FilePath => path;

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(path))
                return new AppSettings();
            var json = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? throw new JsonException();
            var settings = (json.Deserialize<AppSettings>(Options) ?? new AppSettings()).Normalized();
            loadedUrl = settings.AiServerUrl;
            keyId = json["ServerKeyId"]?.Deserialize<Guid>().ToString("D");
            KeyUnavailable = false;
            loadedKey = null;
            try
            {
                if (keyId is not null)
                    loadedKey = keys.Read(keyId, loadedUrl);
                else if (json[nameof(AppSettings.AiServerKey)]?.Deserialize<string>() is { } legacy)
                {
                    settings = (settings with { AiServerKey = legacy }).Normalized();
                    Save(settings); // Erst nach erfolgreichem Eintrag die alte Datei ersetzen.
                }
            }
            catch (IOException)
            {
                KeyUnavailable = true;
                Diagnostics.Write("Einstellungen", "Systemschlüsselbund nicht verfügbar. Einstellungen bleiben erhalten.");
                return settings;
            }
            return settings with { AiServerKey = loadedKey };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            Diagnostics.Write("Einstellungen", error.Message);
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        settings = settings.Normalized();
        if (KeyUnavailable && settings.AiServerKey is null)
            throw new IOException("Systemschlüsselbund gesperrt. Einstellungen bleiben erhalten.");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var previous = keyId;
        var next = previous;
        if (settings.AiServerKey is null)
            next = null;
        else if (loadedKey != settings.AiServerKey || loadedUrl != settings.AiServerUrl)
        {
            next = Guid.NewGuid().ToString("D");
            try { keys.Write(next, settings.AiServerUrl, settings.AiServerKey); }
            catch (IOException)
            {
                KeyUnavailable = true;
                throw;
            }
        }

        var temp = path + ".tmp";
        try
        {
            var json = JsonSerializer.SerializeToNode(settings, Options)!.AsObject();
            if (next is not null)
                json["ServerKeyId"] = next;
            File.WriteAllText(temp, json.ToJsonString(Options));
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            if (next is not null && next != previous)
                Forget(next, settings.AiServerUrl);
            throw;
        }
        if (previous is not null && previous != next)
            Forget(previous, loadedUrl);
        keyId = next;
        loadedKey = settings.AiServerKey;
        loadedUrl = settings.AiServerUrl;
        KeyUnavailable = false;
    }

    private void Forget(string id, string? url)
    {
        try { keys.Delete(id, url); }
        catch (IOException) { Diagnostics.Write("Einstellungen", "Alter Schlüsselbund-Eintrag konnte nicht entfernt werden."); }
    }
}
