using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace Chlaemmerli;

/// <summary>
/// Erkennt, ob gerade ein ungünstiger Moment für die Büroklammer ist: Präsentation, Vollbild-Anwendung oder Anruf.
/// Nur unter Windows. Andere Systeme gelten immer als frei.
/// </summary>
internal static class Presence
{
    internal const string ConsentStore = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore";

    /// <summary>Warum Chlämmerli gerade schweigt, oder null, wenn es reden darf.</summary>
    internal static string? BusyReason()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        try
        {
            if (SHQueryUserNotificationState(out var state) == 0 && DescribeNotificationState(state) is { } reason)
                return reason;
            if (IsDeviceInUse("microphone"))
                return "Mikrofon in Gebrauch";
            if (IsDeviceInUse("webcam"))
                return "Kamera in Gebrauch";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException
                                          or ExternalException or EntryPointNotFoundException)
        {
            Diagnostics.Write("Nicht stören", error.Message);
        }
        return null;
    }

    /// <summary>Wertet SHQueryUserNotificationState aus. Auch Windows meldet in diesen Zuständen keine Benachrichtigungen.</summary>
    internal static string? DescribeNotificationState(int state) => state switch
    {
        1 => "Bildschirm gesperrt", // QUNS_NOT_PRESENT
        2 => "Vollbild-Anwendung", // QUNS_BUSY
        3 => "Vollbild-Spiel oder -Video", // QUNS_RUNNING_D3D_FULL_SCREEN
        4 => "Präsentationsmodus", // QUNS_PRESENTATION_MODE
        6 => "Ruhezeit", // QUNS_QUIET_TIME
        _ => null // 5 = QUNS_ACCEPTS_NOTIFICATIONS, 7 = QUNS_APP
    };

    /// <summary>Windows trägt bei jeder Mikrofon- und Kameranutzung Start und Ende ein. Ende 0 heisst: läuft noch.</summary>
    internal static bool IsInUse(object? start, object? stop) =>
        start is long begun && begun > 0 && stop is long ended && ended == 0;

    [SupportedOSPlatform("windows")]
    private static bool IsDeviceInUse(string capability)
    {
        using var root = Registry.CurrentUser.OpenSubKey(ConsentStore + "\\" + capability);
        return root is not null && AnyInUse(root, depth: 0);
    }

    // Apps aus dem Store stehen direkt darunter, klassische Programme (Teams, Zoom, Browser) unter «NonPackaged».
    [SupportedOSPlatform("windows")]
    private static bool AnyInUse(RegistryKey key, int depth)
    {
        foreach (var name in key.GetSubKeyNames())
        {
            using var child = key.OpenSubKey(name);
            if (child is null)
                continue;
            if (IsInUse(child.GetValue("LastUsedTimeStart"), child.GetValue("LastUsedTimeStop")))
                return true;
            if (depth == 0 && name == "NonPackaged" && AnyInUse(child, depth + 1))
                return true;
        }
        return false;
    }

    /// <summary>Zeit seit der letzten Tastatur- oder Mauseingabe. Null, wenn unbekannt (Linux).</summary>
    internal static TimeSpan? IdleTime()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        if (!GetLastInputInfo(ref info))
            return null;
        // Beide Zähler laufen nach 49,7 Tagen über; die Differenz als uint bleibt trotzdem richtig.
        return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);
}
