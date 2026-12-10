namespace Chlaemmerli.Tests;

/// <summary>Übernahme von Version 0.10 und älter, als die App noch «Clippy» hiess.</summary>
public sealed class LegacyMigrationTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "chlaemmerli-migration-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void DataFolder_MovesToTheNewPlaceAndRemovesTheEmptyParent()
    {
        var parent = Path.Combine(root, "inova");
        Directory.CreateDirectory(Path.Combine(parent, "Clippy", "ai", "models"));
        File.WriteAllText(Path.Combine(parent, "Clippy", "settings.json"), "{}");
        File.WriteAllText(Path.Combine(parent, "Clippy", "ai", "models", "model.gguf"), "gguf");
        var target = Path.Combine(root, "Chlaemmerli");

        LegacyMigration.MoveDataFolder(parent, target);

        Assert.Equal("{}", File.ReadAllText(Path.Combine(target, "settings.json")));
        Assert.Equal("gguf", File.ReadAllText(Path.Combine(target, "ai", "models", "model.gguf")));
        Assert.False(Directory.Exists(parent));
    }

    [Fact]
    public void DataFolder_LeavesAnExistingNewFolderAlone()
    {
        var parent = Path.Combine(root, "inova");
        Directory.CreateDirectory(Path.Combine(parent, "Clippy"));
        File.WriteAllText(Path.Combine(parent, "Clippy", "settings.json"), "alt");
        File.WriteAllText(Path.Combine(parent, "andere-app.txt"), "fremd");
        var target = Path.Combine(root, "Chlaemmerli");
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "settings.json"), "neu");

        LegacyMigration.MoveDataFolder(parent, target);

        Assert.Equal("neu", File.ReadAllText(Path.Combine(target, "settings.json")));
        Assert.Equal("alt", File.ReadAllText(Path.Combine(parent, "Clippy", "settings.json")));
    }

    [Fact]
    public void DataFolder_KeepsTheParentWhenOtherAppsUseIt()
    {
        var parent = Path.Combine(root, "inova");
        Directory.CreateDirectory(Path.Combine(parent, "Clippy"));
        Directory.CreateDirectory(Path.Combine(parent, "AndereApp"));

        LegacyMigration.MoveDataFolder(parent, Path.Combine(root, "Chlaemmerli"));

        Assert.True(Directory.Exists(Path.Combine(root, "Chlaemmerli")));
        Assert.True(Directory.Exists(Path.Combine(parent, "AndereApp")));
    }

    [Fact]
    public void LocalInstall_OldCopyIsRemoved()
    {
        var directory = Path.Combine(root, "Programs", "Clippy");
        Directory.CreateDirectory(directory);
        var exe = Path.Combine(directory, OperatingSystem.IsWindows() ? "Clippy.exe" : "Clippy");
        File.WriteAllText(exe, "alt");
        File.WriteAllText(Path.Combine(directory, "version.txt"), "0.10.0");

        LegacyMigration.RemoveLegacyLocalInstall(directory, Path.Combine(root, "share", "Chlaemmerli.exe"));

        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public void LocalInstall_OldCopyStaysWhileItRuns()
    {
        var directory = Path.Combine(root, "Programs", "Clippy");
        Directory.CreateDirectory(directory);
        var exe = Path.Combine(directory, OperatingSystem.IsWindows() ? "Clippy.exe" : "Clippy");
        File.WriteAllText(exe, "alt");

        LegacyMigration.RemoveLegacyLocalInstall(directory, exe);

        Assert.True(File.Exists(exe));
    }
}
