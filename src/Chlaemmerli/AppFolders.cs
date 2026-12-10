namespace Chlaemmerli;

/// <summary>
/// Datenordner der App: Einstellungen und Log unter <c>%APPDATA%\Chlaemmerli</c> (Linux: <c>~/.config/Chlaemmerli</c>),
/// Chlämmerli AI unter <c>%LOCALAPPDATA%\Chlaemmerli\ai</c> (Linux: <c>~/.local/share/Chlaemmerli/ai</c>).
/// </summary>
internal static class AppFolders
{
    /// <summary>Technischer Name ohne Umlaut, für Ordner, Dateien und Registry. Angezeigt wird «Chlämmerli».</summary>
    internal const string Name = "Chlaemmerli";

    internal static string Roaming { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify), Name);

    internal static string Local { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), Name);
}
