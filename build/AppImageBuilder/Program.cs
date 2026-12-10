// Baut ein AppImage (Typ 2) ohne Linux-Werkzeuge: AppImage-Laufzeit + angehängtes SquashFS-Image des AppDir.
// Aufruf: AppImageBuilder <AppDir> <Laufzeit> <Ausgabe> [ausführbare Datei relativ zum AppDir] ...
using DiscUtils;
using DiscUtils.SquashFs;

if (args.Length < 3)
{
    Console.Error.WriteLine("Aufruf: AppImageBuilder <AppDir> <runtime-x86_64> <Ausgabe.AppImage> [ausführbare Dateien …]");
    return 2;
}

var appDir = Path.GetFullPath(args[0]);
var runtime = Path.GetFullPath(args[1]);
var output = Path.GetFullPath(args[2]);
var executables = args.Skip(3).Select(p => p.Replace('\\', '/')).ToHashSet(StringComparer.Ordinal);

const UnixFilePermissions Directory755 =
    UnixFilePermissions.OwnerAll | UnixFilePermissions.GroupRead | UnixFilePermissions.GroupExecute |
    UnixFilePermissions.OthersRead | UnixFilePermissions.OthersExecute;
const UnixFilePermissions File644 =
    UnixFilePermissions.OwnerRead | UnixFilePermissions.OwnerWrite | UnixFilePermissions.GroupRead | UnixFilePermissions.OthersRead;

var runtimeBytes = File.ReadAllBytes(runtime);
// ELF-Kopf und AppImage-Kennung «AI\x02» an Offset 8.
if (runtimeBytes.Length < 16 || runtimeBytes[0] != 0x7F || runtimeBytes[1] != (byte)'E' ||
    runtimeBytes[8] != (byte)'A' || runtimeBytes[9] != (byte)'I' || runtimeBytes[10] != 2)
{
    Console.Error.WriteLine($"Keine AppImage-Typ-2-Laufzeit: {runtime}");
    return 1;
}

var builder = new SquashFileSystemBuilder();
var timestamp = DateTime.UtcNow;
var seenExecutables = new HashSet<string>(StringComparer.Ordinal);
var streams = new List<Stream>();
try
{
    foreach (var entry in Directory.EnumerateFileSystemEntries(appDir, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        var relative = Path.GetRelativePath(appDir, entry).Replace('\\', '/');
        var attributes = File.GetAttributes(entry);
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            Console.Error.WriteLine($"Verknüpfungen werden nicht unterstützt: {relative}");
            return 1;
        }
        if (attributes.HasFlag(FileAttributes.Directory))
        {
            builder.AddDirectory(relative, 0, 0, Directory755, timestamp);
            continue;
        }
        var executable = executables.Contains(relative);
        if (executable)
            seenExecutables.Add(relative);
        var stream = File.OpenRead(entry);
        streams.Add(stream);
        builder.AddFile(relative, stream, 0, 0, executable ? Directory755 : File644, timestamp);
    }

    var missing = executables.Except(seenExecutables).ToList();
    if (missing.Count > 0)
    {
        Console.Error.WriteLine($"Ausführbare Dateien fehlen im AppDir: {string.Join(", ", missing)}");
        return 1;
    }

    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    var image = output + ".squashfs";
    var temp = output + ".tmp";
    try
    {
        // DiscUtils schreibt ab Position 0 des Streams, deshalb das Image erst separat bauen.
        using (var squashfs = File.Create(image))
            builder.Build(squashfs);
        using (var file = File.Create(temp))
        {
            file.Write(runtimeBytes);
            // Die Laufzeit sucht das Image direkt hinter ihrem ELF-Ende.
            using var squashfs = File.OpenRead(image);
            squashfs.CopyTo(file);
        }
        File.Move(temp, output, overwrite: true);
    }
    finally
    {
        File.Delete(image);
        File.Delete(temp);
    }
}
finally
{
    foreach (var stream in streams)
        stream.Dispose();
}

Console.WriteLine($"AppImage geschrieben: {output} ({new FileInfo(output).Length:N0} Bytes)");
return 0;
