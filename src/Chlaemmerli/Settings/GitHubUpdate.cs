using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Chlaemmerli.Settings;

/// <summary>Welche Datei aus einem Release diese Installation ersetzt.</summary>
public enum PackageKind
{
    /// <summary>Chlaemmerli-&lt;Version&gt;-win-x64.exe</summary>
    WindowsExe,
    /// <summary>Chlaemmerli-&lt;Version&gt;-x86_64.AppImage</summary>
    AppImage,
    /// <summary>Chlaemmerli-&lt;Version&gt;-linux-x64.tar.gz mit der Programmdatei «Chlaemmerli»</summary>
    LinuxTar
}

/// <summary>Ein veröffentlichtes Release auf GitHub mit dem Paket für diese Installation.</summary>
public sealed record GitHubRelease(Version Version, string PackageName, Uri PackageUrl, Uri? ChecksumsUrl);

/// <summary>
/// Updates aus den GitHub-Releases, für Installationen ohne Team-Ordner. Chlämmerli lädt das Paket für sein System,
/// prüft es gegen SHA256SUMS.txt aus demselben Release und ersetzt dann die eigene Programmdatei: Die laufende Datei
/// wird zu «.old» umbenannt (das erlauben Windows und Linux), die neue nimmt ihren Platz ein. Die neue Version
/// räumt «.old» beim Start weg (<see cref="DeleteLeftovers"/>).
/// </summary>
public static class GitHubUpdate
{
    internal const string Repository = "m411s/Chlaemmerli";
    internal const string ChecksumsName = "SHA256SUMS.txt";
    private const string LinuxExecutableName = "Chlaemmerli";
    internal static readonly Uri LatestReleaseApi = new($"https://api.github.com/repos/{Repository}/releases/latest");
    public static readonly Uri ReleasesPage = new($"https://github.com/{Repository}/releases/latest");

    private static readonly Lazy<HttpClient> SharedClient = new(() =>
    {
        // Die Zeitgrenze gilt nur bis zu den Kopfzeilen, der Download selbst darf länger dauern.
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(1) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Chlaemmerli", LocalInstall.CurrentVersion.ToString()));
        return client;
    });

