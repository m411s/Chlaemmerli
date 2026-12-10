using Chlaemmerli.Settings;

namespace Chlaemmerli.Tests;

public class AutostartTests
{
    [Fact]
    public void WindowsCommand_QuotesPathWithSpaces() =>
        Assert.Equal("\"C:\\Program Files\\Chlaemmerli\\Chlaemmerli.exe\" --autostart",
            Autostart.WindowsCommand(@"C:\Program Files\Chlaemmerli\Chlaemmerli.exe"));

    [Fact]
    public void ResolveExecutable_WithoutAppImage_UsesProcessPath() =>
        Assert.Equal(@"S:\Apps\Chlaemmerli.exe", Autostart.ResolveExecutable(@"S:\Apps\Chlaemmerli.exe", null));

    [Fact]
    public void ResolveExecutable_InAppImage_UsesTheAppImageFile()
    {
        var appImage = Path.GetTempFileName();
        try
        {
            var expected = OperatingSystem.IsLinux() ? appImage : "/tmp/.mount_Chlaemmerli/usr/bin/Chlaemmerli";
            Assert.Equal(expected, Autostart.ResolveExecutable("/tmp/.mount_Chlaemmerli/usr/bin/Chlaemmerli", appImage));
        }
        finally
        {
            File.Delete(appImage);
        }
    }

    [Fact]
    public void LinuxDesktopEntry_QuotesExecLine()
    {
        var entry = Autostart.LinuxDesktopEntry("/home/me/my apps/Chlaemmerli");
        Assert.Contains("Exec=\"/home/me/my apps/Chlaemmerli\" --autostart", entry);
        Assert.StartsWith("[Desktop Entry]", entry);
    }

    [Theory]
    [InlineData("/opt/a\"b", "\"/opt/a\\\"b\"")]
    [InlineData("/opt/$HOME", "\"/opt/\\$HOME\"")]
    [InlineData("/opt/100%", "\"/opt/100%%\"")]
    public void QuoteDesktopExec_EscapesReservedCharacters(string path, string expected) =>
        Assert.Equal(expected, Autostart.QuoteDesktopExec(path));
}
