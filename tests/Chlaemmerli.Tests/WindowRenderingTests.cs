using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Chlaemmerli.Content;
using Chlaemmerli.Settings;
using Chlaemmerli.Views;

namespace Chlaemmerli.Tests;

/// <summary>Rendert die Fenster ohne Bildschirm. Die Bilder landen unter bin/…/screenshots zur Sichtkontrolle.</summary>
public class WindowRenderingTests
{
    private static readonly string ScreenshotDirectory = Path.Combine(AppContext.BaseDirectory, "screenshots");

    private static Avalonia.PixelSize Capture(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Kein Frame gerendert.");
        Directory.CreateDirectory(ScreenshotDirectory);
        frame.Save(Path.Combine(ScreenshotDirectory, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        return frame.PixelSize;
    }

    [AvaloniaFact]
    public void Assistant_ShowsMessageInBubble()
    {
        var window = new AssistantWindow();
        var message = MessageCatalog.All.First(m => m.Title == "Merge-Weisheit");
        window.Say(message, TimeSpan.Zero);

        Assert.True(window.IsVisible);
        Assert.True(window.IsBubbleOpen);
        Assert.Equal(message.Text, window.BubbleText);
        var size = Capture(window, "assistant-bubble");
        Assert.True(size.Height > 200, "Mit Blase muss das Fenster höher sein als die Figur.");
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void Assistant_AtTop_OpensTheBubbleBelow(bool top)
    {
        var window = new AssistantWindow { StartsAtTop = top, Costume = Costume.Christmas };
        window.Say(MessageCatalog.All.First(m => m.Title == "Merge-Weisheit"), TimeSpan.Zero);
        Capture(window, top ? "assistant-top" : "assistant-bottom");
        Assert.Equal(top, window.IsAtTop);

        // Die Figur steht oben bzw. unten im Fenster, die Blase auf der anderen Seite.
        var layout = window.FindControl<StackPanel>("Layout")!;
        var bubble = window.FindControl<Panel>("Bubble")!;
        var character = window.FindControl<Border>("Character")!;
        Assert.Equal(top ? 0 : 1, layout.Children.IndexOf(character));
        Assert.Equal(top, bubble.Bounds.Top > character.Bounds.Top);
        window.Close();
    }

    [AvaloniaFact]
    public void Assistant_TeamTip_ShowsBadgeAndHideLink()
    {
        var window = new AssistantWindow();
        var message = new Message(MessageKind.Tip, "Check-in-Kommentar", "Schreib beim Einchecken die Ticketnummer in den Kommentar. Dann findet man die Änderung auch in einem Jahr noch.", FromTeam: true);
        Message? hidden = null;
        window.HideMessageRequested += (_, m) => hidden = m;
        window.Say(message, TimeSpan.Zero, canHide: true);
        Assert.True(window.FindControl<TextBlock>("TeamBadge")!.IsVisible);
        var hide = window.FindControl<Button>("HideTipButton")!;
        Assert.True(hide.IsVisible);
        Capture(window, "assistant-team-tip");

        hide.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Same(message, hidden);
        Assert.False(window.IsBubbleOpen);
        window.Close();
    }

    [AvaloniaFact]
    public void Assistant_UpdateOffer_ReplacesNextButton()
    {
        var window = new AssistantWindow();
        var invoked = false;
        var nextRequested = false;
        window.NextRequested += (_, _) => nextRequested = true;
        window.Say(new Message(MessageKind.Tip, "Neue Version!", "Chlämmerli 0.2.0 ist da (du hast 0.1.3). Soll ich mich kurz neu starten?"),
            TimeSpan.Zero, action: new BubbleAction("Jetzt aktualisieren", () => invoked = true), closeLabel: "Später");
        var next = window.FindControl<Button>("NextTipButton")!;
        Assert.Equal("Jetzt aktualisieren", next.Content);
        Assert.Equal("Später", window.FindControl<Button>("CloseTipButton")!.Content);
        Assert.False(window.FindControl<Button>("HideTipButton")!.IsVisible);
        Capture(window, "assistant-update");

        next.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.True(invoked);
        Assert.False(nextRequested);

        // Die nächste normale Nachricht hat wieder «Noch ein Tipp».
        window.Say(MessageCatalog.Greeting, TimeSpan.Zero);
        Assert.Equal("Noch ein Tipp", next.Content);
        window.Close();
    }

    [AvaloniaFact]
    public void Assistant_AskMode_SendsQuestionAndShowsAnswer()
    {
        var window = new AssistantWindow();
        string? asked = null;
        window.QuestionAsked += (_, q) => asked = q;
        window.StartAsking("Frag mich etwas zu Software-Entwicklung.");
        Assert.True(window.IsAsking);
        Assert.False(window.FindControl<Button>("NextTipButton")!.IsVisible);
        Assert.True(window.FindControl<Image>("AiLogo")!.IsVisible);
        Assert.False(window.FindControl<TextBlock>("TipTitle")!.IsVisible);
        Capture(window, "ask-empty");

        var box = window.FindControl<TextBox>("QuestionBox")!;
        box.Text = "  Was ist ein Merge-Konflikt?  ";
        window.FindControl<Button>("AskButton")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("Was ist ein Merge-Konflikt?", asked);

        window.BeginAnswer(asked!);
        Assert.False(box.IsEnabled);
        window.SetAnswer("Zwei Leute haben dieselbe Stelle geändert. Hol dir zuerst den neusten Stand und entscheide dann Zeile für Zeile, was bleibt.");
        window.EndAnswer();
        Assert.True(box.IsEnabled);
        Capture(window, "ask-answer");

        // Eine normale Nachricht beendet den Frage-Modus.
        window.Say(MessageCatalog.Greeting, TimeSpan.Zero);
        Assert.False(window.IsAsking);
        Assert.True(window.FindControl<Button>("NextTipButton")!.IsVisible);
        Assert.Equal("Aus dem Team", window.FindControl<TextBlock>("TeamBadge")!.Text);
        Assert.False(window.FindControl<Image>("AiLogo")!.IsVisible);
        Assert.True(window.FindControl<TextBlock>("TipTitle")!.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void Assistant_ManualMessage_OffersAskLink()
    {
        var window = new AssistantWindow { CanAsk = true };
        var askRequested = false;
        window.AskRequested += (_, _) => askRequested = true;
        window.Say(MessageCatalog.All[0], TimeSpan.Zero, canHide: true, offerAsk: true);
        var link = window.FindControl<Button>("AskLinkButton")!;
        Assert.True(link.IsVisible);
        Assert.True(window.FindControl<Button>("HideTipButton")!.IsVisible);
        Capture(window, "assistant-ask-link");
        link.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.True(askRequested);

        // Automatische Nachrichten und ausgeschaltetes Chlämmerli AI: kein Link.
        window.Say(MessageCatalog.All[1], TimeSpan.Zero, canHide: true);
        Assert.False(link.IsVisible);
        window.CanAsk = false;
        window.Say(MessageCatalog.All[2], TimeSpan.Zero, offerAsk: true);
        Assert.False(link.IsVisible);
        Assert.False(window.FindControl<Grid>("LinkRow")!.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void Assistant_CopiesTipToClipboard()
    {
        var window = new AssistantWindow { CanAsk = true };
        var message = MessageCatalog.All.First(m => m.Title == "Merge-Weisheit");
        window.Say(message, TimeSpan.Zero, canHide: true, offerAsk: true, canCopy: true);
        var copy = window.FindControl<Button>("CopyButton")!;
        Assert.True(copy.IsVisible);
        Capture(window, "assistant-copy");

        copy.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        var clipboard = window.Clipboard!;
        var copied = clipboard.TryGetTextAsync().GetAwaiter().GetResult();
        Assert.Equal($"{message.Title}{Environment.NewLine}{message.Text}", copied);
        Assert.Equal("Kopiert!", copy.Content);
        Assert.True(window.IsBubbleOpen);

        // Nächste Nachricht: wieder «Kopieren». Meldungen von Chlämmerli selbst (Updates, Fehler) ohne Link.
        window.Say(MessageCatalog.All[1], TimeSpan.Zero, canCopy: true);
        Assert.Equal("Kopieren", copy.Content);
        window.Say(new Message(MessageKind.Tip, "Neue Version!", "Chlämmerli 9.9 ist da."), TimeSpan.Zero);
        Assert.False(copy.IsVisible);
        Assert.False(window.FindControl<Grid>("LinkRow")!.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void Assistant_CopyProgress_LocksInput()
    {
        var window = new AssistantWindow();
        window.StartAsking("Frag mich.");
        window.ShowWorking("Ich kopiere mein Gehirn auf diesen Rechner … 42 %\nSchliessen bricht ab.");
        Assert.False(window.FindControl<TextBox>("QuestionBox")!.IsEnabled);
        Capture(window, "ask-copying");
        window.Close();
    }

    [AvaloniaFact]
    public void Assistant_LongAnswer_Scrolls()
    {
        var window = new AssistantWindow();
        window.StartAsking("Frag mich.");
        window.BeginAnswer("Erklär mir alles");
        window.SetAnswer(string.Join(" ", Enumerable.Repeat("Ein ziemlich langer Satz über Software-Entwicklung.", 40)));
        var size = Capture(window, "ask-long");
        Assert.True(size.Height < 600, $"Höhe {size.Height}");
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData(Costume.Christmas)]
    [InlineData(Costume.NewYear)]
    [InlineData(Costume.Easter)]
    [InlineData(Costume.Halloween)]
    public void Assistant_WearsSeasonalCostume(Costume costume)
    {
        var window = new AssistantWindow();
        window.Say(MessageCatalog.Greeting, TimeSpan.Zero);
        window.CloseBubble();
        var name = "costume-" + costume.ToString().ToLowerInvariant();
        var plain = Capture(window, name + "-before");
        window.Costume = costume;
        var dressed = Capture(window, name);
        Assert.True(dressed.Height >= plain.Height);
        window.Say(MessageCatalog.All[0], TimeSpan.Zero);
        Capture(window, name + "-bubble");
        window.Costume = Costume.None;
        window.CloseBubble();
        Assert.Equal(plain, Capture(window, name + "-after"));
        window.Close();
    }

    [AvaloniaFact]
    public void Assistant_WithoutBubble_IsJustTheFigure()
    {
        var window = new AssistantWindow();
        window.Say(MessageCatalog.Greeting, TimeSpan.Zero);
        window.CloseBubble();
        var size = Capture(window, "assistant-figure");
        Assert.False(window.IsBubbleOpen);
        Assert.True(size.Height < 150, $"Höhe {size.Height}");
        window.Close();
    }

    [AvaloniaFact]
    public void Settings_ShowsCurrentValues()
    {
        var window = new SettingsWindow(new AppSettings
        {
            IntervalMinutes = AppSettings.OnlyOnClick, ShowJokes = false, TeamDirectory = @"S:\Team", HiddenMessages = ["a", "b"]
        });
        window.Show();
        Assert.Equal(@"S:\Team", window.FindControl<TextBox>("TeamDirectoryBox")!.Text);
        Assert.Equal("2 Nachrichten ausgeblendet", window.FindControl<TextBlock>("HiddenText")!.Text);
        Assert.True(window.FindControl<CheckBox>("ContextBox")!.IsChecked);
        Assert.Equal("Nur bei Klick auf Icon", window.FindControl<ComboBox>("IntervalBox")!.SelectedItem);
        Assert.False(window.FindControl<CheckBox>("JokesBox")!.IsChecked);
        Assert.True(window.FindControl<CheckBox>("QuietBox")!.IsChecked);
        // Im Testprozess läuft keine veröffentlichte Einzeldatei, also kein Autostart.
        Assert.False(window.FindControl<CheckBox>("AutostartBox")!.IsEnabled);
        Capture(window, "settings");
        window.Close();
    }
}
