using System.Security.Cryptography;
using System.Text;
using Chlaemmerli.Settings;

namespace Chlaemmerli.Tests;

public sealed class UpdateCheckTests : IDisposable
{
    private const string Package = "Chlaemmerli.exe";
    private static readonly Version Current = new(0, 1, 3);
    private readonly string directory = Path.Combine(Path.GetTempPath(), "chlaemmerli-tests-" + Guid.NewGuid().ToString("N"));
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public UpdateCheckTests() => Directory.CreateDirectory(directory);

    public void Dispose()
    {
        key.Dispose();
        Directory.Delete(directory, recursive: true);
    }

    private string Staging => Path.Combine(directory, "staging");

    private AvailableUpdate? Find(Version? current = null) =>
        UpdateCheck.FindNewer(directory, current ?? Current, Package, Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));

    /// <summary>Legt einen Versionsordner an, wie Deploy.ps1 ihn schreibt.</summary>
    private string Deploy(string folderName, string content = "neu", string? signedVersion = null, ECDsa? signer = null, string header = UpdateManifest.Header)
    {
        var folder = Directory.CreateDirectory(Path.Combine(directory, folderName)).FullName;
        File.WriteAllText(Path.Combine(folder, Package), content);
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
        var manifest = Encoding.UTF8.GetBytes($"{header}\nversion {signedVersion ?? folderName}\n{hash} *{Package}\n");
        File.WriteAllBytes(Path.Combine(folder, UpdateManifest.FileName), manifest);
        File.WriteAllText(Path.Combine(folder, UpdateManifest.SignatureName),
            Convert.ToBase64String((signer ?? key).SignData(manifest, HashAlgorithmName.SHA256)));
        return folder;
    }

    [Fact]
    public void FindNewer_PicksTheHighestSignedVersionWithAPackage()
    {
        Deploy("0.1.0");
        Deploy("0.2.0");
        File.Delete(Path.Combine(Deploy("0.3.0"), Package)); // ohne Paket (Deploy läuft noch) zählt nicht
        Directory.CreateDirectory(Path.Combine(directory, "latest"));
        Directory.CreateDirectory(Path.Combine(directory, "0.10.0-beta"));

        var update = Find();
        Assert.NotNull(update);
        Assert.Equal(new Version(0, 2, 0), update.Version);
        Assert.Equal(Path.Combine(directory, "0.2.0", Package), update.PackagePath);
        Assert.Null(Find(new Version(0, 2, 0)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"Z:\gibt\es\nicht")]
    public void FindNewer_WithoutFolder_ReturnsNull(string? folder) =>
        Assert.Null(UpdateCheck.FindNewer(folder, new Version(0, 1, 0), Package, "unbenutzt"));

    [Fact]
    public void FindNewer_SkipsAnUnsignedFolderAndKeepsTheSignedOne()
    {
        Deploy("0.2.0");
        var forged = Directory.CreateDirectory(Path.Combine(directory, "99.0.0")).FullName;
        File.WriteAllText(Path.Combine(forged, Package), "fremd");
        File.WriteAllText(Path.Combine(forged, "SHA256SUMS.txt"), "egal");
        Assert.Equal(new Version(0, 2, 0), Find()?.Version);
    }

    [Fact]
    public void FindNewer_RejectsAnotherKey()
    {
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Deploy("99.0.0", signer: other);
        Assert.Null(Find());
    }

    [Fact]
    public void FindNewer_RejectsAnOldSignedVersionInAHigherFolder()
    {
        Deploy("99.0.0", signedVersion: "0.1.0");
        Assert.Null(Find());
    }

    [Theory]
    [InlineData(UpdateManifest.FileName, "chlaemmerli-update-1\nversion 0.2.0\n")]
    [InlineData(UpdateManifest.SignatureName, "kein Base64!")]
    [InlineData(UpdateManifest.SignatureName, "")]
    public void FindNewer_RejectsChangedFiles(string file, string content)
    {
        File.WriteAllText(Path.Combine(Deploy("0.2.0"), file), content);
        Assert.Null(Find());
    }

    [Fact]
    public void FindNewer_RejectsAnUnknownFormatAndOversizedLists()
    {
        Deploy("0.2.0", header: "chlaemmerli-update-2");
        File.WriteAllBytes(Path.Combine(Deploy("0.3.0"), UpdateManifest.FileName), new byte[1 << 20]);
        Assert.Null(Find());
    }

    [Fact]
    public void FindNewer_WithBrokenPublicKey_ReturnsNull()
    {
        Deploy("0.2.0");
        Assert.Null(UpdateCheck.FindNewer(directory, Current, Package, "AAAA"));
    }

    [Fact]
    public void BuildsWithoutAKey_DoNotUseTheTeamDirectory() => Assert.False(UpdateCheck.SupportsTeamDirectory);

    [Fact]
    public async Task Prepare_CopiesTheVerifiedPackageAndRemovesOldCopies()
    {
        Deploy("0.2.0", "inhalt");
        var old = Directory.CreateDirectory(Path.Combine(Staging, "0.1.0")).FullName;

        var executable = await UpdateCheck.PrepareAsync(Find()!, Staging);

        Assert.Equal(Path.Combine(Staging, "0.2.0", Package), executable);
        Assert.Equal("inhalt", File.ReadAllText(executable));
        Assert.False(Directory.Exists(old));
        if (!OperatingSystem.IsWindows())
            Assert.True(File.GetUnixFileMode(executable).HasFlag(UnixFileMode.UserExecute));
    }

    [Fact]
    public async Task Prepare_RejectsAPackageReplacedAfterTheCheck()
    {
        Deploy("0.2.0");
        var update = Find()!;
        File.WriteAllText(update.PackagePath, "ausgetauscht");
        await Assert.ThrowsAsync<InvalidDataException>(() => UpdateCheck.PrepareAsync(update, Staging));
        Assert.Empty(Directory.EnumerateFiles(Staging, "*", SearchOption.AllDirectories));
    }
}
