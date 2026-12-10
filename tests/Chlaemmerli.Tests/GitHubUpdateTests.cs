using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Chlaemmerli.Settings;

namespace Chlaemmerli.Tests;

/// <summary>Updates aus den GitHub-Releases: Release finden, Paket prüfen, Programmdatei ersetzen.</summary>
public sealed class GitHubUpdateTests : IDisposable
{
    private const string Download = "https://github.com/m411s/Chlaemmerli/releases/download/v0.13.0/";
    private readonly string root = Path.Combine(Path.GetTempPath(), "chlaemmerli-update-" + Guid.NewGuid().ToString("N"));
    private readonly string executable;

    public GitHubUpdateTests()
    {
        Directory.CreateDirectory(root);
        executable = Path.Combine(root, "Chlaemmerli.exe");
        File.WriteAllText(executable, "alt");
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    private static string ReleaseJson(string tag = "v0.13.0", bool prerelease = false, bool draft = false, params string[] assets) =>
        JsonSerializer.Serialize(new
        {
            tag_name = tag,
            prerelease,
            draft,
            assets = (assets.Length > 0 ? assets : ["Chlaemmerli-0.13.0-win-x64.exe", "Chlaemmerli-0.13.0-x86_64.AppImage",
                    "Chlaemmerli-0.13.0-linux-x64.tar.gz", "Chlaemmerli-0.13.0-osx-arm64.zip", "Chlaemmerli-0.13.0-osx-x64.zip",
                    "SHA256SUMS.txt"])
                .Select(name => new { name, browser_download_url = Download + name })
        });

    private static GitHubRelease? Parse(string json, PackageKind kind)
    {
        using var document = JsonDocument.Parse(json);
        return GitHubUpdate.Parse(document.RootElement, kind);
    }

    [Theory]
    [InlineData(PackageKind.WindowsExe, "Chlaemmerli-0.13.0-win-x64.exe")]
    [InlineData(PackageKind.AppImage, "Chlaemmerli-0.13.0-x86_64.AppImage")]
    [InlineData(PackageKind.LinuxTar, "Chlaemmerli-0.13.0-linux-x64.tar.gz")]
    [InlineData(PackageKind.MacAppArm64, "Chlaemmerli-0.13.0-osx-arm64.zip")]
    [InlineData(PackageKind.MacAppX64, "Chlaemmerli-0.13.0-osx-x64.zip")]
    public void Parse_PicksThePackageForThisSystem(PackageKind kind, string package)
    {
        var release = Parse(ReleaseJson(), kind)!;
        Assert.Equal(new Version(0, 13, 0), release.Version);
        Assert.Equal(package, release.PackageName);
        Assert.Equal(new Uri(Download + package), release.PackageUrl);
        Assert.Equal(new Uri(Download + "SHA256SUMS.txt"), release.ChecksumsUrl);
    }

    [Fact]
    public void Parse_IgnoresPrereleasesDraftsAndReleasesWithoutPackage()
    {
        Assert.Null(Parse(ReleaseJson(prerelease: true), PackageKind.WindowsExe));
        Assert.Null(Parse(ReleaseJson(draft: true), PackageKind.WindowsExe));
        Assert.Null(Parse(ReleaseJson(tag: "v1.0.0-beta.1"), PackageKind.WindowsExe));
        Assert.Null(Parse(ReleaseJson(assets: ["Chlaemmerli-0.13.0-x86_64.AppImage"]), PackageKind.WindowsExe));
    }

    [Theory]
    [InlineData("0.12.0.0", true)]
    [InlineData("0.13.0.0", false)]
    [InlineData("0.14.0", false)]
    public async Task FindNewer_OnlyWhenTheReleaseIsNewer(string current, bool expected)
    {
        var handler = new Stub(_ => Ok(ReleaseJson()));
        var release = await GitHubUpdate.FindNewerAsync(Version.Parse(current), PackageKind.WindowsExe, new HttpClient(handler));
        Assert.Equal(expected, release is not null);
        Assert.Equal(GitHubUpdate.LatestReleaseApi, handler.Requests.Single());
    }

    [Fact]
    public async Task FindNewer_WithoutAnyRelease_FindsNothing()
    {
        var handler = new Stub(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        Assert.Null(await GitHubUpdate.FindNewerAsync(new Version(0, 12, 0), PackageKind.WindowsExe, new HttpClient(handler)));
    }

    [Fact]
    public async Task FindNewer_WhenGitHubFails_Throws()
    {
        var handler = new Stub(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            GitHubUpdate.FindNewerAsync(new Version(0, 12, 0), PackageKind.WindowsExe, new HttpClient(handler)));
    }

    [Fact]
    public async Task Install_ReplacesTheExecutableAndKeepsTheOldOneAside()
    {
        var package = Encoding.UTF8.GetBytes("neu");
        var release = Parse(ReleaseJson(), PackageKind.WindowsExe)!;
        await GitHubUpdate.InstallAsync(release, executable, PackageKind.WindowsExe, new HttpClient(Server(release.PackageName, package)));

        Assert.Equal("neu", File.ReadAllText(executable));
        Assert.Equal("alt", File.ReadAllText(executable + ".old"));
        Assert.False(File.Exists(executable + ".download"));
        Assert.False(File.Exists(executable + ".new"));
        if (!OperatingSystem.IsWindows())
            Assert.True(File.GetUnixFileMode(executable).HasFlag(UnixFileMode.UserExecute));

        GitHubUpdate.DeleteLeftovers(executable);
        Assert.False(File.Exists(executable + ".old"));
        Assert.True(File.Exists(executable));
    }

    [Fact]
    public async Task Install_WithWrongChecksum_LeavesEverythingAsItWas()
    {
        var release = Parse(ReleaseJson(), PackageKind.WindowsExe)!;
        var handler = Server(release.PackageName, Encoding.UTF8.GetBytes("neu"), checksumOf: Encoding.UTF8.GetBytes("etwas anderes"));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            GitHubUpdate.InstallAsync(release, executable, PackageKind.WindowsExe, new HttpClient(handler)));

        Assert.Equal("alt", File.ReadAllText(executable));
        Assert.Equal([executable], Directory.GetFiles(root));
    }

    [Fact]
    public async Task Install_WithoutChecksums_Refuses()
    {
        var release = Parse(ReleaseJson(assets: ["Chlaemmerli-0.13.0-win-x64.exe"]), PackageKind.WindowsExe)!;
        Assert.Null(release.ChecksumsUrl);
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            GitHubUpdate.InstallAsync(release, executable, PackageKind.WindowsExe, new HttpClient(new Stub(_ => Ok("")))));
        Assert.Equal("alt", File.ReadAllText(executable));
    }

