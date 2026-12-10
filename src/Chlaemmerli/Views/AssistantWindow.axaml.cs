using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Chlaemmerli.Content;

namespace Chlaemmerli.Views;

/// <summary>Eigener Knopf in der Sprechblase anstelle von «Noch ein Tipp».</summary>
internal sealed record BubbleAction(string Label, Action Invoke);

/// <summary>
/// Randloses, transparentes Fenster mit der Büroklammer und ihrer Sprechblase.
/// Die rechte untere Ecke bleibt fest («Anker»), damit die Figur nicht springt, wenn die Blase auf- oder zugeht.
/// </summary>
public partial class AssistantWindow : Window
{
    private const double DragThreshold = 4;
    private readonly DispatcherTimer attentionTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer autoCloseTimer = new();
    private readonly DispatcherTimer stretchTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer copiedTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private PixelPoint? anchor;
    private BubbleAction? currentAction;
    private PixelPoint pressScreen;
    private PixelPoint pressAnchor;
    private bool pressed;
    private bool dragging;

    public AssistantWindow()
    {
        InitializeComponent();
        TranslateFixedTexts();
        Texts.Changed += LanguageChanged;
        ThemedImages.ShowAiLogo(AiLogo, this);
        attentionTimer.Tick += (_, _) =>
        {
            attentionTimer.Stop();
            Classes.Remove("attention");
        };
        stretchTimer.Tick += (_, _) =>
        {
            stretchTimer.Stop();
            Classes.Remove("stretch");
        };
        copiedTimer.Tick += (_, _) =>
        {
            copiedTimer.Stop();
            CopyButton.Content = Texts.L("Kopieren");
        };
        autoCloseTimer.Tick += (_, _) =>
        {
            autoCloseTimer.Stop();
            if (!IsPointerOver)
                Dismiss();
        };
        SizeChanged += (_, _) => ApplyAnchor();
        ScalingChanged += (_, _) => ApplyAnchor();
        // Schon vor dem ersten Bild richtig herum, nicht erst beim Positionieren.
        SetLayout(startsAtTop);
    }

    /// <summary>«Noch ein Tipp» oder ein Klick auf die Figur.</summary>
    public event EventHandler? NextRequested;

    /// <summary>«OK» oder Ablauf der Anzeigedauer.</summary>
    public event EventHandler? Dismissed;

    public event EventHandler? HideRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? ExitRequested;

    /// <summary>Wird nach dem Verschieben ausgelöst, damit die Position gespeichert werden kann.</summary>
    public event EventHandler<PixelPoint>? AnchorMoved;

    internal bool IsBubbleOpen => Bubble.IsVisible;
    internal string BubbleTitle => TipTitle.Text ?? "";
    internal string BubbleText => TipText.Text ?? "";

    /// <summary>
    /// Fester Punkt des Fensters in Bildschirmpixeln: in der unteren Bildschirmhälfte die rechte untere Ecke (Blase darüber),
    /// in der oberen die rechte obere Ecke (Blase darunter). Null = Ecke des Arbeitsbereichs, siehe <see cref="StartsAtTop"/>.
    /// </summary>
    internal PixelPoint? Anchor
    {
        get => anchor;
        set
        {
            anchor = value;
            ApplyAnchor();
        }
    }

    /// <summary>
    /// Ohne gespeicherte Position: oben rechts statt unten rechts. Unter Linux, weil GNOME und KDE ihre Leiste mit den
    /// Tray-Symbolen meist oben haben, und unter macOS, wo die Menüleiste immer oben ist.
    /// </summary>
    internal bool StartsAtTop
    {
        get => startsAtTop;
        set
        {
            startsAtTop = value;
            ApplyAnchor();
        }
    }

    /// <summary>Chlämmerli steht oben, die Blase öffnet sich nach unten.</summary>
    internal bool IsAtTop => atTop;

    private bool startsAtTop = OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();
    private bool atTop;

