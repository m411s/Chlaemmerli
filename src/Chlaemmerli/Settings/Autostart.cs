using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace Chlaemmerli.Settings;

/// <summary>
/// Startet Chlämmerli bei der Anmeldung – über den Mechanismus des jeweiligen Betriebssystems:
/// Windows: HKCU\…\Run, Linux: XDG-Autostart (~/.config/autostart), macOS: LaunchAgent (~/Library/LaunchAgents).
/// </summary>
public static class Autostart
{
    public const string Argument = "--autostart";
    internal const string WindowsRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string WindowsValueName = "Chlaemmerli";

    /// <summary>Nur die veröffentlichte Einzeldatei unter Windows, Linux oder macOS lässt sich für den Autostart einrichten.</summary>
    public static bool IsSupported =>
        (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()) && LocalInstall.IsSingleFileApp;

    internal const string MacLabel = "ch.chlaemmerli.app";

    /// <summary>
    /// Pfad der laufenden Programmdatei, etwa auf der Dateifreigabe. In einem AppImage zeigt ProcessPath in den
    /// temporären Mount (/tmp/.mount_…); dann zählt die AppImage-Datei selbst, die die Laufzeit in APPIMAGE meldet.
    /// </summary>
    public static string ExecutablePath => ResolveExecutable(Environment.ProcessPath, Environment.GetEnvironmentVariable("APPIMAGE"));

    internal static string ResolveExecutable(string? processPath, string? appImage) =>
        OperatingSystem.IsLinux() && !string.IsNullOrWhiteSpace(appImage) && File.Exists(appImage)
            ? appImage
            : processPath ?? throw new InvalidOperationException("Programmpfad unbekannt.");

    public static bool IsEnabled()
    {
        if (OperatingSystem.IsWindows())
            return ReadWindowsCommand() is not null;
        if (OperatingSystem.IsLinux())
            return File.Exists(LinuxDesktopPath);
        if (OperatingSystem.IsMacOS())
            return File.Exists(MacLaunchAgentPath);
        return false;
    }

    /// <summary>
    /// Einschalten kopiert Chlämmerli in den lokalen Programmordner und trägt diese Kopie ein.
    /// Ausschalten entfernt den Eintrag und die lokale Kopie.
    /// </summary>
    public static void SetEnabled(bool enabled)
    {
        if (!IsSupported)
            throw new PlatformNotSupportedException(Texts.L("Autostart geht nur mit der veröffentlichten App unter Windows, Linux oder macOS."));
        var install = new LocalInstall();
        if (enabled)
        {
            Register(install.Install(ExecutablePath, LocalInstall.CurrentVersion));
        }
        else
        {
            Unregister();
            install.Uninstall(ExecutablePath);
        }
    }

    /// <summary>
    /// Beim Start: Ist der Autostart an, die lokale Kopie auf diese Version bringen (falls neuer) und den Eintrag
    /// auf die lokale Kopie richten. So genügt nach einem Deploy ein Start über «latest\Chlaemmerli.lnk».
    /// </summary>
    public static void RefreshIfEnabled()
    {
        try
        {
            if (IsSupported && IsEnabled())
                Register(new LocalInstall().Install(ExecutablePath, LocalInstall.CurrentVersion));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or InvalidOperationException)
        {
            Diagnostics.Write("Autostart", error.Message);
        }
    }

    internal static string WindowsCommand(string executable) => $"\"{executable}\" {Argument}";

    internal static string LinuxDesktopPath
    {
        get
        {
            var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (string.IsNullOrWhiteSpace(config))
                config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
            return Path.Combine(config, "autostart", "chlaemmerli.desktop");
        }
    }

    internal static string LinuxDesktopEntry(string executable) => $"""
        [Desktop Entry]
        Type=Application
        Name=Chlämmerli
        Comment=Tipps, Witze und Sprüche rund um Software-Entwicklung
        Exec={QuoteDesktopExec(executable)} {Argument}
        Terminal=false
        X-GNOME-Autostart-enabled=true

        """;

    internal static string MacLaunchAgentPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", MacLabel + ".plist");

    /// <summary>
    /// launchd startet die Programmdatei bei der Anmeldung. Die lokale Kopie liegt ohne .app-Bündel da; das Symbol im Dock
    /// blendet Chlämmerli selbst aus (siehe Program.BuildAvaloniaApp).
    /// </summary>
    internal static string MacLaunchAgent(string executable) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
          <key>Label</key>
          <string>{MacLabel}</string>
          <key>ProgramArguments</key>
          <array>
            <string>{SecurityElement.Escape(executable)}</string>
            <string>{Argument}</string>
          </array>
          <key>RunAtLoad</key>
          <true/>
          <key>ProcessType</key>
          <string>Interactive</string>
        </dict>
        </plist>

        """;

    /// <summary>Quoting nach der Desktop-Entry-Spezifikation: in doppelten Anführungszeichen, mit \ vor " ` $ und \.</summary>
    internal static string QuoteDesktopExec(string value)
    {
        var escaped = value.Replace(@"\", @"\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$");
        return "\"" + escaped.Replace("%", "%%") + "\"";
    }

    private static void WriteOrDelete(string path, string? content)
    {
        if (content is null)
        {
            if (File.Exists(path))
                File.Delete(path);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    [SupportedOSPlatform("windows")]
    private static string? ReadWindowsCommand()
    {
        using var key = Registry.CurrentUser.OpenSubKey(WindowsRunKey);
        return key?.GetValue(WindowsValueName) as string;
    }

    private static void Register(string executable)
    {
        if (OperatingSystem.IsWindows())
        {
            var command = WindowsCommand(executable);
            if (ReadWindowsCommand() == command)
                return;
            using var key = Registry.CurrentUser.CreateSubKey(WindowsRunKey, writable: true);
            key.SetValue(WindowsValueName, command, RegistryValueKind.String);
        }
        else if (OperatingSystem.IsLinux())
        {
            WriteOrDelete(LinuxDesktopPath, LinuxDesktopEntry(executable));
        }
        else if (OperatingSystem.IsMacOS())
        {
            WriteOrDelete(MacLaunchAgentPath, MacLaunchAgent(executable));
        }
    }

    private static void Unregister()
    {
        if (OperatingSystem.IsWindows())
        {
            using var key = Registry.CurrentUser.OpenSubKey(WindowsRunKey, writable: true);
            key?.DeleteValue(WindowsValueName, throwOnMissingValue: false);
        }
        else if (OperatingSystem.IsLinux())
        {
            WriteOrDelete(LinuxDesktopPath, null);
        }
        else if (OperatingSystem.IsMacOS())
        {
            WriteOrDelete(MacLaunchAgentPath, null);
        }
    }
}
