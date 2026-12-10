using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;

namespace Chlaemmerli.Views;

/// <summary>Bilder mit schwarzer Schrift brauchen im dunklen Modus eine helle Fassung.</summary>
internal static class ThemedImages
{
    private static readonly Lazy<Bitmap> LightLogo = new(() => Load("ChlaemmerliAI-Logo.png"));
    private static readonly Lazy<Bitmap> DarkLogo = new(() => Load("ChlaemmerliAI-Logo-Dark.png"));

    /// <summary>Zeigt in <paramref name="image"/> das Chlämmerli-AI-Logo passend zum Modus von <paramref name="scope"/>, auch nach einem Wechsel.</summary>
    internal static void ShowAiLogo(Image image, StyledElement scope)
    {
        void Apply() => image.Source = scope.ActualThemeVariant == ThemeVariant.Dark ? DarkLogo.Value : LightLogo.Value;
        scope.ActualThemeVariantChanged += (_, _) => Apply();
        Apply();
    }

    private static Bitmap Load(string file)
    {
        using var stream = AssetLoader.Open(new Uri($"avares://Chlaemmerli/Assets/{file}"));
        return new Bitmap(stream);
    }
}