    /// <summary>Verkleidung je nach Jahreszeit. Mit Hut oder Ohren wird die Figur etwas höher, die Füsse bleiben am Anker.</summary>
    internal Costume Costume
    {
        get => costume;
        set
        {
            if (costume == value)
                return;
            costume = value;
            ChristmasHat.IsVisible = ChristmasLights.IsVisible = value == Costume.Christmas;
            PartyHat.IsVisible = Confetti.IsVisible = value == Costume.NewYear;
            EasterEars.IsVisible = value == Costume.Easter;
            HalloweenHat.IsVisible = Pumpkin.IsVisible = value == Costume.Halloween;
            Character.Height = value is Costume.Christmas or Costume.NewYear or Costume.Easter or Costume.Halloween
                ? FigureHeight + HeadroomForHats
                : FigureHeight;
        }
    }

    /// <summary>Figur (108) und etwas Platz darüber, damit der Kopf beim Strecken nicht oben am Fenster anstösst.</summary>
    private const double FigureHeight = 114;
    private const double HeadroomForHats = 16;
    private Costume costume;

    /// <summary>Die Nachricht, die gerade in der Blase steht.</summary>
    internal Message? CurrentMessage { get; private set; }

    /// <summary>«Nicht mehr zeigen» für die aktuelle Nachricht.</summary>
    public event EventHandler<Message>? HideMessageRequested;

    /// <param name="canHide">Zeigt «Nicht mehr zeigen» (nur für normale Tipps, Witze und Sprüche).</param>
    /// <param name="action">Ersetzt «Noch ein Tipp», etwa durch «Jetzt aktualisieren».</param>
    /// <param name="closeLabel">Beschriftung des Schliessen-Knopfs.</param>
    /// <param name="offerAsk">Zeigt den Link «Frag Chlämmerli …» (nur wenn <see cref="CanAsk"/>).</param>
    /// <param name="canCopy">Zeigt «Kopieren» (Tipps, Witze und Sprüche, nicht Meldungen von Chlämmerli selbst).</param>
    internal void Say(Message message, TimeSpan autoClose, bool canHide = false, BubbleAction? action = null, string? closeLabel = null,
        bool offerAsk = false, bool canCopy = false)
    {
        LeaveAskMode();
        CurrentMessage = message;
        currentAction = action;
        (TipTitle.Text, TipText.Text) = Texts.Show(message);
        TeamBadge.IsVisible = message.FromTeam;
        HideTipButton.IsVisible = canHide;
        CopyButton.IsVisible = canCopy;
        copiedTimer.Stop();
        CopyButton.Content = Texts.L("Kopieren");
        AskLinkButton.IsVisible = offerAsk && CanAsk;
        LinkRow.IsVisible = HideTipButton.IsVisible || CopyButton.IsVisible || AskLinkButton.IsVisible;
        NextTipButton.Content = action?.Label ?? Texts.L("Noch ein Tipp");
        CloseTipButton.Content = closeLabel ?? Texts.L("OK");
        Bubble.IsVisible = true;
        if (!IsVisible)
            Show();
        ApplyAnchor();
        DrawAttention();
        autoCloseTimer.Stop();
        if (autoClose > TimeSpan.Zero)
        {
            autoCloseTimer.Interval = autoClose;
            autoCloseTimer.Start();
        }
    }

    // ── Frag Chlämmerli ──

    /// <summary>Kontextmenü «Frag Chlämmerli …».</summary>
    public event EventHandler? AskRequested;

    /// <summary>Eine Frage wurde abgeschickt.</summary>
    public event EventHandler<string>? QuestionAsked;

    /// <summary>Zeigt «Frag Chlämmerli …» im Kontextmenü der Figur.</summary>
    internal bool CanAsk
    {
        get => AskMenuItem.IsVisible;
        set => AskMenuItem.IsVisible = value;
    }

    internal bool IsAsking => Bubble.IsVisible && AskPanel.IsVisible;

