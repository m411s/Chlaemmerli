namespace Chlaemmerli;

/// <summary>Schreibt Hinweise in eine Logdatei neben den Einstellungen. Fehler beim Schreiben werden ignoriert.</summary>
internal static class Diagnostics
{
    private static readonly Lock Gate = new();

    /// <summary>Die Tests lenken das Log um, damit es nicht im Log der installierten App landet.</summary>
    internal static string LogPath { get; set; } = Path.Combine(AppFolders.Roaming, "chlaemmerli.log");

    internal static void Write(string area, string message)
    {
        System.Diagnostics.Trace.WriteLine($"[{area}] {message}");
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                var info = new FileInfo(LogPath);
                if (info.Exists && info.Length > 512 * 1024)
                    info.Delete();
                File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{area}] {message}{Environment.NewLine}");
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Protokollieren darf die App nie stören.
        }
    }
}
