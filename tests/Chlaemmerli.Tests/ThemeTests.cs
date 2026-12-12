using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Chlaemmerli.Content;
using Chlaemmerli.Views;

namespace Chlaemmerli.Tests;

public class ThemeTests
{
    private static readonly string ScreenshotDirectory = Path.Combine(AppContext.BaseDirectory, "screenshots");

    // ── Welche Farbe bekommt das Tray-Symbol? ──

    [Theory]
    [InlineData(true, false, null, PlatformThemeVariant.Light, true)] // Windows: dunkle Taskleiste, helle Apps
    [InlineData(true, true, null, PlatformThemeVariant.Dark, false)] // Windows: helle Taskleiste, dunkle Apps
    [InlineData(true, null, null, PlatformThemeVariant.Light, true)] // Windows ohne Wert: dunkel wie Windows 10
    [InlineData(false, null, "ubuntu:GNOME", PlatformThemeVariant.Light, true)] // GNOME-Leiste ist immer dunkel
    [InlineData(false, null, "KDE", PlatformThemeVariant.Light, false)]
    [InlineData(false, null, "KDE", PlatformThemeVariant.Dark, true)]
    [InlineData(false, null, null, null, false)]
    public void PanelTheme_FollowsTheTaskbarOrTheSystem(bool windows, bool? taskbarLight, string? desktop, PlatformThemeVariant? system,
        bool dark) =>
        Assert.Equal(dark, PanelTheme.Decide(windows, taskbarLight, desktop, system));

    // ── Tray-Symbol ──

    [AvaloniaFact]
    public void TrayIcon_IsSharpInEverySize()
    {
        Directory.CreateDirectory(ScreenshotDirectory);
        foreach (var dark in new[] { true, false })
        foreach (var size in TrayIconArt.WindowsSizes.Append(TrayIconArt.LinuxSize).Distinct())
        {
            using var png = TrayIconArt.Png(size, dark);
            File.WriteAllBytes(Path.Combine(ScreenshotDirectory, $"tray-{(dark ? "dark" : "light")}-{size}.png"), png.ToArray());
            png.Position = 0;
            using var bitmap = new Bitmap(png);
            Assert.Equal(size, bitmap.PixelSize.Width);

            // Scharf heisst: Die senkrechten Linien sind ganz deckende Pixel, nicht halb durchsichtig verschmiert.
            // Ein verkleinertes Bild hätte keine einzige solche Spalte.
            var pixels = Pixels(bitmap);
            var visible = pixels.Where(p => p.A > 0).ToList();
            Assert.NotEmpty(visible);
            var crispColumns = Enumerable.Range(0, size).Count(x => LongestRun(pixels, size, x) >= size / 3);
            Assert.True(crispColumns >= 4 * TrayIconArt.StrokeWidth(size) - 1, $"{size} px: nur {crispColumns} scharfe Spalten");
            var expected = TrayIconArt.ColorFor(dark);
            Assert.All(visible.Where(p => p.A == 255), p => Assert.Equal(expected, Color.FromRgb(p.R, p.G, p.B)));
        }
    }

    [AvaloniaFact]
    public void TrayIcon_WindowsIcoContainsAllSizes()
    {
        using var ico = TrayIconArt.Ico(darkPanel: true);
        var bytes = ico.ToArray();
        Assert.Equal(1, BitConverter.ToUInt16(bytes, 2));
        var count = BitConverter.ToUInt16(bytes, 4);
        Assert.Equal(TrayIconArt.WindowsSizes.Length, count);
        for (var i = 0; i < count; i++)
        {
            var entry = 6 + 16 * i;
            Assert.Equal(TrayIconArt.WindowsSizes[i], bytes[entry]);
            var length = BitConverter.ToInt32(bytes, entry + 8);
            var offset = BitConverter.ToInt32(bytes, entry + 12);
            Assert.True(offset + length <= bytes.Length);
            Assert.Equal("PNG", System.Text.Encoding.ASCII.GetString(bytes, offset + 1, 3));
        }
        Assert.NotNull(TrayIconArt.Create(darkPanel: false));
    }

    private static int LongestRun(List<(byte R, byte G, byte B, byte A)> pixels, int size, int x)
    {
        int longest = 0, run = 0;
        for (var y = 0; y < size; y++)
        {
            run = pixels[y * size + x].A == 255 ? run + 1 : 0;
            longest = Math.Max(longest, run);
        }
        return longest;
    }

    private static List<(byte R, byte G, byte B, byte A)> Pixels(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        var buffer = new byte[size.Width * size.Height * 4];
        var memory = System.Runtime.InteropServices.Marshal.AllocHGlobal(buffer.Length);
        try
        {
            bitmap.CopyPixels(new Avalonia.PixelRect(size), memory, buffer.Length, size.Width * 4);
            System.Runtime.InteropServices.Marshal.Copy(memory, buffer, 0, buffer.Length);
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FreeHGlobal(memory);
        }
        // Vormultipliziert: für ganz deckende Pixel sind die Farbwerte unverändert. Skia nimmt unter macOS Rgba8888,
        // sonst Bgra8888.
        var rgba = bitmap.Format == Avalonia.Platform.PixelFormats.Rgba8888;
        var result = new List<(byte, byte, byte, byte)>();
        for (var i = 0; i < buffer.Length; i += 4)
        {
            result.Add(rgba
                ? (buffer[i], buffer[i + 1], buffer[i + 2], buffer[i + 3])
                : (buffer[i + 2], buffer[i + 1], buffer[i], buffer[i + 3]));
        }
        return result;
    }

    // ── Fenster im dunklen Modus ──