    /// <summary>
    /// Öffnet die Blase mit einem Eingabefeld. Die Blase bleibt offen, bis jemand sie schliesst.
    /// <paramref name="badge"/> sagt, wer antwortet. Ohne ist es das eingebaute Modell.
    /// </summary>
    internal void StartAsking(string intro, string? badge = null)
    {
        CurrentMessage = null;
        currentAction = null;
        AiLogo.IsVisible = true;
        TipTitle.Text = "";
        TipTitle.IsVisible = false;
        TeamBadge.Text = badge ?? Texts.L("Lokales Sprachmodell · Prototyp");
        TeamBadge.IsVisible = true;
        TipText.Text = intro;
        HideTipButton.IsVisible = false;
        CopyButton.IsVisible = false;
        AskLinkButton.IsVisible = false;
        LinkRow.IsVisible = false;
        NextTipButton.IsVisible = false;
        CloseTipButton.Content = Texts.L("Schliessen");
        CloseTipButton.IsDefault = false;
        AskButton.IsDefault = true;
        AskPanel.IsVisible = true;
        QuestionBox.Text = "";
        SetInputEnabled(true);
        Bubble.IsVisible = true;
        autoCloseTimer.Stop();
        if (!IsVisible)
            Show();
        ApplyAnchor();
        DrawAttention();
        Activate();
        Dispatcher.UIThread.Post(() => QuestionBox.Focus(), DispatcherPriority.Input);
    }

    /// <summary>Die Frage steht als Titel, die Antwort folgt Stück für Stück über <see cref="SetAnswer"/>.</summary>
    internal void BeginAnswer(string question)
    {
        TipTitle.Text = question.Length > 80 ? question[..80].TrimEnd() + " …" : question;
        TipTitle.IsVisible = true;
        TipText.Text = Texts.L("Ich denke nach …");
        QuestionBox.Text = "";
        SetInputEnabled(false);
    }

    /// <summary>Chlämmerli arbeitet (Modell kopieren …): Text zeigen, Eingabe sperren.</summary>
    internal void ShowWorking(string text)
    {
        if (!IsAsking)
            return;
        TipText.Text = text;
        SetInputEnabled(false);
    }

    internal void SetAnswer(string text)
    {
        if (!IsAsking)
            return;
        TipText.Text = text;
        TextScroller.ScrollToEnd();
    }

    internal void EndAnswer()
    {
        if (!IsAsking)
            return;
        SetInputEnabled(true);
        QuestionBox.Focus();
    }

    private void SetInputEnabled(bool enabled)
    {
        QuestionBox.IsEnabled = enabled;
        AskButton.IsEnabled = enabled;
        AskButton.Content = enabled ? Texts.L("Fragen") : "…";
    }

    private void LeaveAskMode()
    {
        AskPanel.IsVisible = false;
        AiLogo.IsVisible = false;
        TipTitle.IsVisible = true;
        TeamBadge.Text = Texts.L("Aus dem Team");
        NextTipButton.IsVisible = true;
        CloseTipButton.IsDefault = true;
        AskButton.IsDefault = false;
    }

    private void SubmitQuestion()
    {
        var question = QuestionBox.Text?.Trim();
        if (string.IsNullOrEmpty(question) || !AskButton.IsEnabled)
            return;
        QuestionAsked?.Invoke(this, question);
    }

    private void AskButtonClicked(object? sender, RoutedEventArgs e) => SubmitQuestion();
    private void AskMenuClicked(object? sender, RoutedEventArgs e) => AskRequested?.Invoke(this, EventArgs.Empty);

