using Chlaemmerli.Settings;

namespace Chlaemmerli.Tests;

public sealed class LocalInstallTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "chlaemmerli-install-" + Guid.NewGuid().ToString("N"));
    private readonly LocalInstall install;
    private readonly string share;

    public LocalInstallTests()
    {
        share = Path.Combine(root, "share");
        Directory.CreateDirectory(share);
        install = new LocalInstall(Path.Combine(root, "local", "Programs", AppFolders.Name));
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    private string Release(string version)
    {
        var directory = Directory.CreateDirectory(Path.Combine(share, version)).FullName;
        var exe = Path.Combine(directory, Path.GetFileName(install.ExecutablePath));
        File.WriteAllText(exe, "Chlaemmerli " + version);
        return exe;
    }

    [Fact]
    public void Install_CopiesToLocalFolderAndReturnsLocalPath()
    {
        var path = install.Install(Release("0.1.1"), new Version(0, 1, 1));

        Assert.Equal(install.ExecutablePath, path);
        Assert.Equal("Chlaemmerli 0.1.1", File.ReadAllText(path));
        Assert.Equal(new Version(0, 1, 1), install.InstalledVersion);
    }

    [Fact]
    public void Install_NewerVersionReplacesLocalCopy()
    {
        install.Install(Release("0.1.1"), new Version(0, 1, 1));
        install.Install(Release("0.1.2"), new Version(0, 1, 2));

        Assert.Equal("Chlaemmerli 0.1.2", File.ReadAllText(install.ExecutablePath));
        Assert.Equal(new Version(0, 1, 2), install.InstalledVersion);
        Assert.False(File.Exists(install.ExecutablePath + ".new"));
    }

    [Fact]
    public void Install_OlderVersionKeepsLocalCopy()
    {
        install.Install(Release("0.1.2"), new Version(0, 1, 2));
        var path = install.Install(Release("0.1.1"), new Version(0, 1, 1));

        Assert.Equal(install.ExecutablePath, path);
        Assert.Equal("Chlaemmerli 0.1.2", File.ReadAllText(path));
    }

    [Fact]
    public void Install_FromLocalCopyItselfDoesNothing()
    {
        install.Install(Release("0.1.1"), new Version(0, 1, 1));
        var path = install.Install(install.ExecutablePath, new Version(0, 1, 1));
        Assert.Equal(install.ExecutablePath, path);
    }

    [Fact]
    public void Install_WhenLocalCopyIsLocked_KeepsUsingIt()
    {
        // Nur Windows sperrt geöffnete und laufende Dateien. Unter Linux lässt sich die Kopie jederzeit ersetzen.
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Dateisperren gibt es nur unter Windows.");
        install.Install(Release("0.1.1"), new Version(0, 1, 1));
        using (File.Open(install.ExecutablePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var path = install.Install(Release("0.1.2"), new Version(0, 1, 2));
            Assert.Equal(install.ExecutablePath, path);
        }
        Assert.Equal("Chlaemmerli 0.1.1", File.ReadAllText(install.ExecutablePath));
        Assert.Equal(new Version(0, 1, 1), install.InstalledVersion);
    }

    [Fact]
    public void InstalledVersion_WithoutVersionFile_IsUnknownSoTheNextStartRepairsIt()
    {
        install.Install(Release("0.1.1"), new Version(0, 1, 1));
        File.Delete(Path.Combine(install.Directory, LocalInstall.VersionFileName));

        Assert.Null(install.InstalledVersion);
        Assert.True(LocalInstall.NeedsCopy(Release("0.1.1"), install.ExecutablePath, new Version(0, 1, 1), install.InstalledVersion));
    }

    [Fact]
    public void Uninstall_RemovesCopyAndFolder()
    {
        install.Install(Release("0.1.1"), new Version(0, 1, 1));
        install.Uninstall(Release("0.1.1"));
        Assert.False(Directory.Exists(install.Directory));
    }

    [Fact]
    public void Uninstall_KeepsTheRunningCopy()
    {
        install.Install(Release("0.1.1"), new Version(0, 1, 1));
        install.Uninstall(install.ExecutablePath);
        Assert.True(File.Exists(install.ExecutablePath));
    }

    [Fact]
    public void Install_FromTheLocalCopyItself_RecordsTheNewVersion()
    {
        install.Install(Release("0.12.0"), new Version(0, 12, 0));
        // Ein Update von GitHub ersetzt die lokale Kopie an Ort und Stelle, dann startet sie neu.
        File.WriteAllText(install.ExecutablePath, "Chlaemmerli 0.13.0");
        Assert.Equal(install.ExecutablePath, install.Install(install.ExecutablePath, new Version(0, 13, 0)));
        Assert.Equal(new Version(0, 13, 0), install.InstalledVersion);
        Assert.Equal("Chlaemmerli 0.13.0", File.ReadAllText(install.ExecutablePath));
    }
}