    [AvaloniaFact]
    public void Bubble_FollowsTheDarkMode()
    {
        var light = new AssistantWindow { StartsAtTop = false, RequestedThemeVariant = ThemeVariant.Light };
        var dark = new AssistantWindow { StartsAtTop = false, RequestedThemeVariant = ThemeVariant.Dark };
        var message = MessageCatalog.All.First(m => m.Title == "Merge-Weisheit");
        foreach (var window in new[] { light, dark })
            window.Say(message, TimeSpan.Zero, canHide: true, offerAsk: true);
        Capture(dark, "assistant-dark");

        var lightBubble = (ISolidColorBrush)light.FindControl<Border>("BubbleBody")!.Background!;
        var darkBubble = (ISolidColorBrush)dark.FindControl<Border>("BubbleBody")!.Background!;
        Assert.Equal(Color.Parse("#FFFFE1"), lightBubble.Color);
        Assert.True(Luminance(darkBubble.Color) < 0.25, "Die Blase ist im dunklen Modus dunkel.");
        var text = (ISolidColorBrush)dark.FindControl<TextBlock>("TipText")!.Foreground!;
        Assert.True(Luminance(text.Color) > 0.8, "Der Text ist im dunklen Modus hell.");
        light.Close();
        dark.Close();
    }

    [AvaloniaFact]
    public void Settings_FollowTheDarkMode()
    {
        var window = new SettingsWindow(new Chlaemmerli.Settings.AppSettings()) { RequestedThemeVariant = ThemeVariant.Dark };
        window.Show();
        Capture(window, "settings-dark");
        var hint = (ISolidColorBrush)window.FindControl<TextBlock>("VersionText")!.Foreground!;
        Assert.True(Luminance(hint.Color) > 0.5, "Graue Hinweise bleiben auf dunklem Grund lesbar.");

        // Das Logo mit schwarzer Schrift wechselt zur hellen Fassung, auch nachträglich.
        var logo = window.FindControl<Image>("AiLogo")!;
        var darkLogo = logo.Source;
        window.RequestedThemeVariant = ThemeVariant.Light;
        Assert.NotNull(logo.Source);
        Assert.NotSame(darkLogo, logo.Source);
        window.Close();
    }

    [AvaloniaFact]
    public void AskBubble_ShowsTheLightLogoInTheDark()
    {
        var window = new AssistantWindow { StartsAtTop = false, RequestedThemeVariant = ThemeVariant.Dark };
        window.StartAsking("Frag mich etwas.");
        Capture(window, "ask-dark");
        Assert.NotNull(window.FindControl<Image>("AiLogo")!.Source);
        window.Close();
    }

    // ── Einheitliche Farben ──

    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Colors_AreChlaemmerliVioletOnEverySystem(string variant)
    {
        var theme = variant == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        var window = new AssistantWindow { StartsAtTop = false, RequestedThemeVariant = theme };
        window.Say(MessageCatalog.All.First(m => m.Title == "Merge-Weisheit"), TimeSpan.Zero, canHide: true, offerAsk: true);
        Capture(window, $"assistant-{variant.ToLowerInvariant()}");

        // Akzent aus dem Logo statt Orange (Ubuntu) oder Blau (Windows).
        Assert.True(window.TryFindResource("SystemAccentColor", theme, out var accent));
        Assert.Equal(Color.Parse("#6A1FD0"), accent);

        // «Frag Chlämmerli …»: Klammer und Text in derselben violetten Farbe.
        var text = ((ISolidColorBrush)window.FindControl<TextBlock>("AskLinkText")!.Foreground!).Color;
        var icon = ((ISolidColorBrush)window.FindControl<Avalonia.Controls.Shapes.Path>("AskLinkIcon")!.Stroke!).Color;
        Assert.Equal(text, icon);
        Assert.True(IsViolet(text), $"«Frag Chlämmerli» ist violett, nicht {text}.");
        var bubble = ((ISolidColorBrush)window.FindControl<Border>("BubbleBody")!.Background!).Color;
        Assert.True(Math.Abs(Luminance(text) - Luminance(bubble)) > 0.3, "Der Link hebt sich von der Blase ab.");
        if (theme == ThemeVariant.Dark)
            Assert.True(IsGray(bubble), $"Die dunkle Blase ist neutral grau, nicht {bubble}.");
        window.Close();
    }

    [AvaloniaFact]
    public void Settings_InTheDark_AreGrayNotBlack()
    {
        var window = new SettingsWindow(new Chlaemmerli.Settings.AppSettings()) { RequestedThemeVariant = ThemeVariant.Dark };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()!;
        var corner = Pixels(frame)[2 * frame.PixelSize.Width + 2];
        var color = Color.FromRgb(corner.R, corner.G, corner.B);
        Assert.True(IsGray(color) && Luminance(color) is > 0.08 and < 0.2, $"Der Fenstergrund ist dunkelgrau, nicht {color}.");
        window.Close();
    }

    [AvaloniaFact]
    public void TrayMenu_AskIconIsViolet()
    {
        using var bitmap = TrayIconArt.AskIcon();
        var drawn = Pixels(bitmap).Where(p => p.A == 255).ToList();
        Assert.NotEmpty(drawn);
        Assert.All(drawn, p => Assert.True(IsViolet(Color.FromRgb(p.R, p.G, p.B))));
    }

    private static bool IsViolet(Color color) => color.B > color.G + 60 && color.R > color.G + 20;

    private static bool IsGray(Color color) => Math.Max(color.R, Math.Max(color.G, color.B)) - Math.Min(color.R, Math.Min(color.G, color.B)) <= 6;

    private static double Luminance(Color color) => (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255;

    private static void Capture(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Kein Frame gerendert.");
        Directory.CreateDirectory(ScreenshotDirectory);
        frame.Save(Path.Combine(ScreenshotDirectory, name + ".png"), new PngBitmapEncoderOptions());
    }
}
