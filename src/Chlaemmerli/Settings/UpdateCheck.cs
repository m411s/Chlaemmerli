using System.Diagnostics;

namespace Chlaemmerli.Settings;

/// <summary>Eine neuere Version im Team-Ordner, wie sie Deploy.ps1 ablegt: <c>&lt;Ordner&gt;\&lt;Version&gt;\Chlaemmerli.exe</c>.</summary>
public sealed record AvailableUpdate(Version Version, string ExecutablePath);

public static class UpdateCheck
{
    /// <summary>Startet die neue Version, nachdem dieser Prozess beendet ist (sonst greift die Einzelinstanz-Sperre).</summary>
    public const string WaitForArgument = "--wait-for";

    /// <summary>Paketname je System: Windows die EXE, Linux das AppImage.</summary>
    internal static string PackageName => OperatingSystem.IsWindows() ? "Chlaemmerli.exe" : "Chlaemmerli-x86_64.AppImage";

    /// <summary>Höchste Version im Ordner, die neuer ist als <paramref name="current"/>, oder null.</summary>
    public static AvailableUpdate? FindNewer(string? directory, Version current, string? packageName = null)
    {
        if (string.IsNullOrWhiteSpace(directory))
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
                var package = Path.Combine(folder, packageName ?? PackageName);
                if (File.Exists(package))
                    best = new AvailableUpdate(version, package);
            }
            return best;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Update", error.Message);
            return null;
        }
    }

    /// <summary>Startet die neue Version. Sie wartet, bis dieser Prozess beendet ist.</summary>
    public static void Launch(AvailableUpdate update)
    {
        var start = new ProcessStartInfo(update.ExecutablePath) { UseShellExecute = false };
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
