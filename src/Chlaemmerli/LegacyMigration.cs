using System.Runtime.Versioning;
using Chlaemmerli.Settings;
using Microsoft.Win32;

namespace Chlaemmerli;

/// <summary>
/// Übernimmt einmalig, was Version 0.10 und älter (damals «Clippy») hinterlassen hat: Datenordner, Autostart und die
/// lokale Kopie. Kann weg, wenn niemand mehr 0.10 oder älter hat.
/// </summary>
internal static class LegacyMigration
{
    private const string LegacyParent = "inova";
    private const string LegacyName = "Clippy";

    /// <summary>Instanzname der alten Version, damit eine noch laufende alte Büroklammer erkannt wird.</summary>
    internal static string LegacyInstanceName => LegacyParent + "." + LegacyName + "." + Environment.UserName;

    /// <summary>Läuft vor allem anderen, sonst legt das Log den neuen Ordner schon an.</summary>
    internal static void Run()
    {
        MoveDataFolder(Path.Combine(FolderOf(Environment.SpecialFolder.ApplicationData), LegacyParent), AppFolders.Roaming);
        RenameFile(Path.Combine(AppFolders.Roaming, "clippy.log"), Diagnostics.LogPath);
        MoveDataFolder(Path.Combine(FolderOf(Environment.SpecialFolder.LocalApplicationData), LegacyParent), AppFolders.Local);

        var autostartWasOn = RemoveLegacyAutostart();
        RemoveLegacyLocalInstall(Path.Combine(FolderOf(Environment.SpecialFolder.LocalApplicationData), "Programs", LegacyName),
            Environment.ProcessPath);
        if (!autostartWasOn || !Autostart.IsSupported)
            return;
        try
        {
            Autostart.SetEnabled(true);
            Diagnostics.Write("Umbenennung", "Autostart auf Chlämmerli umgestellt.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException
                                          or InvalidOperationException or PlatformNotSupportedException)
        {
            Diagnostics.Write("Umbenennung", error.Message);
        }
    }

    /// <summary>Verschiebt <c>&lt;legacyParent&gt;\Clippy</c> nach <paramref name="target"/>, sofern es dort noch nichts gibt.</summary>
    internal static void MoveDataFolder(string legacyParent, string target)
    {
        var source = Path.Combine(legacyParent, LegacyName);
        try
        {
            if (!Directory.Exists(source) || Directory.Exists(target))
                return;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            Directory.Move(source, target);
            if (!Directory.EnumerateFileSystemEntries(legacyParent).Any())
                Directory.Delete(legacyParent);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Umbenennung", error.Message);
        }
    }

    /// <summary>Entfernt die alte lokale Kopie für den Autostart, ausser die App läuft gerade daraus.</summary>
    internal static void RemoveLegacyLocalInstall(string directory, string? runningExecutable)
    {
        var executable = Path.Combine(directory, OperatingSystem.IsWindows() ? LegacyName + ".exe" : LegacyName);
        if (runningExecutable is not null && LocalInstall.SamePath(runningExecutable, executable))
            return;
        try
        {
            if (!Directory.Exists(directory))
                return;
            foreach (var file in new[] { executable, Path.Combine(directory, LocalInstall.VersionFileName) })
                if (File.Exists(file))
                    File.Delete(file);
            if (!Directory.EnumerateFileSystemEntries(directory).Any())
                Directory.Delete(directory);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Umbenennung", error.Message);
        }
    }

    /// <summary>Entfernt den Autostart-Eintrag der alten Version. True, wenn es einen gab.</summary>
    private static bool RemoveLegacyAutostart()
    {
        try
        {
            if (OperatingSystem.IsWindows())
                return RemoveLegacyRunValue();
            if (OperatingSystem.IsLinux())
            {
                var file = Path.Combine(Path.GetDirectoryName(Autostart.LinuxDesktopPath)!, LegacyParent + "-clippy.desktop");
                if (!File.Exists(file))
                    return false;
                File.Delete(file);
                return true;
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Diagnostics.Write("Umbenennung", error.Message);
        }
        return false;
    }

    [SupportedOSPlatform("windows")]
    private static bool RemoveLegacyRunValue()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Autostart.WindowsRunKey, writable: true);
        if (key?.GetValue(LegacyName) is null)
            return false;
        key.DeleteValue(LegacyName, throwOnMissingValue: false);
        return true;
    }

    private static void RenameFile(string source, string target)
    {
        try
        {
            if (File.Exists(source) && !File.Exists(target))
                File.Move(source, target);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Umbenennung", error.Message);
        }
    }

    private static string FolderOf(Environment.SpecialFolder folder) =>
        Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);
}
