using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Security.Cryptography;
using LLama.Native;

namespace Chlaemmerli.Ai;

/// <summary>
/// Die nativen llama.cpp-Bibliotheken stecken als ZIP in der App. Beim ersten Gebrauch werden sie nach
/// <c>%LOCALAPPDATA%\Chlaemmerli\ai\llama-&lt;Prüfsumme&gt;</c> entpackt (macOS: <c>~/Library/Application Support/Chlaemmerli/ai</c>),
/// und LLamaSharp lädt die passende AVX-Stufe von dort.
/// </summary>
internal static class LlamaRuntime
{
    private const string ResourceName = "Chlaemmerli.llama-runtime.zip";
    private const string CompleteMarker = ".complete";
    private static readonly Lock Gate = new();
    private static bool configured;

    internal static string BaseDirectory { get; } = Path.Combine(AppFolders.Local, "ai");

    private const string FolderPrefix = "llama-";

    /// <summary>Muss vor dem ersten Aufruf von LLamaSharp laufen. Mehrfache Aufrufe schaden nicht.</summary>
    internal static void Configure()
    {
        lock (Gate)
        {
            if (configured)
                return;
            if (MissingSystemLibrary(name => NativeLibrary.TryLoad(name, out _)) is { } missing)
                throw new AiUnavailableException(missing);
            string directory;
            using (var zip = OpenZip())
                directory = Path.Combine(BaseDirectory, FolderName(zip));
            Extract(directory);
            RemoveOtherVersions(BaseDirectory, directory);
            var variant = PickVariant(directory, SupportedLevels())
                          ?? throw new InvalidOperationException($"Keine passende llama.cpp-Bibliothek in {directory}.");
            var (llama, mtmd) = LibraryNames();
            NativeLibraryConfig.All.WithLibrary(Path.Combine(variant, llama), Path.Combine(variant, mtmd));
            Diagnostics.Write("Chlämmerli AI", "llama.cpp aus " + variant);
            configured = true;
        }
    }

    /// <summary>
    /// llama.cpp für Linux braucht OpenMP aus GCC (<c>libgomp.so.1</c>). Auf vielen Desktops ist es da, auf schlanken
    /// Installationen nicht. Ohne diese Prüfung meldet LLamaSharp nur «native library cannot be loaded».
    /// </summary>
    /// <returns>Hinweis für den Benutzer, oder null wenn alles da ist.</returns>
    internal static string? MissingSystemLibrary(Func<string, bool> canLoad, bool? linux = null)
    {
        if (!(linux ?? OperatingSystem.IsLinux()) || canLoad("libgomp.so.1"))
            return null;
        return Texts.L("Mir fehlt unter Linux die Bibliothek libgomp.so.1 (OpenMP). Unter Ubuntu und Debian installierst du sie mit " +
                       "«sudo apt install libgomp1», unter Fedora mit «sudo dnf install libgomp». Danach geht «Frag Chlämmerli» sofort.");
    }

    private static Stream OpenZip() =>
        typeof(LlamaRuntime).Assembly.GetManifestResourceStream(ResourceName)
        ?? throw new InvalidOperationException("Diese Version von Chlämmerli enthält kein llama.cpp für dieses System.");

    /// <summary>
    /// LLamaSharp hat keine Assembly-Version (immer 0.0.0.0). Der Ordner heisst deshalb nach dem Inhalt der ZIP. So nimmt
    /// eine neue Version von Chlämmerli mit anderem llama.cpp nicht die alten Bibliotheken, die schon entpackt sind.
    /// </summary>
    internal static string FolderName(Stream zip) => FolderPrefix + Convert.ToHexStringLower(SHA256.HashData(zip))[..16];

    /// <summary>Löscht entpackte Bibliotheken früherer Versionen. Was noch geladen ist (eine alte Instanz läuft), bleibt stehen.</summary>
    internal static void RemoveOtherVersions(string baseDirectory, string keep)
    {
        foreach (var old in Directory.EnumerateDirectories(baseDirectory, FolderPrefix + "*"))
        {
            if (Path.GetFullPath(old) == Path.GetFullPath(keep))
                continue;
            try
            {
                Directory.Delete(old, recursive: true);
                Diagnostics.Write("Chlämmerli AI", "Alte Bibliotheken gelöscht: " + old);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Beim nächsten Mal wieder versuchen.
            }
        }
    }

    private static void Extract(string directory)
    {
        if (File.Exists(Path.Combine(directory, CompleteMarker)))
            return;
        using var zip = OpenZip();
        var temp = directory + ".tmp-" + Guid.NewGuid().ToString("N");
        ZipFile.ExtractToDirectory(zip, temp);
        File.WriteAllText(Path.Combine(temp, CompleteMarker), "");
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true); // halb entpackt von einem früheren Versuch
        Directory.Move(temp, directory);
    }

    private static (string Llama, string Mtmd) LibraryNames() =>
        OperatingSystem.IsWindows() ? ("llama.dll", "mtmd.dll")
        : OperatingSystem.IsMacOS() ? ("libllama.dylib", "libmtmd.dylib")
        : ("libllama.so", "libmtmd.so");

    /// <summary>
    /// Unterordner, die für diesen Prozessor in Frage kommen, der beste zuerst. Windows und Linux: AVX-Stufen, «noavx» geht
    /// immer. macOS hat keine Stufen, die Bibliotheken liegen direkt im Ordner («»). Für Intel gibt es zusätzlich eine
    /// Fassung ohne AVX («rosetta2»), für ältere Prozessoren und für Rosetta.
    /// </summary>
    internal static IReadOnlyList<string> SupportedLevels() =>
        OperatingSystem.IsMacOS()
            ? MacLevels(RuntimeInformation.ProcessArchitecture == Architecture.X64 && !Avx2.IsSupported)
            : AvxLevels();

    internal static IReadOnlyList<string> MacLevels(bool intelWithoutAvx2) => intelWithoutAvx2 ? ["rosetta2", ""] : [""];

    private static List<string> AvxLevels()
    {
        var levels = new List<string>();
        if (Avx512F.IsSupported)
            levels.Add("avx512");
        if (Avx2.IsSupported)
            levels.Add("avx2");
        if (Avx.IsSupported)
            levels.Add("avx");
        levels.Add("noavx");
        return levels;
    }

    /// <summary>Erster Unterordner aus <paramref name="levels"/>, der eine llama-Bibliothek enthält. «» ist der Ordner selbst.</summary>
    internal static string? PickVariant(string directory, IEnumerable<string> levels)
    {
        var (llama, _) = LibraryNames();
        return levels.Select(level => level.Length == 0 ? directory : Path.Combine(directory, level))
            .FirstOrDefault(candidate => File.Exists(Path.Combine(candidate, llama)));
    }
}
