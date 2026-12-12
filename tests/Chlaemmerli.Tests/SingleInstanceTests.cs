namespace Chlaemmerli.Tests;

/// <summary>Die Einzelinstanz-Sperre: unter Linux und macOS über alle Unix-Sitzungen des Benutzers (Autostart und App-Menü).</summary>
public sealed class SingleInstanceTests
{
    [Fact]
    public void LinuxAndMacOS_LockAcrossSessions_WindowsKeepsTheSessionName()
    {
        Assert.Equal(@"Global\Chlaemmerli.anna", Program.InstanceName("anna", windows: false));
        Assert.Equal("Chlaemmerli.anna", Program.InstanceName("anna", windows: true));
    }

    [Fact]
    public void EachUserHasTheirOwnLock() =>
        Assert.NotEqual(Program.InstanceName("anna", windows: false), Program.InstanceName("beat", windows: false));

    [Fact]
    public void TheGlobalNameWorksAsANamedMutex()
    {
        // .NET verlangt für «Global\» unter Unix nichts Besonderes; die Sperre muss sich anlegen und wiederfinden lassen.
        var name = Program.InstanceName("test-" + Guid.NewGuid().ToString("N"), OperatingSystem.IsWindows());
        using var mutex = new Mutex(true, name, out var created);
        Assert.True(created);
        Assert.True(Mutex.TryOpenExisting(name, out var opened));
        opened.Dispose();
        mutex.ReleaseMutex();
    }
}