    [Fact]
    public async Task Install_FromTarArchive_TakesTheExecutable()
    {
        var archive = new MemoryStream();
        await using (var gzip = new GZipStream(archive, CompressionLevel.Fastest, leaveOpen: true))
        await using (var tar = new TarWriter(gzip, TarEntryFormat.Pax))
        {
            await tar.WriteEntryAsync(new PaxTarEntry(TarEntryType.RegularFile, "LIESMICH") { DataStream = new MemoryStream("nein"u8.ToArray()) });
            await tar.WriteEntryAsync(new PaxTarEntry(TarEntryType.RegularFile, "Chlaemmerli") { DataStream = new MemoryStream("neu aus tar"u8.ToArray()) });
        }
        var release = Parse(ReleaseJson(), PackageKind.LinuxTar)!;
        await GitHubUpdate.InstallAsync(release, executable, PackageKind.LinuxTar, new HttpClient(Server(release.PackageName, archive.ToArray())));

        Assert.Equal("neu aus tar", File.ReadAllText(executable));
    }

    [Fact]
    public async Task Install_FromMacZip_TakesTheExecutableFromTheBundle()
    {
        var archive = new MemoryStream();
        using (var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true))
        {
            await using (var plist = zip.CreateEntry("Chlaemmerli.app/Contents/Info.plist").Open())
                plist.Write("<plist/>"u8);
            await using (var exe = zip.CreateEntry("Chlaemmerli.app/Contents/MacOS/Chlaemmerli").Open())
                exe.Write("neu aus zip"u8);
        }
        var release = Parse(ReleaseJson(), PackageKind.MacAppArm64)!;
        await GitHubUpdate.InstallAsync(release, executable, PackageKind.MacAppArm64, new HttpClient(Server(release.PackageName, archive.ToArray())));

        Assert.Equal("neu aus zip", File.ReadAllText(executable));
    }

    [Fact]
    public void BundleOf_FindsTheAppAroundTheExecutable()
    {
        Assert.Equal(Path.GetFullPath("/Applications/Chlaemmerli.app"),
            GitHubUpdate.BundleOf("/Applications/Chlaemmerli.app/Contents/MacOS/Chlaemmerli"));
        Assert.Null(GitHubUpdate.BundleOf("/Users/me/Library/Application Support/Programs/Chlaemmerli/Chlaemmerli"));
    }

    [Fact]
    public void FindHash_ReadsSha256sumOutput()
    {
        var hash = new string('a', 64);
        var checksums = $"{new string('b', 64)}  Chlaemmerli-0.13.0-x86_64.AppImage\n{hash} *Chlaemmerli-0.13.0-win-x64.exe\n";
        Assert.Equal(hash, GitHubUpdate.FindHash(checksums, "Chlaemmerli-0.13.0-win-x64.exe"));
        Assert.Null(GitHubUpdate.FindHash(checksums, "Chlaemmerli-0.13.0-linux-x64.tar.gz"));
    }

    [Fact]
    public void Replace_WhenTheNewFileIsMissing_RestoresTheOldOne()
    {
        Assert.ThrowsAny<IOException>(() => GitHubUpdate.Replace(executable, Path.Combine(root, "fehlt")));
        Assert.Equal("alt", File.ReadAllText(executable));
        Assert.False(File.Exists(executable + ".old"));
    }

    private static Stub Server(string packageName, byte[] package, byte[]? checksumOf = null)
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(checksumOf ?? package));
        return new Stub(uri => uri.AbsoluteUri switch
        {
            Download + "SHA256SUMS.txt" => Ok($"{hash}  {packageName}\n"),
            var url when url == Download + packageName => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(package) },
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });
    }

    private static HttpResponseMessage Ok(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private sealed class Stub(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(respond(request.RequestUri!));
        }
    }
}
