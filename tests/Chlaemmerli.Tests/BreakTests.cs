using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Chlaemmerli.Content;
using Chlaemmerli.Views;

namespace Chlaemmerli.Tests;

public class BreakTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 8, 0, 0);
    private static readonly TimeSpan Snooze = BreakCoach.SnoozeTime;

    [Fact]
    public void Coach_RemindsAfterTwoHoursWithoutBreak()
    {
        var coach = new BreakCoach(new Random(1));
        Assert.Null(coach.Check(Start.AddHours(1.9), Start));
        Assert.NotNull(coach.Check(Start.AddHours(2), Start));
        Assert.Null(coach.Check(Start.AddHours(2).AddMinutes(1), Start));
    }

    [Fact]
    public void Coach_StaysQuietWithoutKnownActivity()
    {
        // Linux oder gerade Pause: Chlämmerli weiss nicht, wie lange schon gearbeitet wird.
        var coach = new BreakCoach(new Random(1));
        Assert.Null(coach.Check(Start.AddHours(5), activeSince: null));
    }

    [Fact]
    public void Coach_CatchesYouWorkingAfterTheReminder()
    {
        var coach = new BreakCoach(new Random(1));
        var reminder = coach.Check(Start.AddHours(2), Start)!;
        Assert.Null(coach.Check(Start.AddHours(2) + Snooze - TimeSpan.FromMinutes(1), Start));

        var caught = coach.Check(Start.AddHours(2) + Snooze, Start);
        Assert.NotNull(caught);
        Assert.NotEqual(reminder, caught);
        // Nur einmal ertappen, danach erst wieder nach zwei Stunden.
        Assert.Null(coach.Check(Start.AddHours(3.5), Start));
        Assert.NotNull(coach.Check(Start.AddHours(4), Start));
    }

    [Fact]
    public void Coach_ABreakEndsTheFollowUp()
    {
        var coach = new BreakCoach(new Random(1));
        Assert.NotNull(coach.Check(Start.AddHours(2), Start));
        // Zehn Minuten ohne Eingabe: Pause. Danach beginnt die Arbeitszeit neu.
        Assert.Null(coach.Check(Start.AddHours(2).AddMinutes(12), activeSince: null));
        var back = Start.AddHours(2).AddMinutes(13);
        Assert.Null(coach.Check(Start.AddHours(2) + Snooze, back));
        Assert.Null(coach.Check(back.AddHours(1.9), back));
        Assert.NotNull(coach.Check(back.AddHours(2), back));
    }

    [Fact]
    public void Coach_SnoozeComesBackMoreInsistent()
    {
        var coach = new BreakCoach(new Random(1));
        var now = Start.AddHours(2);
        Assert.NotNull(coach.Check(now, Start));
        var seen = new List<string>();
        for (var i = 0; i < 5; i++)
        {
            coach.Snooze(now);
            Assert.Null(coach.Check(now + Snooze - TimeSpan.FromSeconds(30), Start));
            now += Snooze;
            var message = coach.Check(now, Start);
            Assert.NotNull(message);
            seen.Add(message.Title);
        }
        Assert.Contains(seen[0], new[] { "Die 15 Minuten sind um", "Ding-dong!" });
        Assert.Contains(seen[1], new[] { "Schon wieder ich", "Verhandlungssache" });
        Assert.Contains(seen[4], new[] { "Ticket eröffnet", "Snooze-Rekord", "Letzter Versuch" });
    }

    [Fact]
    public void Coach_MessagesFitIntoTheBubble()
    {
        var messages = BreakCoach.AllMessages.ToList();
        Assert.True(messages.Count >= 15);
        Assert.All(messages, m => Assert.Null(MessageRules.Check(m.Title, m.Text)));
        Assert.All(messages, m => Assert.DoesNotContain("ß", m.Title + m.Text));
        Assert.Equal(messages.Count, messages.Select(m => m.Text).Distinct().Count());
    }

    [AvaloniaFact]
    public void Bubble_OffersToSnoozeOrLeave()
    {
        var window = new AssistantWindow { StartsAtTop = false };
        var snoozed = false;
        var message = new BreakCoach(new Random(1)).Check(Start.AddHours(2), Start)!;
        window.Say(message, TimeSpan.Zero, action: new BubbleAction(BreakCoach.SnoozeLabel, () => snoozed = true),
            closeLabel: BreakCoach.LeaveLabel);
        window.Stretch();
        Dispatcher.UIThread.RunJobs();

        var snooze = window.FindControl<Button>("NextTipButton")!;
        var leave = window.FindControl<Button>("CloseTipButton")!;
        Assert.Equal(BreakCoach.SnoozeLabel, snooze.Content);
        Assert.Equal(BreakCoach.LeaveLabel, leave.Content);
        Assert.Contains("stretch", window.Classes);
        Capture(window, "break-reminder");

        // Mitten im Strecken: Die Klammer ist länger, der Kopf bleibt im Fenster.
        var scale = (ScaleTransform)((TransformGroup)window.FindControl<Canvas>("ClipFigure")!.RenderTransform!).Children[0];
        // Headless läuft keine Animationsuhr. Darum die Schlüsselbilder prüfen und die längste Pose von Hand stellen.
        var stretch = window.Styles.OfType<Avalonia.Styling.Style>().Single(st => st.Selector?.ToString()?.Contains("stretch") == true);
        var values = stretch.Animations.OfType<Avalonia.Animation.Animation>().Single().Children
            .SelectMany(frame => frame.Setters.OfType<Avalonia.Styling.Setter>())
            .Where(setter => setter.Property == ScaleTransform.ScaleYProperty)
            .Select(setter => Convert.ToDouble(setter.Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        Assert.InRange(values.Max(), 1.05, 1.08);
        Assert.Equal(1, values.Last());
        // Die stehenden Animationen hätten Vorrang vor Werten von Hand. In der App kommt das Strecken erst nach dem Hüpfer.
        window.Classes.Remove("stretch");
        StopHop(window);
        scale.ScaleY = values.Max();
        scale.ScaleX = 0.93;
        Capture(window, "break-stretch");
        var figure = window.FindControl<Canvas>("ClipFigure")!;
        var head = figure.TranslatePoint(new Avalonia.Point(figure.Bounds.Width / 2, -3), window)!.Value;
        // Kleine Toleranz: Die Transformationen ergeben etwa -5e-15 statt genau 0.
        Assert.True(head.Y >= -1e-6, $"Der Kopf bleibt im Fenster (y = {head.Y}).");
        scale.ScaleY = scale.ScaleX = 1;

        snooze.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(snoozed);
        Assert.False(window.IsBubbleOpen);
        window.Close();
    }

    [AvaloniaFact]
    public void Stretch_AtTheTop_KeepsTheHeadInTheWindow()
    {
        // Oben (Linux) steht die Figur zuoberst im Fenster, die Blase darunter.
        var window = new AssistantWindow { StartsAtTop = true };
        window.Say(new Message(MessageKind.Tip, "Pause", "Streck dich!"), TimeSpan.Zero);
        Dispatcher.UIThread.RunJobs();
        StopHop(window);
        var figure = window.FindControl<Canvas>("ClipFigure")!;
        var scale = (ScaleTransform)((TransformGroup)figure.RenderTransform!).Children[0];
        scale.ScaleY = 1.08;
        Dispatcher.UIThread.RunJobs();
        var head = figure.TranslatePoint(new Point(figure.Bounds.Width / 2, -3), window)!.Value;
        // Kleine Toleranz: Die Transformationen ergeben etwa -5e-15 statt genau 0.
        Assert.True(head.Y >= -1e-6, $"Der Kopf bleibt im Fenster (y = {head.Y}).");
        window.Close();
    }

    /// <summary>
    /// Beendet den Hüpfer nach einer neuen Nachricht. Auf langsamen Runnern läuft er sonst noch und hebt die Figur
    /// zusätzlich zum Strecken um bis zu 6 Pixel an.
    /// </summary>
    private static void StopHop(Window window)
    {
        window.Classes.Remove("attention");
        Dispatcher.UIThread.RunJobs();
        var figure = window.FindControl<Canvas>("ClipFigure")!;
        ((TranslateTransform)((TransformGroup)figure.RenderTransform!).Children[2]).Y = 0;
        Dispatcher.UIThread.RunJobs();
    }

    private static void Capture(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Kein Frame gerendert.");
        var directory = Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(directory);
        frame.Save(Path.Combine(directory, name + ".png"), new PngBitmapEncoderOptions());
    }
}
