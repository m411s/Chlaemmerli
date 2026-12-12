using Avalonia;

namespace Chlaemmerli;

internal static class Program
{
    /// <summary>Nur Windows: Ein zweiter Start meldet sich hierüber, damit die laufende Büroklammer einen Tipp zeigt.</summary>
    internal static EventWaitHandle? ActivationSignal { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        // Nach «Jetzt aktualisieren» zuerst warten, bis die alte Version beendet ist.
        Settings.UpdateCheck.WaitForPreviousInstance(args);
        Settings.GitHubUpdate.DeleteLeftovers(Settings.Autostart.ExecutablePath);
        var instanceName = InstanceName(Environment.UserName, OperatingSystem.IsWindows());
        using var mutex = new Mutex(true, instanceName, out var ownsMutex);
        if (!ownsMutex)
        {
            Activate(instanceName);
            return 0;
        }
        if (ActivateLegacyInstance() || IsSessionInstanceRunning())
        {
            mutex.ReleaseMutex();
            return 0;
        }
        LegacyMigration.Run();

        using var activation = OperatingSystem.IsWindows()
            ? new EventWaitHandle(false, EventResetMode.AutoReset, instanceName + ".Activate")
            : null;
        ActivationSignal = activation;
        try
        {
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, lifetime =>
                lifetime.ShutdownMode = Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
        }
        finally
        {
            ActivationSignal = null;
            mutex.ReleaseMutex();
        }
    }

    /// <summary>
    /// Name der Einzelinstanz-Sperre. Unter Linux und macOS gilt eine benannte Mutex ohne «Global\» nur in der Unix-Sitzung,
    /// die sie angelegt hat: Der Autostart läuft in der Sitzung der Anmeldung, ein Start aus dem App-Menü in der von
    /// GNOME Shell. Ohne das Präfix liefen dann zwei Büroklammern. Der Benutzername im Namen trennt die Benutzer.
    /// Unter Windows hiesse «Global\» «für alle Sitzungen des Rechners», dort bleibt der Name wie bisher.
    /// </summary>
    internal static string InstanceName(string userName, bool windows) =>
        (windows ? "" : @"Global\") + AppFolders.Name + "." + userName;

    /// <summary>Nur Linux und macOS: Läuft in dieser Sitzung noch Version 0.14.0 oder älter (Sperre ohne «Global\»), endet diese Instanz.</summary>
    private static bool IsSessionInstanceRunning()
    {
        if (OperatingSystem.IsWindows() || !Mutex.TryOpenExisting(InstanceName(Environment.UserName, windows: true), out var older))
            return false;
        older.Dispose();
        return true;
    }

    private static void Activate(string instanceName)
    {
        if (OperatingSystem.IsWindows() && EventWaitHandle.TryOpenExisting(instanceName + ".Activate", out var existing))
            using (existing)
                existing.Set();
    }

    /// <summary>Läuft noch Version 0.10 oder älter («Clippy», anderer Instanzname), bekommt sie den Tipp, und diese Instanz endet.</summary>
    private static bool ActivateLegacyInstance()
    {
        if (!Mutex.TryOpenExisting(LegacyMigration.LegacyInstanceName, out var legacy))
            return false;
        legacy.Dispose();
        Activate(LegacyMigration.LegacyInstanceName);
        return true;
    }

    // Wird auch vom Avalonia-Designer verwendet.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            // macOS: nur in der Menüleiste, kein Symbol im Dock. Gilt auch für die lokale Kopie ohne .app-Bündel.
            .With(new MacOSPlatformOptions { ShowInDock = false })
            .LogToTrace();
}
