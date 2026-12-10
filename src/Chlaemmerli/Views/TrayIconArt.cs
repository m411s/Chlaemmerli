using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Microsoft.Win32;

namespace Chlaemmerli.Views;

/// <summary>
/// Das Tray-Symbol: eine schlichte Büroklammer in einer Farbe, wie die Symbole neben ihr. Sie wird für jede Grösse
/// neu gezeichnet und auf ganze Pixel ausgerichtet, damit sie auch bei 16 px scharf ist. Ein verkleinertes Bild der
/// grossen Figur wird dort nur grau und unscharf.
/// </summary>
internal static class TrayIconArt
{
    /// <summary>Windows nimmt aus der ICO die Grösse, die zur Skalierung passt: 16 px bei 100 %, 24 px bei 150 % …</summary>
    internal static readonly int[] WindowsSizes = [16, 20, 24, 32, 40, 48, 64];

    /// <summary>
    /// Unter Linux bekommt die Leiste ein einziges Bild und bringt es selbst auf ihre Grösse (16–24 px, bei HiDPI doppelt).
    /// 32 px lassen sich dafür sauber verkleinern. Die Menüleiste von macOS nimmt dasselbe Bild.
    /// </summary>
    internal const int LinuxSize = 32;

    internal static WindowIcon Create(bool darkPanel)
    {
        using var stream = OperatingSystem.IsWindows() ? Ico(darkPanel) : Png(LinuxSize, darkPanel);
        return new WindowIcon(stream);
    }

    internal static Color ColorFor(bool darkPanel) => darkPanel ? Color.FromRgb(0xF2, 0xF2, 0xF2) : Color.FromRgb(0x1F, 0x1F, 0x1F);

    /// <summary>Strichbreite in ganzen Pixeln, sonst verschwimmen die Linien.</summary>
    internal static int StrokeWidth(int size) => size switch
    {
        <= 20 => 1,
        <= 28 => 2,
        <= 44 => 3,
        _ => 4
    };

    /// <summary>
    /// Violett für «Frag Chlämmerli» im Tray-Menü. Ein mittlerer Ton, weil das Menü je nach System hell oder dunkel ist
    /// und das Bild nicht mitwechselt.
    /// </summary>
    internal static readonly Color AskColor = Color.FromRgb(0x8B, 0x5C, 0xF6);

    /// <summary>Die Klammer in Violett für den Eintrag «Frag Chlämmerli …» im Tray-Menü.</summary>
    internal static Bitmap AskIcon() => Render(LinuxSize, AskColor);

    internal static RenderTargetBitmap Render(int size, bool darkPanel) => Render(size, ColorFor(darkPanel));

    internal static RenderTargetBitmap Render(int size, Color color)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(size, size), new Vector(96, 96));
        using var context = bitmap.CreateDrawingContext();
        var width = StrokeWidth(size);
        var pen = new Pen(new SolidColorBrush(color), width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        context.DrawGeometry(null, pen, Clip(size, width));
        return bitmap;
    }

    /// <summary>
    /// Die Klammer auf einem Raster von 16: vier senkrechte Linien, oben zwei Bögen, unten einer, wie bei der grossen Figur.
    /// Jede Koordinate liegt so, dass der Strich ganze Pixel füllt.
    /// </summary>
    private static Geometry Clip(int size, int width)
    {
        double Snap(double design)
        {
            var value = design * size / 16;
            return width % 2 == 1 ? Math.Floor(value) + 0.5 : Math.Round(value, MidpointRounding.AwayFromZero);
        }

        double outerLeft = Snap(3.5), innerLeft = Snap(6.5), innerRight = Snap(9.5), outerRight = Snap(12.5);
        double top = Snap(1.5), bottom = Snap(14.5);
        var topRadius = (outerRight - outerLeft) / 2;
        var topCenter = top + topRadius;
        var innerRadius = (innerRight - innerLeft) / 2;
        var bottomRadius = (innerRight - outerLeft) / 2;
        var bottomCenter = bottom - bottomRadius;

        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(new Point(innerLeft, Snap(12)), isFilled: false);
            path.LineTo(new Point(innerLeft, topCenter));
            path.ArcTo(new Point(innerRight, topCenter), new Size(innerRadius, innerRadius), 0, false, SweepDirection.Clockwise);
            path.LineTo(new Point(innerRight, bottomCenter));
            path.ArcTo(new Point(outerLeft, bottomCenter), new Size(bottomRadius, bottomRadius), 0, false, SweepDirection.Clockwise);
            path.LineTo(new Point(outerLeft, topCenter));
            path.ArcTo(new Point(outerRight, topCenter), new Size(topRadius, topRadius), 0, false, SweepDirection.Clockwise);
            path.LineTo(new Point(outerRight, Snap(11)));
            path.EndFigure(isClosed: false);
        }
        return geometry;
    }

    internal static MemoryStream Png(int size, bool darkPanel)
    {
        using var bitmap = Render(size, darkPanel);
        var stream = new MemoryStream();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        return stream;
    }

    /// <summary>ICO mit PNG-Bildern in allen <see cref="WindowsSizes"/>.</summary>
    internal static MemoryStream Ico(bool darkPanel)
    {
        var images = WindowsSizes.Select(size =>
        {
            using var png = Png(size, darkPanel);
            return (Size: size, Data: png.ToArray());
        }).ToList();
        var ico = new MemoryStream();
        using (var writer = new BinaryWriter(ico, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write((ushort)0); // reserviert
            writer.Write((ushort)1); // Icon
            writer.Write((ushort)images.Count);
            var offset = 6 + 16 * images.Count;
            foreach (var (size, data) in images)
            {
                writer.Write((byte)(size >= 256 ? 0 : size));
                writer.Write((byte)(size >= 256 ? 0 : size));
                writer.Write((byte)0); // keine Palette
                writer.Write((byte)0);
                writer.Write((ushort)1); // Ebenen
                writer.Write((ushort)32); // Bit pro Pixel
                writer.Write(data.Length);
                writer.Write(offset);
                offset += data.Length;
            }
            foreach (var (_, data) in images)
                writer.Write(data);
        }
        ico.Position = 0;
        return ico;
    }
}

/// <summary>Ist die Leiste mit dem Tray dunkel? Danach richtet sich die Farbe des Tray-Symbols.</summary>
internal static class PanelTheme
{
    internal static bool IsDark(PlatformThemeVariant? system) =>
        Decide(OperatingSystem.IsWindows(), OperatingSystem.IsWindows() ? WindowsTaskbarIsLight() : null,
            Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP"), system);

    /// <summary>
    /// Windows: Die Taskleiste hat einen eigenen Modus («Standard-Windows-Modus»), der vom App-Modus abweichen kann.
    /// Fehlt er, ist sie dunkel wie bei Windows 10. GNOME: Die obere Leiste ist immer dunkel, auch im hellen Modus.
    /// Sonst (KDE und andere): wie der Modus des Systems.
    /// </summary>
    internal static bool Decide(bool windows, bool? taskbarLight, string? desktop, PlatformThemeVariant? system)
    {
        if (windows)
            return taskbarLight != true;
        if (desktop?.Split(':').Any(name => name.Equals("GNOME", StringComparison.OrdinalIgnoreCase)) == true)
            return true;
        return system == PlatformThemeVariant.Dark;
    }

    [SupportedOSPlatform("windows")]
    private static bool? WindowsTaskbarIsLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int value ? value != 0 : null;
        }
        catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }
}
