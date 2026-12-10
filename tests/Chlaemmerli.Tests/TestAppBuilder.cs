using Avalonia;
using Avalonia.Headless;
using System.Runtime.CompilerServices;

[assembly: AvaloniaTestApplication(typeof(Chlaemmerli.Tests.TestAppBuilder))]

namespace Chlaemmerli.Tests;

public static class TestAppBuilder
{
    // Fehlermeldungen aus den Tests gehören nicht ins Log der installierten App.
    [ModuleInitializer]
    internal static void UseOwnLog() =>
        Diagnostics.LogPath = Path.Combine(AppContext.BaseDirectory, "chlaemmerli-tests.log");

    // Mit Skia statt Headless-Drawing, damit Screenshots echte Pixel enthalten.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