    private void QuestionKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        e.Handled = true;
        SubmitQuestion();
    }

    internal void CloseBubble()
    {
        autoCloseTimer.Stop();
        Bubble.IsVisible = false;
        LeaveAskMode();
    }

    internal void DrawAttention()
    {
        Classes.Remove("attention");
        Classes.Add("attention");
        attentionTimer.Stop();
        attentionTimer.Start();
    }

    /// <summary>Feste Texte aus dem XAML. Was der Code setzt (Nachricht, Knöpfe der Blase), übersetzt er selbst.</summary>
    private void TranslateFixedTexts() =>
        UiTexts.Apply(this, TipTitle, TipText, TeamBadge, NextTipButton, CloseTipButton, AskButton);

    /// <summary>Neue Sprache: feste Texte und eine offene Nachricht gleich umstellen.</summary>
    private void LanguageChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        TranslateFixedTexts();
        if (IsAsking)
            return;
        LeaveAskMode();
        if (CurrentMessage is { } message && IsBubbleOpen)
        {
            (TipTitle.Text, TipText.Text) = Texts.Show(message);
            if (currentAction is null)
                NextTipButton.Content = Texts.L("Noch ein Tipp");
        }
    });

    /// <summary>Die Klammer streckt sich, etwa bei der Pausen-Erinnerung.</summary>
    internal void Stretch()
    {
        Classes.Remove("stretch");
        Classes.Add("stretch");
        stretchTimer.Stop();
        stretchTimer.Start();
    }

    private void Dismiss()
    {
        CloseBubble();
        Dismissed?.Invoke(this, EventArgs.Empty);
    }

    private void ApplyAnchor()
    {
        // Beim Ziehen bleibt die Anordnung, sonst spränge die Figur. Entschieden wird beim Loslassen.
        if (!dragging)
            SetLayout(anchor is { } fixedPoint ? IsUpperHalf(fixedPoint) : startsAtTop);
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (Bounds.Width <= 0 || screen is null)
            return;
        var area = screen.WorkingArea;
        var scaling = RenderScaling;
        var width = (int)Math.Ceiling(Bounds.Width * scaling);
        var height = (int)Math.Ceiling(Bounds.Height * scaling);
        var corner = anchor ?? new PixelPoint(area.Right - (int)(12 * scaling),
            atTop ? area.Y + (int)(8 * scaling) : area.Bottom - (int)(8 * scaling));
        // Ganz auf den Bildschirm holen, auch wenn der gespeicherte Monitor fehlt oder die Blase am Rand anstösst.
        var desktop = Screens.All.Select(s => s.WorkingArea).Aggregate((a, b) => a.Union(b));
        var x = Math.Clamp(corner.X - width, desktop.X, Math.Max(desktop.X, desktop.Right - width));
        var y = Math.Clamp(atTop ? corner.Y : corner.Y - height, desktop.Y, Math.Max(desktop.Y, desktop.Bottom - height));
        var position = new PixelPoint(x, y);
        if (Position != position)
            Position = position;
    }

    /// <summary>Liegt der Punkt in der oberen Hälfte seines Bildschirms (ohne Taskleiste)?</summary>
    private bool IsUpperHalf(PixelPoint point)
    {
        var screen = Screens.ScreenFromPoint(point) ?? Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is null)
            return startsAtTop;
        var area = screen.WorkingArea;
        return point.Y < area.Y + area.Height / 2;
    }

    /// <summary>Oben: zuerst die Figur, darunter die Blase mit dem Zipfel nach oben. Unten umgekehrt.</summary>
    private void SetLayout(bool top)
    {
        if (top == atTop)
            return;
        atTop = top;
        Layout.Children.Remove(Bubble);
        Layout.Children.Insert(top ? 1 : 0, Bubble);
        Bubble.Margin = top ? new Thickness(0, -4, 0, 0) : new Thickness(0, 0, 0, -4);
        BubbleBody.Margin = top ? new Thickness(0, 15, 0, 0) : new Thickness(0, 0, 0, 15);
        BubbleTail.Data = Geometry.Parse(top ? "M0,16 L16,0 L20,16" : "M0,0 L16,16 L20,0");
        BubbleTail.VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Bottom;
    }

    /// <summary>Der feste Punkt des Fensters, so wie es gerade steht.</summary>
    private PixelPoint CurrentCorner()
    {
        var scaling = RenderScaling;
        var x = Position.X + (int)Math.Ceiling(Bounds.Width * scaling);
        return atTop ? new PixelPoint(x, Position.Y) : new PixelPoint(x, Position.Y + (int)Math.Ceiling(Bounds.Height * scaling));
    }

    /// <summary>
    /// Nach dem Ziehen: Steht die Figur in der oberen Bildschirmhälfte, hängt das Fenster an ihrer oberen Ecke, sonst an der
    /// unteren. Die Figur bleibt dabei, wo sie losgelassen wurde, nur die Blase wechselt die Seite.
    /// </summary>
    private PixelPoint AnchorAtFigure()
    {
        var scaling = RenderScaling;
        var margin = (int)Math.Ceiling(Layout.Margin.Top * scaling);
        var topLeft = Character.PointToScreen(new Point(0, 0));
        var right = Position.X + (int)Math.Ceiling(Bounds.Width * scaling);
        var bottom = topLeft.Y + (int)Math.Ceiling(Character.Bounds.Height * scaling);
        return IsUpperHalf(new PixelPoint(topLeft.X, (topLeft.Y + bottom) / 2))
            ? new PixelPoint(right, topLeft.Y - margin)
            : new PixelPoint(right, bottom + margin);
    }

    private void NextTipClicked(object? sender, RoutedEventArgs e)
    {
        // Das Kontextmenü der Figur meint immer «Tipp anzeigen», nur der Knopf in der Blase trägt die Aktion.
        if (ReferenceEquals(sender, NextTipButton) && currentAction is { } action)
        {
            CloseBubble();
            currentAction = null;
            action.Invoke();
            return;
        }
        NextRequested?.Invoke(this, EventArgs.Empty);
    }

    private void HideTipClicked(object? sender, RoutedEventArgs e)
    {
        if (CurrentMessage is { } message)
            HideMessageRequested?.Invoke(this, message);
        Dismiss();
    }

    /// <summary>Titel und Text so, wie sie in der Blase stehen, also in der gewählten Sprache.</summary>
    internal string CopyText => $"{BubbleTitle}{Environment.NewLine}{BubbleText}";

    /// <summary>«Kopieren»: in die Zwischenablage, die Blase bleibt offen.</summary>
    private async void CopyClicked(object? sender, RoutedEventArgs e)
    {
        if (Clipboard is not { } clipboard || CurrentMessage is null)
            return;
        try
        {
            await clipboard.SetTextAsync(CopyText);
        }
        catch (Exception error)
        {
            Diagnostics.Write("Kopieren", error.ToString());
            return;
        }
        CopyButton.Content = Texts.L("Kopiert!");
        copiedTimer.Stop();
        copiedTimer.Start();
    }

    private void CloseTipClicked(object? sender, RoutedEventArgs e) => Dismiss();
    private void AnimateClicked(object? sender, RoutedEventArgs e) => DrawAttention();
    private void HideClicked(object? sender, RoutedEventArgs e) => HideRequested?.Invoke(this, EventArgs.Empty);
    private void SettingsClicked(object? sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, EventArgs.Empty);
    private void ExitClicked(object? sender, RoutedEventArgs e) => ExitRequested?.Invoke(this, EventArgs.Empty);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsBubbleOpen)
        {
            e.Handled = true;
            Dismiss();
            return;
        }
        base.OnKeyDown(e);
    }

    private void CharacterPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Character).Properties.IsLeftButtonPressed)
            return;
        pressed = true;
        dragging = false;
        pressScreen = this.PointToScreen(e.GetPosition(this));
        pressAnchor = CurrentCorner();
        e.Pointer.Capture(Character);
        e.Handled = true;
    }

    private void CharacterPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!pressed)
            return;
        var now = this.PointToScreen(e.GetPosition(this));
        var dx = now.X - pressScreen.X;
        var dy = now.Y - pressScreen.Y;
        var threshold = DragThreshold * RenderScaling;
        if (!dragging && Math.Abs(dx) < threshold && Math.Abs(dy) < threshold)
            return;
        dragging = true;
        Anchor = new PixelPoint(pressAnchor.X + dx, pressAnchor.Y + dy);
    }

    private void CharacterPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!pressed)
            return;
        var clicked = !dragging;
        pressed = false;
        dragging = false;
        e.Pointer.Capture(null);
        if (clicked)
        {
            if (IsBubbleOpen)
                Dismiss();
            else
                NextRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            // Nach dem Festhalten am Rand die tatsächliche Ecke merken, je nach Bildschirmhälfte oben oder unten.
            Anchor = AnchorAtFigure();
            AnchorMoved?.Invoke(this, anchor!.Value);
        }
    }

    private void CharacterCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        pressed = false;
        dragging = false;
    }

    protected override void OnClosed(EventArgs e)
    {
        attentionTimer.Stop();
        autoCloseTimer.Stop();
        stretchTimer.Stop();
        Texts.Changed -= LanguageChanged;
        base.OnClosed(e);
    }
}
