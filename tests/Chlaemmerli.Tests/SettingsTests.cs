using Chlaemmerli.Content;
using Chlaemmerli.Settings;

namespace Chlaemmerli.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "chlaemmerli-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(directory, "sub", "settings.json");

    private sealed class MemoryKeys : IServerKeys
    {
        public Dictionary<(string, string?), string> Entries { get; } = [];
        public bool Locked { get; set; }
        public string Read(string id, string? url) => Locked ? throw new IOException() : Entries[(id, url)];
        public void Write(string id, string? url, string key)
        {
            if (Locked) throw new IOException();
            Entries[(id, url)] = key;
        }
        public void Delete(string id, string? url) => Entries.Remove((id, url));
    }

    [Fact]
    public void MigratesReplacesAndDeletesKey()
    {
        var keys = new MemoryKeys();
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{"AiServerKey":"old-key"}""");
        Assert.Equal("old-key", new SettingsStore(FilePath, keys).Load().AiServerKey);
        Assert.DoesNotContain("old-key", File.ReadAllText(FilePath));
        var store = new SettingsStore(FilePath, keys);
        var settings = store.Load();
        Assert.Equal("old-key", settings.AiServerKey);
        store.Save(settings with { AiServerKey = "new-key" });
        Assert.DoesNotContain("new-key", File.ReadAllText(FilePath));
        Assert.Equal("new-key", Assert.Single(keys.Entries).Value);
        store.Save(settings with { AiServerKey = null });
        Assert.Empty(keys.Entries);
        Assert.Null(store.Load().AiServerKey);
    }

    [Fact]
    public void LockedKeyringNeverWritesNewPlaintext()
    {
        var keys = new MemoryKeys { Locked = true };
        var store = new SettingsStore(FilePath, keys);
        Assert.Throws<IOException>(() => store.Save(new AppSettings { AiServerKey = "new-key" }));
        Assert.False(File.Exists(FilePath));
        File.WriteAllText(FilePath, """{"AiServerKey":"old-key"}""");
        Assert.Equal("old-key", store.Load().AiServerKey);
        Assert.Contains("old-key", File.ReadAllText(FilePath));
        keys.Locked = false;
        store.Load();
        keys.Locked = true;
        var settings = store.Load();
        Assert.Throws<IOException>(() => store.Save(settings));
        keys.Locked = false;
        Assert.Equal("old-key", store.Load().AiServerKey);
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public void Load_WithoutFile_ReturnsDefaults()
    {
        var settings = new SettingsStore(FilePath).Load();
        Assert.Equal(60, settings.IntervalMinutes);
        Assert.True(settings.ShowsAutomatically);
        Assert.True(settings.QuietWhenBusy);
        Assert.Equal(3, settings.Kinds.Count);
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var store = new SettingsStore(FilePath);
        var expected = new AppSettings
        {
            IntervalMinutes = 15, ShowJokes = false, StayVisible = true, GreetOnStart = false, QuietWhenBusy = false,
            AutoCloseSeconds = 0, AnchorX = 1200, AnchorY = 800, ShowContextMessages = false, CheckForUpdates = false,
            TeamDirectory = @"\\server\share\Chlaemmerli", HiddenMessages = ["eins", "zwei"],
            PausedUntil = new DateTime(2026, 12, 24, 7, 0, 0, DateTimeKind.Utc)
        };
        store.Save(expected);
        var loaded = store.Load();
        // Listen vergleicht ein Record nur als Referenz.
        Assert.Equal(expected.HiddenMessages, loaded.HiddenMessages);
        Assert.Equal(expected, loaded with { HiddenMessages = expected.HiddenMessages });
    }

    [Fact]
    public void SaveAndLoad_KeepsIndefinitePause()
    {
        var store = new SettingsStore(FilePath);
        store.Save(new AppSettings { PausedUntil = DateTime.MaxValue });
        Assert.True(store.Load().IsPaused(DateTime.UtcNow.AddYears(100)));
    }

    [Fact]
    public void Normalized_CleansTeamFolderAndHiddenList()
    {
        var settings = new AppSettings { TeamDirectory = "  ", HiddenMessages = ["a", "a", "b"] }.Normalized();
        Assert.Null(settings.TeamDirectory);
        Assert.Equal(["a", "b"], settings.HiddenMessages);
        Assert.Equal(@"S:\x", new AppSettings { TeamDirectory = @" S:\x " }.Normalized().TeamDirectory);
    }

    [Fact]
    public void Load_ClampsOutOfRangeValues()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, """{ "IntervalMinutes": 30, "AutoCloseSeconds": -5 }""");
        var settings = new SettingsStore(FilePath).Load();
        Assert.Equal(15, settings.IntervalMinutes);
        Assert.Equal(0, settings.AutoCloseSeconds);
    }

    [Theory]
    [InlineData(0, AppSettings.OnlyOnClick)]
    [InlineData(-3, AppSettings.OnlyOnClick)]
    [InlineData(1, 5)]
    [InlineData(5, 5)]
    [InlineData(12, 10)]
    [InlineData(45, 60)]
    [InlineData(120, 60)]
    [InlineData(150, 240)]
    [InlineData(10_000, 240)]
    public void NearestInterval_SnapsToAChoice(int minutes, int expected) =>
        Assert.Equal(expected, AppSettings.NearestInterval(minutes));

    [Fact]
    public void OnlyOnClick_DisablesAutomaticMessages() =>
        Assert.False(new AppSettings { IntervalMinutes = AppSettings.OnlyOnClick }.ShowsAutomatically);

    [Fact]
    public void IntervalChoices_MatchTheSettingsDialog() =>
        Assert.Equal(
            ["Alle 5 Minuten", "Alle 10 Minuten", "Alle 15 Minuten", "Jede Stunde", "Alle 4 Stunden", "Nur bei Klick auf Icon"],
            AppSettings.IntervalChoices.Select(c => c.Label));

    [Fact]
    public void Load_WithBrokenFile_ReturnsDefaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ kaputt");
        Assert.Equal(new AppSettings(), new SettingsStore(FilePath).Load());
    }

    [Fact]
    public void Kinds_FollowTheCheckboxes()
    {
        var settings = new AppSettings { ShowTips = false, ShowSayings = false };
        Assert.Equal([MessageKind.Joke], settings.Kinds);
    }

    private const string TeamShare = @"\\server\freigabe\Apps\Chlaemmerli";

    [Theory]
    [InlineData(@"\\server\freigabe\Apps\Clippy")]
    [InlineData(@"\\SERVER\Freigabe\Apps\Clippy\ ")]
    public void TeamDirectory_OldDefaultBecomesTheNewOne(string saved)
    {
        Assert.Equal(TeamShare, AppSettings.NormalizedTeamDirectory(saved, TeamShare));
    }

    [Theory]
    [InlineData(@"\\server\freigabe\Apps\Clippy-Test")]
    [InlineData(@"\\server\andere\Apps\Clippy")]
    public void TeamDirectory_OtherFoldersStay(string saved)
    {
        Assert.Equal(saved, AppSettings.NormalizedTeamDirectory(saved, TeamShare));
    }

    [Fact]
    public void TeamDirectory_WithoutBuiltInDefault_StartsEmpty()
    {
        // Testbuilds bekommen keine Vorgabe, nur Deploy.ps1 schreibt sie in die App.
        Assert.Null(AppSettings.DefaultTeamDirectory);
        Assert.Null(new AppSettings().TeamDirectory);
        Assert.Equal(@"\\server\freigabe\Apps\Clippy", new AppSettings { TeamDirectory = @"\\server\freigabe\Apps\Clippy" }.Normalized().TeamDirectory);
    }
}
