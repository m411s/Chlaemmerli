namespace Chlaemmerli.Settings;

/// <summary>
/// Lokale Kopie für den Autostart. Chlämmerli startet bei der Anmeldung nicht von der Dateifreigabe, sondern aus
/// <c>%LOCALAPPDATA%\Programs\Chlaemmerli</c> (Linux: <c>~/.local/share/Programs/Chlaemmerli</c>). So startet es auch, wenn
/// das Netzlaufwerk noch nicht verbunden ist oder ein alter Versionsordner gelöscht wurde.
/// Startest du eine neuere Version, ersetzt sie die lokale Kopie.
/// </summary>
public sealed class LocalInstall(string directory)
{
    internal const string VersionFileName = "version.txt";

    public LocalInstall() : this(DefaultDirectory) { }

    public static string DefaultDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "Programs", AppFolders.Name);

    /// <summary>
    /// Nur die veröffentlichte Einzeldatei lässt sich kopieren. Unter «dotnet run» liegen daneben DLLs,
    /// ohne die die Programmdatei nicht startet.
    /// </summary>
#pragma warning disable IL3000 // Genau das leere Location ist hier das Erkennungsmerkmal.
    public static bool IsSingleFileApp => string.IsNullOrEmpty(typeof(LocalInstall).Assembly.Location);
#pragma warning restore IL3000

    public static Version CurrentVersion { get; } = typeof(LocalInstall).Assembly.GetName().Version ?? new Version(0, 0);

    public string Directory => directory;

    public string ExecutablePath => Path.Combine(directory, OperatingSystem.IsWindows() ? "Chlaemmerli.exe" : "Chlaemmerli");

    private string VersionFile => Path.Combine(directory, VersionFileName);

    public Version? InstalledVersion
    {
        get
        {
            try
            {
                return File.Exists(ExecutablePath) && Version.TryParse(File.ReadAllText(VersionFile).Trim(), out var version)
                    ? version
                    : null;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    /// <summary>Kopieren, wenn die lokale Kopie fehlt oder älter ist. Nie die Datei, aus der Chlämmerli gerade läuft.</summary>
    internal static bool NeedsCopy(string source, string target, Version sourceVersion, Version? installedVersion) =>
        !SamePath(source, target) && (installedVersion is null || sourceVersion > installedVersion);

    /// <summary>
    /// Bringt die lokale Kopie auf den Stand von <paramref name="source"/> und gibt den Pfad zurück, der im Autostart stehen soll.
    /// Lässt sich nicht kopieren (etwa weil die lokale Kopie gerade läuft), bleibt eine vorhandene Kopie in Gebrauch.
    /// </summary>
    public string Install(string source, Version sourceVersion)
    {
        if (!NeedsCopy(source, ExecutablePath, sourceVersion, InstalledVersion))
        {
            // Ein Update von GitHub ersetzt die lokale Kopie an Ort und Stelle. Dann stimmt nur noch version.txt nicht.
            if (SamePath(source, ExecutablePath) && InstalledVersion is { } installed && installed != sourceVersion)
                RecordVersion(sourceVersion);
            return ExecutablePath;
        }

        System.IO.Directory.CreateDirectory(directory);
        var temp = ExecutablePath + ".new";
        try
        {
            File.Copy(source, temp, overwrite: true);
            File.Move(temp, ExecutablePath, overwrite: true);
            File.WriteAllText(VersionFile, sourceVersion.ToString());
            Diagnostics.Write("Installation", $"Version {sourceVersion} nach {directory} kopiert.");
            return ExecutablePath;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Installation", error.Message);
            TryDelete(temp);
            if (File.Exists(ExecutablePath))
                return ExecutablePath;
            throw;
        }
    }

    private void RecordVersion(Version version)
    {
        try
        {
            File.WriteAllText(VersionFile, version.ToString());
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Installation", error.Message);
        }
    }

    /// <summary>Entfernt die lokale Kopie, ausser Chlämmerli läuft gerade daraus.</summary>
    public void Uninstall(string runningExecutable)
    {
        if (SamePath(runningExecutable, ExecutablePath))
            return;
        TryDelete(ExecutablePath);
        TryDelete(VersionFile);
        try
        {
            if (System.IO.Directory.Exists(directory) && !System.IO.Directory.EnumerateFileSystemEntries(directory).Any())
                System.IO.Directory.Delete(directory);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Installation", error.Message);
        }
    }

    internal static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Installation", error.Message);
        }
    }
}
