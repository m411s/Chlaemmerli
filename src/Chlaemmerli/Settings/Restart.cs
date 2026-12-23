using System.Diagnostics;

namespace Chlaemmerli.Settings;

/// <summary>Übergabe an die neue Version nach einem Update (siehe <see cref="GitHubUpdate"/>).</summary>
internal static class Restart
{
    /// <summary>Startet die neue Version, nachdem dieser Prozess beendet ist (sonst greift die Einzelinstanz-Sperre).</summary>
    public const string WaitForArgument = "--wait-for";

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
