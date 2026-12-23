using System.Diagnostics;
using System.Security.Cryptography;

namespace Chlaemmerli.Settings;

/// <summary>
/// Eine neuere Version im Team-Ordner, wie sie Deploy.ps1 ablegt: <c>&lt;Ordner&gt;\&lt;Version&gt;\Chlaemmerli.exe</c>.
/// <paramref name="Sha256"/> stammt aus der signierten Liste (<see cref="UpdateManifest"/>).
/// </summary>
public sealed record AvailableUpdate(Version Version, string PackagePath, string Sha256);

public static class UpdateCheck
{
    /// <summary>Startet die neue Version, nachdem dieser Prozess beendet ist (sonst greift die Einzelinstanz-Sperre).</summary>
    public const string WaitForArgument = "--wait-for";

    /// <summary>Paketname je System: Windows die EXE, Linux das AppImage. Für macOS legt Deploy.ps1 kein Paket ab.</summary>
    internal static string? PackageName =>
        OperatingSystem.IsWindows() ? "Chlaemmerli.exe" : OperatingSystem.IsLinux() ? "Chlaemmerli-x86_64.AppImage" : null;

    /// <summary>
    /// Kann diese App Versionen aus dem Team-Ordner prüfen? Nur Builds von Deploy.ps1 kennen den öffentlichen Schlüssel.
    /// Alle anderen holen Updates von GitHub.
    /// </summary>
    public static bool SupportsTeamDirectory => UpdateManifest.PublicKey is not null && PackageName is not null;

    /// <summary>Lokaler Ordner, aus dem eine geprüfte Version startet.</summary>
    private static string StagingDirectory => Path.Combine(AppFolders.Local, "updates");

    /// <summary>
    /// Höchste Version im Ordner, die neuer ist als <paramref name="current"/> und eine gültige Signatur hat, oder null.
    /// </summary>
    public static AvailableUpdate? FindNewer(string? directory, Version current, string? packageName = null, string? publicKey = null)
    {
        packageName ??= PackageName;
        publicKey ??= UpdateManifest.PublicKey;
        if (string.IsNullOrWhiteSpace(directory) || packageName is null || publicKey is null)
            return null;
        try
        {
            if (!Directory.Exists(directory))
                return null;
            AvailableUpdate? best = null;
            foreach (var folder in Directory.EnumerateDirectories(directory))
            {
                if (!Version.TryParse(Path.GetFileName(folder), out var version) || version <= current ||
                    (best is not null && version <= best.Version))
                    continue;
                var package = Path.Combine(folder, packageName);
                if (File.Exists(package) && UpdateManifest.FindVerifiedHash(folder, version, packageName, publicKey) is { } hash)
                    best = new AvailableUpdate(version, package, hash);
            }
            return best;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Update", error.Message);
            return null;
        }
    }

    /// <summary>
    /// Kopiert das Paket auf diesen Rechner, prüft die Kopie und gibt ihren Pfad zurück. Gestartet wird nur die geprüfte Kopie:
    /// Die Datei im Team-Ordner liesse sich zwischen Prüfung und Start austauschen.
    /// </summary>
    public static async Task<string> PrepareAsync(AvailableUpdate update, string? stagingDirectory = null, CancellationToken cancellation = default)
    {
        stagingDirectory ??= StagingDirectory;
        DeleteOldCopies(stagingDirectory);
        var folder = Path.Combine(stagingDirectory, update.Version.ToString());
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, Path.GetFileName(update.PackagePath));
        var download = target + ".download";
        try
        {
            string actual;
            await using (var file = new FileStream(download, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 16, useAsync: true))
            {
                await using (var source = new FileStream(update.PackagePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true))
                    await source.CopyToAsync(file, cancellation);
                file.Position = 0;
                actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancellation));
            }
            if (!string.Equals(actual, update.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(Texts.L("Die neue Version ist beschädigt angekommen, die Prüfsumme stimmt nicht."));
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(download, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.Move(download, target, overwrite: true);
            return target;
        }
        finally
        {
            File.Delete(download);
        }
    }

    /// <summary>Entfernt Kopien früherer Updates, ausser jener, aus der Chlämmerli gerade läuft.</summary>
    private static void DeleteOldCopies(string stagingDirectory)
    {
        if (!Directory.Exists(stagingDirectory))
            return;
        var running = Path.GetDirectoryName(Autostart.ExecutablePath);
        foreach (var folder in Directory.EnumerateDirectories(stagingDirectory))
        {
            if (running is not null && LocalInstall.SamePath(folder, running))
                continue;
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Diagnostics.Write("Update", error.Message);
            }
        }
    }

    /// <summary>Startet die neue Version. Sie wartet, bis dieser Prozess beendet ist.</summary>
    public static void Launch(string executable)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false };
        start.ArgumentList.Add(WaitForArgument);
        start.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        using var _ = Process.Start(start) ?? throw new InvalidOperationException(Texts.L("Die neue Version liess sich nicht starten."));
    }

    /// <summary>Liest «--wait-for &lt;pid&gt;» und wartet höchstens 30 Sekunden auf das Ende dieses Prozesses.</summary>
    internal static void WaitForPreviousInstance(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count - 1; i++)
        {
            if (args[i] != WaitForArgument || !int.TryParse(args[i + 1], out var processId))
                continue;
            try
            {
                using var previous = Process.GetProcessById(processId);
                previous.WaitForExit(TimeSpan.FromSeconds(30));
            }
            catch (ArgumentException)
            {
                // Schon beendet.
            }
        }
    }
}
