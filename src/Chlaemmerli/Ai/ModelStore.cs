using System.Security.Cryptography;

namespace Chlaemmerli.Ai;

/// <summary>
/// Sucht das Sprachmodell (eine <c>.gguf</c>-Datei). Die Vorlage liegt im Team-Ordner unter <c>ai\</c>, sonst lädt Chlämmerli
/// es aus dem Internet (<see cref="ModelDownload"/>). Beides erst nach Bestätigung, nach
/// <c>%LOCALAPPDATA%\Chlaemmerli\ai\models</c>, damit das Laden nicht übers Netz geht.
/// </summary>
internal sealed class ModelStore(string localDirectory)
{
    internal const string TeamSubfolder = "ai";
    private const string Pattern = "*.gguf";

    public ModelStore() : this(Path.Combine(LlamaRuntime.BaseDirectory, "models")) { }

    public string LocalDirectory => localDirectory;

    /// <summary>Modell im Team-Ordner, alphabetisch das erste. Null, wenn keins da oder der Ordner nicht erreichbar ist.</summary>
    public static FileInfo? FindShared(string? teamDirectory)
    {
        if (string.IsNullOrWhiteSpace(teamDirectory))
            return null;
        try
        {
            var folder = new DirectoryInfo(Path.Combine(teamDirectory, TeamSubfolder));
            return folder.Exists ? folder.EnumerateFiles(Pattern).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault() : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Chlämmerli AI", error.Message);
            return null;
        }
    }

    public FileInfo? FindLocal()
    {
        var folder = new DirectoryInfo(localDirectory);
        return folder.Exists ? folder.EnumerateFiles(Pattern).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault() : null;
    }

    /// <summary>Ob <paramref name="shared"/> erst kopiert werden muss.</summary>
    public bool NeedsCopy(FileInfo shared)
    {
        var local = new FileInfo(Path.Combine(localDirectory, shared.Name));
        return !local.Exists || local.Length != shared.Length;
    }

    /// <summary>Modell aus dem Team-Ordner, das noch nicht (oder anders) lokal liegt. Null = nichts zu kopieren.</summary>
    public FileInfo? PendingCopy(string? teamDirectory) =>
        FindShared(teamDirectory) is { } shared && NeedsCopy(shared) ? shared : null;

    /// <summary>So lange darf das Netz (Freigabe oder Internet) schweigen, bevor Chlämmerli aufgibt.</summary>
    internal static TimeSpan StallTimeout { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Kopiert ein Modell aus dem Team-Ordner, siehe <see cref="InstallAsync"/>.</summary>
    public Task<string> CopyAsync(FileInfo shared, IProgress<double>? progress, CancellationToken cancellation) =>
        InstallAsync(ModelSource.FromFile(shared), progress, cancellation);

    /// <summary>
    /// Holt <paramref name="source"/> nach <see cref="LocalDirectory"/> (Fortschritt 0–1) und räumt die alten lokalen
    /// Modelle weg. Erst eine vollständige Datei mit richtiger Prüfsumme ersetzt das alte Modell.
    /// Wirft <see cref="AiUnavailableException"/>, wenn der Platz nicht reicht oder die Datei kaputt ankommt.
    /// </summary>
    public async Task<string> InstallAsync(ModelSource source, IProgress<double>? progress, CancellationToken cancellation)
    {
        var target = Path.Combine(localDirectory, source.FileName);
        Directory.CreateDirectory(localDirectory);
        EnsureSpace(source.Length);
        var partial = target + ".part";
        try
        {
            using var hash = source.Sha256 is null ? null : IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long copied = 0;
            await using (var input = await source.OpenAsync(cancellation))
            await using (var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, useAsync: true))
            {
                var buffer = new byte[1 << 20];
                int read;
                while ((read = await ReadAsync(input, buffer, cancellation)) > 0)
                {
                    hash?.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellation);
                    copied += read;
                    progress?.Report(source.Length == 0 ? 1 : Math.Min(1, (double)copied / source.Length));
                }
            }
            if (copied != source.Length)
                throw new AiUnavailableException(
                    Texts.F("Mein Gehirn ist nur halb angekommen ({0} statt {1}). Versuch es noch einmal.", FormatSize(copied), FormatSize(source.Length)));
            if (hash is not null && !string.Equals(Convert.ToHexStringLower(hash.GetHashAndReset()), source.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new AiUnavailableException(Texts.L("Mein Gehirn ist beschädigt angekommen, die Prüfsumme stimmt nicht. Versuch es noch einmal."));
            File.Move(partial, target, overwrite: true);
        }
        catch
        {
            TryDelete(partial);
            throw;
        }

        // Alte Modelle aufräumen, sie brauchen Hunderte Megabyte.
        foreach (var old in new DirectoryInfo(localDirectory).EnumerateFiles(Pattern))
            if (!string.Equals(old.FullName, target, StringComparison.OrdinalIgnoreCase))
                TryDelete(old.FullName);
        return target;
    }

    /// <summary>Liest mit Zeitgrenze: Ein hängendes Netzlaufwerk oder ein stehender Download soll nicht ewig warten.</summary>
    private static async Task<int> ReadAsync(Stream input, byte[] buffer, CancellationToken cancellation)
    {
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        stall.CancelAfter(StallTimeout);
        try
        {
            return await input.ReadAsync(buffer, stall.Token);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new IOException(Texts.F("Seit {0:0} Sekunden kommen keine Daten mehr an.", StallTimeout.TotalSeconds));
        }
    }

    private void EnsureSpace(long needed)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(localDirectory));
        if (string.IsNullOrEmpty(root))
            return;
        var drive = new DriveInfo(root);
        // Eine alte Kopie wird erst danach gelöscht, also muss das neue Modell ganz daneben passen. Plus etwas Luft.
        if (drive.IsReady && drive.AvailableFreeSpace < needed + 200L * 1024 * 1024)
            throw new AiUnavailableException(
                Texts.F("Auf {0} sind nur noch {1} frei. Für mein Gehirn brauche ich {2}.", drive.Name, FormatSize(drive.AvailableFreeSpace), FormatSize(needed)));
    }

    /// <summary>«470 MB» oder «1.1 GB».</summary>
    internal static string FormatSize(long bytes) =>
        bytes >= 1L << 30
            ? (bytes / (double)(1L << 30)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB"
            : (bytes >> 20) + " MB";

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Chlämmerli AI", error.Message);
        }
    }
}
