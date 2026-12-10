namespace Chlaemmerli.Tests;

public class PresenceTests
{
    [Theory]
    [InlineData(1, true)] // Bildschirm gesperrt
    [InlineData(2, true)] // Vollbild
    [InlineData(3, true)] // D3D-Vollbild
    [InlineData(4, true)] // Präsentationsmodus
    [InlineData(5, false)] // nimmt Benachrichtigungen an
    [InlineData(6, true)] // Ruhezeit
    [InlineData(7, false)] // Store-App im Vordergrund
    public void NotificationState_MapsToBusy(int state, bool busy) =>
        Assert.Equal(busy, Presence.DescribeNotificationState(state) is not null);

    [Fact]
    public void Device_IsInUse_WhenStartedButNotStopped() =>
        Assert.True(Presence.IsInUse(133_000_000_000_000_000L, 0L));

    [Fact]
    public void Device_IsFree_AfterStop() =>
        Assert.False(Presence.IsInUse(133_000_000_000_000_000L, 133_000_000_000_100_000L));

    [Fact]
    public void Device_IsFree_WhenNeverUsed()
    {
        Assert.False(Presence.IsInUse(0L, 0L));
        Assert.False(Presence.IsInUse(null, null));
        Assert.False(Presence.IsInUse("x", 0L));
    }

    [Fact]
    public void BusyReason_DoesNotThrow() => _ = Presence.BusyReason();
}