    /// <summary>Das Paket, das diese Installation ersetzen kann, oder null (anderes System, oder «dotnet run»).</summary>
    public static PackageKind? CurrentKind =>
        !LocalInstall.IsSingleFileApp ? null
        : OperatingSystem.IsWindows() ? PackageKind.WindowsExe
        : OperatingSystem.IsLinux() ? (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPIMAGE")) ? PackageKind.LinuxTar : PackageKind.AppImage)
        : null;

    internal static string AssetName(Version version, PackageKind kind)
    {
        var v = Normalized(version).ToString(3);
        return kind switch
        {
            PackageKind.WindowsExe => $"Chlaemmerli-{v}-win-x64.exe",
            PackageKind.AppImage => $"Chlaemmerli-{v}-x86_64.AppImage",
            _ => $"Chlaemmerli-{v}-linux-x64.tar.gz"
        };
    }

    /// <summary>
    /// Das neueste Release, wenn es neuer ist als <paramref name="current"/> und ein Paket für <paramref name="kind"/> hat.
    /// Vorabversionen zählen nicht. Gibt es noch gar kein Release, null.
    /// </summary>
    public static async Task<GitHubRelease?> FindNewerAsync(Version current, PackageKind kind, HttpClient? client = null,
        CancellationToken cancellation = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApi);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var response = await (client ?? SharedClient.Value).SendAsync(request, cancellation);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellation);
        using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellation);
        var release = Parse(json.RootElement, kind);
        return release is not null && Normalized(release.Version) > Normalized(current) ? release : null;
    }

    internal static GitHubRelease? Parse(JsonElement release, PackageKind kind)
    {
        if (Flag(release, "draft") || Flag(release, "prerelease") ||
            !release.TryGetProperty("tag_name", out var tag) || tag.GetString() is not { } tagName ||
            !Version.TryParse(tagName.TrimStart('v', 'V'), out var version))
            return null;
        var assets = new Dictionary<string, Uri>(StringComparer.Ordinal);
        if (release.TryGetProperty("assets", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var asset in list.EnumerateArray())
                if (asset.TryGetProperty("name", out var name) && name.GetString() is { } n &&
                    asset.TryGetProperty("browser_download_url", out var url) && Uri.TryCreate(url.GetString(), UriKind.Absolute, out var uri) &&
                    uri.Scheme == Uri.UriSchemeHttps)
                    assets[n] = uri;
        var packageName = AssetName(version, kind);
        if (!assets.TryGetValue(packageName, out var packageUrl))
        {
            Diagnostics.Write("Update", $"Release {tagName} hat kein {packageName}.");
            return null;
        }
        return new GitHubRelease(version, packageName, packageUrl, assets.GetValueOrDefault(ChecksumsName));
    }

    /// <summary>
    /// Lädt das Paket neben <paramref name="executable"/>, prüft die Prüfsumme und ersetzt damit <paramref name="executable"/>.
    /// Danach liegt die bisherige Datei als «.old» daneben. Geht etwas schief, bleibt <paramref name="executable"/> unverändert.
    /// </summary>
    public static async Task InstallAsync(GitHubRelease release, string executable, PackageKind kind, HttpClient? client = null,
        CancellationToken cancellation = default)
    {
        client ??= SharedClient.Value;
        if (release.ChecksumsUrl is null)
            throw new InvalidDataException(Texts.F("Im Release fehlt {0}.", ChecksumsName));
        var expected = await ExpectedHashAsync(client, release.ChecksumsUrl, release.PackageName, cancellation);

        var download = executable + ".download";
        var ready = executable + ".new";
        try
        {
            string actual;
            await using (var file = new FileStream(download, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 16, useAsync: true))
            {
                using var response = await client.GetAsync(release.PackageUrl, HttpCompletionOption.ResponseHeadersRead, cancellation);
                response.EnsureSuccessStatusCode();
                await using (var body = await response.Content.ReadAsStreamAsync(cancellation))
                    await body.CopyToAsync(file, cancellation);
                file.Position = 0;
                actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellation));
            }
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(Texts.L("Die neue Version ist beschädigt angekommen, die Prüfsumme stimmt nicht."));

            if (kind == PackageKind.LinuxTar)
                await ExtractExecutableAsync(download, ready, cancellation);
            else
                File.Move(download, ready, overwrite: true);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(ready, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                            UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            Replace(executable, ready);
            Diagnostics.Write("Update", $"Version {release.Version.ToString(3)} von GitHub nach {executable} geladen.");
        }
        finally
        {
            TryDelete(download);
            TryDelete(ready);
        }
    }

    /// <summary>Die laufende Datei zur Seite, die neue an ihren Platz. Klappt der zweite Schritt nicht, kommt die alte zurück.</summary>
    internal static void Replace(string executable, string replacement)
    {
        var old = executable + ".old";
        File.Move(executable, old, overwrite: true);
        try
        {
            File.Move(replacement, executable);
        }
        catch
        {
            File.Move(old, executable, overwrite: true);
            throw;
        }
    }

    /// <summary>Beim Start: Reste eines Updates neben der Programmdatei entfernen.</summary>
    public static void DeleteLeftovers(string executable)
    {
        foreach (var suffix in new[] { ".old", ".new", ".download" })
            TryDelete(executable + suffix);
    }

    /// <summary>Die Zeile für <paramref name="packageName"/> aus SHA256SUMS.txt (Format von sha256sum).</summary>
    internal static string? FindHash(string checksums, string packageName)
    {
        foreach (var line in checksums.Split('\n'))
        {
            var parts = line.Trim().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[1].TrimStart('*') == packageName && parts[0].Length == 64)
                return parts[0];
        }
        return null;
    }

    private static async Task<string> ExpectedHashAsync(HttpClient client, Uri checksumsUrl, string packageName, CancellationToken cancellation)
    {
        var checksums = await client.GetStringAsync(checksumsUrl, cancellation);
        return FindHash(checksums, packageName) ?? throw new InvalidDataException(Texts.F("Im Release fehlt {0}.", $"{ChecksumsName}: {packageName}"));
    }

    private static async Task ExtractExecutableAsync(string archive, string target, CancellationToken cancellation)
    {
        await using var file = File.OpenRead(archive);
        await using var gzip = new GZipStream(file, CompressionMode.Decompress);
        await using var tar = new TarReader(gzip);
        while (await tar.GetNextEntryAsync(cancellationToken: cancellation) is { } entry)
        {
            if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) ||
                entry.Name.TrimStart('.', '/') != LinuxExecutableName || entry.DataStream is null)
                continue;
            await using var output = File.Create(target);
            await entry.DataStream.CopyToAsync(output, cancellation);
            return;
        }
        throw new InvalidDataException(Texts.F("Im Release fehlt {0}.", LinuxExecutableName));
    }

    private static bool Flag(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    /// <summary>0.13.0 und 0.13.0.0 sind dieselbe Version.</summary>
    private static Version Normalized(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Update", error.Message);
        }
    }
}
