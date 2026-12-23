using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Chlaemmerli.Settings;

/// <summary>
/// Signierte Liste der Pakete in einem Versionsordner des Team-Ordners. Deploy.ps1 schreibt <c>UPDATE.txt</c> und die Signatur
/// <c>UPDATE.sig</c> (ECDSA P-256, SHA-256, Base64). Der öffentliche Schlüssel kommt beim Bauen in die App. Wer nur in den
/// Team-Ordner schreiben kann, kann deshalb keine Version unterschieben. Auch die Version ist signiert, sonst liesse sich ein
/// altes, echtes Paket in einen Ordner mit höherer Nummer legen.
/// </summary>
internal static class UpdateManifest
{
    internal const string FileName = "UPDATE.txt";
    internal const string SignatureName = "UPDATE.sig";
    internal const string Header = "chlaemmerli-update-1";
    private const string VersionPrefix = "version ";
    private const int MaxBytes = 64 * 1024;

    /// <summary>Öffentlicher Schlüssel (SubjectPublicKeyInfo, Base64) aus dem Assembly-Metadatum <c>UpdatePublicKey</c>, sonst null.</summary>
    internal static string? PublicKey { get; } = typeof(UpdateManifest).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(a => a.Key == "UpdatePublicKey")?.Value is { Length: > 0 } key ? key : null;

    /// <summary>
    /// SHA-256 von <paramref name="packageName"/>, wenn die Liste in <paramref name="folder"/> gültig signiert ist und zu
    /// <paramref name="version"/> gehört. Sonst null, der Grund steht im Log.
    /// </summary>
    internal static string? FindVerifiedHash(string folder, Version version, string packageName, string publicKey)
    {
        try
        {
            var manifest = ReadSmall(Path.Combine(folder, FileName));
            var signature = Convert.FromBase64String(Encoding.ASCII.GetString(ReadSmall(Path.Combine(folder, SignatureName))));
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            if (!key.VerifyData(manifest, signature, HashAlgorithmName.SHA256))
                return Reject(folder, "Die Signatur stimmt nicht.");

            var text = Encoding.UTF8.GetString(manifest);
            var lines = text.Split('\n');
            if (lines.Length < 3 || lines[0].TrimEnd('\r') != Header || !lines[1].StartsWith(VersionPrefix, StringComparison.Ordinal) ||
                !Version.TryParse(lines[1][VersionPrefix.Length..].Trim(), out var signedVersion))
                return Reject(folder, $"{FileName} hat ein unbekanntes Format.");
            if (signedVersion != version)
                return Reject(folder, $"Signiert ist Version {signedVersion}.");
            return GitHubUpdate.FindHash(text, packageName) ?? Reject(folder, $"{packageName} fehlt in {FileName}.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException or CryptographicException or InvalidDataException)
        {
            return Reject(folder, error.Message);
        }
    }

    private static string? Reject(string folder, string reason)
    {
        Diagnostics.Write("Update", $"{folder} wird nicht angeboten: {reason}");
        return null;
    }

    private static byte[] ReadSmall(string path)
    {
        using var file = File.OpenRead(path);
        var buffer = new byte[MaxBytes + 1];
        var length = file.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return length <= MaxBytes ? buffer[..length] : throw new InvalidDataException($"{Path.GetFileName(path)} ist zu gross.");
    }
}
