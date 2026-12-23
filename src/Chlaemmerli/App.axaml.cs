using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using Chlaemmerli.Ai;
using Chlaemmerli.Content;
using Chlaemmerli.Settings;
using Chlaemmerli.Views;

namespace Chlaemmerli;

/// <summary>Läuft im Hintergrund mit einem Tray-Symbol und lässt die Büroklammer in regelmässigen Abständen etwas sagen.</summary>
public sealed class App : Application
{
    internal static string DisplayName { get; } =
        typeof(App).Assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? "Chlämmerli";

    internal static string DisplayVersion { get; } =
        typeof(App).Assembly.GetName().Version?.ToString(3) ?? "–";

    private static readonly IReadOnlySet<MessageKind> AllKinds = Enum.GetValues<MessageKind>().ToHashSet();
    private static readonly TimeSpan BreakIdle = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromHours(4);
    private const int HistorySize = 10;

    private readonly SettingsStore store = new();
    private readonly SharedTips sharedTips;
    private readonly MessageDeck deck;
    private readonly AiAssistant ai;
    private CancellationTokenSource? askCancel;
    /// <summary>Gerade angebotenes Modell zum Kopieren, und das zuletzt abgelehnte (dann nicht bei jedem Öffnen fragen).</summary>
    private string? offeredCopy;
    private string? declinedCopy;
    private NativeMenuItem? askItem;
    private readonly DispatcherTimer messageTimer = new();
    private readonly DispatcherTimer presenceTimer = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly DispatcherTimer updateTimer = new() { Interval = UpdateInterval };
    private readonly DispatcherTimer teamTipsTimer = new() { Interval = TimeSpan.FromMinutes(5) };
    private readonly List<Message> history = [];
    private readonly HashSet<string> occasionsToday = [];
    private DateOnly occasionsDay;
    private int seenTipsRevision;
    private Action? pendingMessage;
    private bool busy;
    private bool shownPaused;
    private DateTime? activeSince = DateTime.Now;
    private readonly BreakCoach breakCoach = new(Random.Shared);
    private Version? offeredUpdate;
    private bool updating;
    private AppSettings settings = new();
    private AssistantWindow? assistant;
    private SettingsWindow? settingsWindow;
    private TrayIcon? tray;
    private bool? trayIsDark;
    private NativeMenuItem? pauseMenu;
    private readonly List<(NativeMenuItem Item, string German)> trayTexts = [];
    private NativeMenuItem? historyMenu;
    private IClassicDesktopStyleApplicationLifetime? desktop;

    public App()
    {
        sharedTips = new SharedTips(() => settings.TeamDirectory);
        deck = new MessageDeck(() => [.. MessageCatalog.All, .. sharedTips.Messages], Random.Shared);
        ai = new AiAssistant(new ModelStore(), () => settings.TeamDirectory, server: () => settings.AiServer);
    }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            desktop = lifetime;
            settings = store.Load();
            Texts.Use(settings.Language);
            Texts.Changed += (_, _) => Dispatcher.UIThread.Post(RefreshTrayTexts);
            Autostart.RefreshIfEnabled();
            CreateTrayIcon();
            CreateAssistant();

            messageTimer.Tick += (_, _) =>
            {
                if (!settings.IsPaused(DateTime.UtcNow))
                    ShowAutomatically(() => SayFromDeck(NextAutomaticMessage()));
            };
            RestartTimer();
            presenceTimer.Tick += (_, _) => CheckPresence();
            presenceTimer.Start();
            updateTimer.Tick += (_, _) => CheckForUpdate(manual: false);
            updateTimer.Start();
            teamTipsTimer.Tick += (_, _) => RefreshTeamTips();
            teamTipsTimer.Start();
            RefreshTeamTips();

            var autostarted = lifetime.Args?.Contains(Autostart.Argument, StringComparer.OrdinalIgnoreCase) == true;
            // Nach der Anmeldung etwas warten, bis sich der Desktop beruhigt hat.
            var delay = TimeSpan.FromSeconds(autostarted ? 15 : 1);
            DispatcherTimer.RunOnce(() =>
            {
                if (store.KeyUnavailable)
                    ShowKeyWarning();
                else if (settings.GreetOnStart && !settings.IsPaused(DateTime.UtcNow))
                    ShowAutomatically(() => Say(settings.ShowContextMessages ? ContextMessages.Greeting(DateTime.Now) : MessageCatalog.Greeting));
                else if (settings.StayVisible && !IsBusy())
                    assistant?.Show();
            }, delay);
            // Nach der Begrüssung einmal nach einer neueren Version schauen.
            DispatcherTimer.RunOnce(() => CheckForUpdate(manual: false), delay + TimeSpan.FromMinutes(1));

            if (Program.ActivationSignal is { } signal)
            {
                var wait = ThreadPool.RegisterWaitForSingleObject(signal,
                    (_, _) => Dispatcher.UIThread.Post(() => ShowMessage(AllKinds)), null, Timeout.Infinite, executeOnlyOnce: false);
                lifetime.Exit += (_, _) => wait.Unregister(null);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static WindowIcon LoadIcon()
    {
        // Windows bekommt die ICO mit den kleinen, gut lesbaren Grössen, Linux und macOS die PNG.
        var file = OperatingSystem.IsWindows() ? "Chlaemmerli.ico" : "Chlaemmerli.png";
        using var stream = AssetLoader.Open(new Uri($"avares://Chlaemmerli/Assets/{file}"));
        return new WindowIcon(stream);
    }

    // ── Tray ──

    private void CreateTrayIcon()
    {
        var showTip = TrayItem("Tipp anzeigen");
        showTip.Click += (_, _) => ShowMessage(new HashSet<MessageKind> { MessageKind.Tip });
        var showJoke = TrayItem("Witz erzählen");
        showJoke.Click += (_, _) => ShowMessage(new HashSet<MessageKind> { MessageKind.Joke });
        var showSaying = TrayItem("Weisheit des Tages");
        showSaying.Click += (_, _) => ShowMessage(new HashSet<MessageKind> { MessageKind.Saying });
        historyMenu = TrayItem("Letzte Nachrichten");
        historyMenu.Menu = [];
        askItem = TrayItem("Frag Chlämmerli …");
        askItem.IsVisible = settings.AiEnabled;
        askItem.Icon = TrayIconArt.AskIcon();
        askItem.Click += (_, _) => StartAsking();
        pauseMenu = new NativeMenuItem(Texts.L("Pause")) { Menu = [] };
        var checkUpdate = TrayItem("Nach Updates suchen");
        checkUpdate.Click += (_, _) => CheckForUpdate(manual: true);
        var openSettings = TrayItem("Einstellungen …");
        openSettings.Click += (_, _) => OpenSettings();
        var exit = TrayItem("Beenden");
        exit.Click += (_, _) => Exit();

        tray = new TrayIcon
        {
            ToolTipText = DisplayName,
            Menu = new NativeMenu
            {
                Items =
                {
                    showTip, showJoke, showSaying, askItem, historyMenu,
                    new NativeMenuItemSeparator(),
                    pauseMenu, checkUpdate, openSettings,
                    new NativeMenuItemSeparator(),
                    exit
                }
            }
        };
        tray.Clicked += (_, _) => ShowMessage(AllKinds);
        // macOS färbt ein Vorlagensymbol selbst passend zur Menüleiste, hell oder dunkel. Nur die Form zählt.
        if (OperatingSystem.IsMacOS())
            MacOSProperties.SetIsTemplateIcon(tray, true);
        RefreshTrayIcon();
        // Wechselt das System zwischen hell und dunkel, bekommt das Symbol die passende Farbe. Die Taskleiste von
        // Windows hat einen eigenen Modus, den prüft zusätzlich CheckPresence alle 30 Sekunden.
        if (PlatformSettings is { } platform)
            platform.ColorValuesChanged += (_, _) => Dispatcher.UIThread.Post(RefreshTrayIcon);
        TrayIcon.SetIcons(this, [tray]);
        RefreshPauseMenu();
        RefreshHistoryMenu();
    }

    /// <summary>Menüeintrag, der beim Wechsel der Sprache mitwechselt.</summary>
    private NativeMenuItem TrayItem(string german)
    {
        var item = new NativeMenuItem(Texts.L(german));
        trayTexts.Add((item, german));
        return item;
    }

    private void RefreshTrayTexts()
    {
        foreach (var (item, german) in trayTexts)
            item.Header = Texts.L(german);
        RefreshPauseMenu();
        RefreshHistoryMenu();
    }

    /// <summary>Helle Klammer auf dunkler Leiste, dunkle auf heller. Neu gezeichnet nur, wenn sich das ändert.</summary>
    private void RefreshTrayIcon()
    {
        if (tray is null)
            return;
        var dark = PanelTheme.IsDark(PlatformSettings?.GetColorValues().ThemeVariant);
        if (dark == trayIsDark)
            return;
        trayIsDark = dark;
        tray.Icon = TrayIconArt.Create(dark);
    }

    private void RefreshPauseMenu()
    {
        if (pauseMenu?.Menu is not { } menu)
            return;
        var now = DateTime.UtcNow;
        var paused = shownPaused = settings.IsPaused(now);
        var label = PauseLabel(settings.PausedUntil, now);
        pauseMenu.Header = paused ? Texts.F("Pause ({0})", label) : Texts.L("Pause");
        if (tray is not null)
            tray.ToolTipText = paused ? Texts.F("{0} – pausiert {1}", DisplayName, label) : DisplayName;

        menu.Items.Clear();
        AddPauseItem(menu, Texts.L("1 Stunde"), () => DateTime.UtcNow.AddHours(1));
        AddPauseItem(menu, Texts.L("Bis morgen früh"), () => DateTime.Today.AddDays(1).AddHours(7).ToUniversalTime());
        AddPauseItem(menu, Texts.L("Bis auf Weiteres"), () => DateTime.MaxValue);
        menu.Items.Add(new NativeMenuItemSeparator());
        var resume = new NativeMenuItem(Texts.L("Fortsetzen")) { IsEnabled = paused };
        resume.Click += (_, _) => SetPause(null);
        menu.Items.Add(resume);
    }

    private void AddPauseItem(NativeMenu menu, string header, Func<DateTime> until)
    {
        var item = new NativeMenuItem(header);
        item.Click += (_, _) => SetPause(until());
        menu.Items.Add(item);
    }

    /// <summary>«bis 14:30», «bis morgen 07:00» oder «bis auf Weiteres».</summary>
    internal static string PauseLabel(DateTime? untilUtc, DateTime nowUtc)
    {
        if (untilUtc is not { } until || until <= nowUtc)
            return "";
        if (until == DateTime.MaxValue)
            return Texts.L("bis auf Weiteres");
        var local = until.ToLocalTime();
        var today = nowUtc.ToLocalTime().Date;
        return local.Date == today ? Texts.F("bis {0:HH:mm}", local)
            : local.Date == today.AddDays(1) ? Texts.F("bis morgen {0:HH:mm}", local)
            : Texts.F("bis {0:dd.MM. HH:mm}", local);
    }

    private void SetPause(DateTime? until)
    {
        SaveSettings(settings with { PausedUntil = until });
        if (until is not null)
            pendingMessage = null;
        RefreshPauseMenu();
        RestartTimer();
    }

    private void RefreshHistoryMenu()
    {
        if (historyMenu?.Menu is not { } menu)
            return;
        menu.Items.Clear();
        if (history.Count == 0)
        {
            menu.Items.Add(new NativeMenuItem(Texts.L("Noch keine")) { IsEnabled = false });
            return;
        }
        foreach (var message in history)
        {
            var (title, text) = Texts.Show(message);
            var preview = text.Length > 45 ? text[..45].TrimEnd() + " …" : text;
            var item = new NativeMenuItem($"{title}: {preview}");
            item.Click += (_, _) => SayFromDeck(message, offerAsk: true);
            menu.Items.Add(item);
        }
    }

    private void Remember(Message message)
    {
        history.RemoveAll(m => m.Key == message.Key);
        history.Insert(0, message);
        if (history.Count > HistorySize)
            history.RemoveRange(HistorySize, history.Count - HistorySize);
        RefreshHistoryMenu();
    }

    // ── Büroklammer ──

    private void CreateAssistant()
    {
        assistant = new AssistantWindow { Icon = LoadIcon() };
        if (settings is { AnchorX: { } x, AnchorY: { } y })
            assistant.Anchor = new PixelPoint(x, y);
        assistant.NextRequested += (_, _) => ShowMessage(AllKinds);
        assistant.Dismissed += (_, _) =>
        {
            askCancel?.Cancel();
            if (offeredCopy is not null)
            {
                declinedCopy = offeredCopy;
                offeredCopy = null;
            }
            if (!settings.StayVisible || busy)
                assistant.Hide();
        };
        assistant.HideRequested += (_, _) =>
        {
            assistant.CloseBubble();
            assistant.Hide();
        };
        assistant.HideMessageRequested += (_, message) =>
        {
            SaveSettings(settings with { HiddenMessages = [.. settings.HiddenMessages, message.Key] });
            history.RemoveAll(m => m.Key == message.Key);
            RefreshHistoryMenu();
        };
        UpdateCostume();
        assistant.CanAsk = settings.AiEnabled;
        assistant.AskRequested += (_, _) => StartAsking();
        assistant.QuestionAsked += (_, question) => Ask(question);
        assistant.SettingsRequested += (_, _) => OpenSettings();
        assistant.ExitRequested += (_, _) => Exit();
        assistant.AnchorMoved += (_, corner) => SaveSettings(settings with { AnchorX = corner.X, AnchorY = corner.Y });
    }

    /// <summary>Zieht der Büroklammer an, was zur Jahreszeit passt. Läuft auch über Mitternacht weiter.</summary>
    private void UpdateCostume()
    {
        if (assistant is not null)
            assistant.Costume = settings.SeasonalLook ? Seasons.For(DateOnly.FromDateTime(DateTime.Now)) : Costume.None;
    }

    /// <summary>Von Hand angefordert (Klick auf Icon oder Figur): sofort, auch während Pause und «Nicht stören».</summary>
    private void ShowMessage(IReadOnlySet<MessageKind> kinds)
    {
        SayFromDeck(NextFromDeck(kinds.Count > 0 ? kinds : AllKinds), offerAsk: true);
        // Nach einer Nachricht von Hand beginnt die Wartezeit von vorn.
        RestartTimer();
    }

    private Message? NextFromDeck(IReadOnlySet<MessageKind> kinds)
    {
        // Neue oder geänderte tips.json: neu mischen, damit die Team-Tipps bald drankommen.
        if (sharedTips.Revision != seenTipsRevision)
        {
            seenTipsRevision = sharedTips.Revision;
            deck.Reset();
        }
        var hidden = settings.HiddenMessages.ToHashSet();
        return deck.Next(kinds, m => !hidden.Contains(m.Key));
    }

    /// <summary>Für das Intervall: zuerst ein passender Anlass (Morgen, Mittag, Freitag …), sonst der normale Stapel.</summary>
    private Message? NextAutomaticMessage()
    {
        if (settings.ShowContextMessages)
        {
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);
            if (today != occasionsDay)
            {
                occasionsDay = today;
                occasionsToday.Clear();
            }
            if (ContextMessages.Pick(new ContextState(now, occasionsToday), Random.Shared) is { } occasion)
            {
                occasionsToday.Add(occasion.Key);
                return occasion.Message;
            }
        }
        return NextFromDeck(settings.Kinds);
    }

    /// <summary>Zeigt eine Nachricht und merkt sie im Verlauf. Katalog- und Team-Nachrichten lassen sich ausblenden.</summary>
    private void SayFromDeck(Message? message, bool offerAsk = false)
    {
        if (message is null)
            return;
        var canHide = message.FromTeam || MessageCatalog.All.Contains(message);
        Say(message, canHide, offerAsk: offerAsk, canCopy: true);
        Remember(message);
    }

    private void Say(Message message, bool canHide = false, BubbleAction? action = null, string? closeLabel = null, bool offerAsk = false,
        bool canCopy = false)
    {
        askCancel?.Cancel();
        offeredCopy = null;
        assistant?.Say(message, TimeSpan.FromSeconds(settings.AutoCloseSeconds), canHide, action, closeLabel,
            offerAsk && settings.AiEnabled, canCopy);
    }

    // ── Frag Chlämmerli ──

    internal const string AskIntro = "Frag mich etwas zu Software-Entwicklung. Ich bin ein kleines Sprachmodell, das nur auf diesem " +
                                    "Rechner läuft, und irre mich öfter. Prüf also, was ich sage.";

    internal const string AskIntroServer = "Frag mich etwas zu Software-Entwicklung. Ich antworte mit {0} auf dem Server {1} und irre mich " +
                                          "manchmal. Prüf also, was ich sage.";

    private string Intro() => settings.AiServer is { } server ? Texts.F(AskIntroServer, server.Model, server.Host) : Texts.L(AskIntro);

    private string? Badge() => settings.AiServer is { } server ? Texts.F("Server {0} · Prototyp", server.Host) : null;

    private async void StartAsking()
    {
        if (!settings.AiEnabled)
        {
            Say(new Message(MessageKind.Tip, "Frag Chlämmerli", "«Frag Chlämmerli» ist ausgeschaltet. Du kannst es in den Einstellungen unter «Chlämmerli AI» einschalten."));
            return;
        }
        askCancel?.Cancel();
        if (settings.AiUseServer)
        {
            // Eigener Server: nichts kopieren oder herunterladen. Fehlt etwas, nicht still aufs eingebaute Modell wechseln.
            if (settings.AiServer is null)
            {
                Say(new Message(MessageKind.Tip, "Frag Chlämmerli", "Für «Frag Chlämmerli» fehlen noch Adresse oder Modell des Servers. " +
                                                                "Du findest sie in den Einstellungen unter «Chlämmerli AI»."));
                return;
            }
            ai.StartConversation();
            assistant?.StartAsking(Intro(), Badge());
            return;
        }
        // Liegt im Team-Ordner ein (neues) Modell? Das Netzlaufwerk kann hängen, also im Hintergrund nachsehen.
        var (pending, hasLocal) = await Task.Run(() => (ai.PendingCopy(), ai.HasLocalModel));
        if (pending is not null && !(hasLocal && declinedCopy == CopyKey(pending)))
        {
            OfferModelCopy(ModelSource.FromFile(pending), hasLocal);
            return;
        }
        if (!hasLocal)
        {
            // Kein Team-Ordner (etwa unter Linux) oder keins darin: aus dem Internet holen.
            OfferModelCopy(ModelDownload.Source(), hasLocal: false);
            return;
        }
        ai.StartConversation();
        assistant?.StartAsking(Intro());
    }

    private static string CopyKey(FileInfo model) => model.FullName + "|" + model.Length;

    /// <summary>Das Modell ist rund 1 GB gross. Kopiert oder heruntergeladen wird nur, wenn der Benutzer zustimmt.</summary>
    private void OfferModelCopy(ModelSource source, bool hasLocal)
    {
        var size = ModelStore.FormatSize(source.Length);
        var text = source.IsDownload
            ? Texts.F("Für «Frag Chlämmerli» brauche ich zuerst ein Gehirn: ein Sprachmodell von {0} (Qwen2.5 von Hugging Face). " +
                      "Soll ich es aus dem Internet laden? Das passiert nur einmal.", size)
            : hasLocal
                ? Texts.F("Im Team-Ordner liegt ein neues Gehirn für mich ({0}). Soll ich es auf diesen Rechner kopieren? Das alte lösche ich danach.", size)
                : Texts.F("Für «Frag Chlämmerli» muss ich zuerst mein Gehirn auf diesen Rechner kopieren: {0} aus dem Team-Ordner. Das passiert nur einmal.", size);
        Say(new Message(MessageKind.Tip, "Frag Chlämmerli", text),
            action: new BubbleAction(Texts.F(source.IsDownload ? "Herunterladen ({0})" : "Kopieren ({0})", size), () => InstallModel(source)),
            closeLabel: Texts.L("Später"));
        offeredCopy = source.Origin + "|" + source.Length;
    }

    private async void InstallModel(ModelSource source)
    {
        offeredCopy = null;
        if (assistant is not { } window)
            return;
        askCancel?.Cancel();
        var cancel = askCancel = new CancellationTokenSource();
        var doing = Texts.L(source.IsDownload ? "Ich lade mein Gehirn herunter" : "Ich kopiere mein Gehirn auf diesen Rechner");
        window.StartAsking(Texts.L(AskIntro));
        window.ShowWorking(doing + " …");
        var lastPercent = -1;
        var progress = new Progress<double>(fraction =>
        {
            var percent = (int)(fraction * 100);
            if (percent == lastPercent || cancel.IsCancellationRequested)
                return;
            lastPercent = percent;
            window.ShowWorking(Texts.F("{0} … {1} %\nSchliessen bricht ab.", doing, percent));
        });
        try
        {
            await Task.Run(() => ai.InstallAsync(source, progress, cancel.Token), cancel.Token);
            ai.StartConversation();
            window.SetAnswer(Texts.L("Fertig, ich bin bereit!") + " " + Texts.L(AskIntro));
        }
        catch (OperationCanceledException)
        {
            // Blase geschlossen: die halbe Datei ist schon weg.
        }
        catch (AiUnavailableException error)
        {
            window.SetAnswer(error.Message);
        }
        catch (HttpRequestException error)
        {
            Diagnostics.Write("Chlämmerli AI", error.ToString());
            window.SetAnswer(Texts.F("Das Herunterladen hat nicht geklappt: {0} Ohne Internet geht es auch über den Unterordner «ai» im Team-Ordner.",
                error.Message));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Chlämmerli AI", error.ToString());
            window.SetAnswer(Texts.F(source.IsDownload ? "Das Herunterladen hat nicht geklappt: {0}" : "Das Kopieren hat nicht geklappt: {0}",
                error.Message));
        }
        finally
        {
            if (ReferenceEquals(askCancel, cancel))
            {
                askCancel = null;
                window.EndAnswer();
            }
            cancel.Dispose();
        }
    }

    private async void Ask(string question)
    {
        if (assistant is not { } window)
            return;
        askCancel?.Cancel();
        var cancel = askCancel = new CancellationTokenSource();
        window.BeginAnswer(question);
        try
        {
            // Rechnen im Hintergrund, die Blase bekommt die Antwort Stück für Stück.
            await Task.Run(async () =>
            {
                var answer = new System.Text.StringBuilder();
                await foreach (var piece in ai.AskAsync(question, status => Dispatcher.UIThread.Post(() => window.SetAnswer(status)), cancel.Token))
                {
                    var text = ForBubble(answer.Append(piece).ToString());
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (!cancel.IsCancellationRequested)
                            window.SetAnswer(text);
                    });
                }
                if (answer.Length == 0)
                    Dispatcher.UIThread.Post(() => window.SetAnswer(Texts.L("Dazu fällt mir leider nichts ein.")));
            }, cancel.Token);
        }
        catch (OperationCanceledException)
        {
            // Blase geschlossen oder neue Frage.
        }
        catch (AiUnavailableException error)
        {
            window.SetAnswer(error.Message);
        }
        catch (Exception error)
        {
            Diagnostics.Write("Chlämmerli AI", error.ToString());
            window.SetAnswer(Texts.F("Hoppla, mein Gehirn streikt: {0}", error.Message));
        }
        finally
        {
            if (ReferenceEquals(askCancel, cancel))
            {
                askCancel = null;
                window.EndAnswer();
            }
            cancel.Dispose();
        }
    }

    /// <summary>Die Blase zeigt reinen Text: Markdown-Fettschrift und Überschriften weg.</summary>
    internal static string ForBubble(string text) =>
        text.Replace("**", "", StringComparison.Ordinal).Replace("### ", "", StringComparison.Ordinal).Trim();

    /// <summary>tips.json im Hintergrund lesen: Ein hängendes Netzlaufwerk soll die Oberfläche nicht blockieren.</summary>
    private void RefreshTeamTips() => _ = Task.Run(sharedTips.Refresh);

    // ── Nicht stören und Pausen-Erkennung ──

    private bool IsBusy()
    {
        if (!settings.QuietWhenBusy)
            return busy = false;
        var reason = Presence.BusyReason();
        if (reason is not null && !busy)
            Diagnostics.Write("Nicht stören", reason);
        return busy = reason is not null;
    }

    /// <summary>
    /// Nachrichten, die Chlämmerli von sich aus zeigt (Begrüssung, Intervall, Update-Hinweis). Ist gerade ein ungünstiger Moment,
    /// wartet die Nachricht, bis die Präsentation, das Vollbild oder der Anruf vorbei ist.
    /// </summary>
    private void ShowAutomatically(Action show)
    {
        if (IsBusy() || assistant?.IsAsking == true)
        {
            pendingMessage = show;
            return;
        }
        pendingMessage = null;
        show();
    }

    private void CheckPresence()
    {
        TrackActivity();
        UpdateCostume();
        RefreshTrayIcon();
        if (ai.UnloadIfIdle(DateTime.UtcNow))
            Diagnostics.Write("Chlämmerli AI", "Modell nach Leerlauf freigegeben");
        if (settings.IsPaused(DateTime.UtcNow) != shownPaused)
        {
            RefreshPauseMenu(); // Pause ist abgelaufen.
            RestartTimer();
        }

        var wasBusy = busy;
        if (IsBusy())
        {
            // Eine stehende Büroklammer räumt bei Präsentation oder Anruf den Bildschirm. Eine offene Blase bleibt,
            // denn die hat jemand gerade selbst angeklickt.
            if (!wasBusy && assistant is { IsVisible: true, IsBubbleOpen: false })
                assistant.Hide();
            return;
        }
        if (pendingMessage is { } show)
            ShowAutomatically(show);
        else if (wasBusy && settings.StayVisible && assistant is { IsVisible: false })
            assistant.Show();
        CheckBreak();
    }

    /// <summary>
    /// Pausen-Erinnerung im eigenen Takt, unabhängig vom Intervall der Tipps. Nur wenn Chlämmerli von sich aus etwas zeigen
    /// darf und gerade keine Blase offen ist. Sonst wartet sie bis zur nächsten Prüfung.
    /// </summary>
    private void CheckBreak()
    {
        if (!settings.ShowContextMessages || !settings.ShowsAutomatically || settings.IsPaused(DateTime.UtcNow)
            || assistant is null || assistant.IsBubbleOpen)
            return;
        if (breakCoach.Check(DateTime.Now, activeSince) is not { } reminder)
            return;
        Say(reminder, action: new BubbleAction(Texts.L(BreakCoach.SnoozeLabel), () =>
        {
            breakCoach.Snooze(DateTime.Now);
            if (!settings.StayVisible)
                assistant.Hide();
        }), closeLabel: Texts.L(BreakCoach.LeaveLabel));
        Remember(reminder);
        assistant.Stretch();
    }

    /// <summary>Zehn Minuten ohne Eingabe gelten als Pause. Danach beginnt die Arbeitszeit von vorn.</summary>
    private void TrackActivity()
    {
        if (Presence.IdleTime() is not { } idle)
        {
            activeSince = null; // Unbekannt (Linux): keine Pausen-Erinnerung.
            return;
        }
        if (idle >= BreakIdle)
            activeSince = null;
        else
            activeSince ??= DateTime.Now - idle;
    }

    // ── Updates ──

    private async void CheckForUpdate(bool manual)
    {
        if (!manual && !settings.CheckForUpdates)
            return;
        var directory = settings.TeamDirectory;
        if (string.IsNullOrWhiteSpace(directory) || !UpdateCheck.SupportsTeamDirectory)
        {
            // Ohne Team-Ordner kommen Updates aus den GitHub-Releases. Ebenso, wenn diese App keinen Schlüssel zum Prüfen kennt.
            CheckForGitHubUpdate(manual);
            return;
        }
        // Das Netzlaufwerk kann hängen, also nicht im UI-Thread suchen.
        var update = await Task.Run(() => UpdateCheck.FindNewer(directory, LocalInstall.CurrentVersion));
        if (update is null)
        {
            if (manual)
                SayUpToDate();
            return;
        }
        OfferUpdate(update.Version, manual, new BubbleAction(Texts.L("Jetzt aktualisieren"), () => ApplyUpdate(update)));
    }

    private async void CheckForGitHubUpdate(bool manual)
    {
        // Unter «dotnet run» gibt es keine Programmdatei zum Ersetzen, dann nur den Hinweis mit Link.
        var kind = GitHubUpdate.CurrentKind;
        GitHubRelease? release;
        try
        {
            release = await GitHubUpdate.FindNewerAsync(LocalInstall.CurrentVersion, kind ?? PackageKind.WindowsExe);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Diagnostics.Write("Update", error.Message);
            if (manual)
                Say(new Message(MessageKind.Tip, "Hoppla!", Texts.F("Ich erreiche GitHub gerade nicht: {0}", error.Message)));
            return;
        }
        if (release is null)
        {
            if (manual)
                SayUpToDate();
            return;
        }
        OfferUpdate(release.Version, manual, kind is { } package
            ? new BubbleAction(Texts.L("Jetzt aktualisieren"), () => ApplyGitHubUpdate(release, package))
            : new BubbleAction(Texts.L("Zur Download-Seite"), OpenReleasesPage));
    }

    private void SayUpToDate() => Say(new Message(MessageKind.Tip, "Alles aktuell",
        Texts.F("Du hast die neueste Version {0}. Ich bin so frisch, wie eine Büroklammer nur sein kann.", DisplayVersion)));

    /// <summary>Jede Version bietet Chlämmerli nur einmal von selbst an, «Nach Updates suchen» immer.</summary>
    private void OfferUpdate(Version version, bool manual, BubbleAction action)
    {
        if (!manual && version == offeredUpdate)
            return;
        offeredUpdate = version;
        void Offer() => Say(
            new Message(MessageKind.Tip, "Neue Version!",
                Texts.F("Chlämmerli {0} ist da (du hast {1}). Soll ich mich kurz neu starten?", version.ToString(3), DisplayVersion)),
            action: action,
            closeLabel: Texts.L("Später"));
        if (manual)
            Offer();
        else
            ShowAutomatically(Offer);
    }

    private async void ApplyGitHubUpdate(GitHubRelease release, PackageKind kind)
    {
        if (updating)
            return;
        updating = true;
        Say(new Message(MessageKind.Tip, "Neue Version!",
            Texts.F("Ich lade Chlämmerli {0} herunter und starte danach kurz neu.", release.Version.ToString(3))));
        try
        {
            var executable = Autostart.ExecutablePath;
            await Task.Run(() => GitHubUpdate.InstallAsync(release, executable, kind));
            UpdateCheck.Launch(executable);
            Exit();
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or InvalidDataException
                                          or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Diagnostics.Write("Update", error.ToString());
            Say(new Message(MessageKind.Tip, "Hoppla!", Texts.F("Das Update hat nicht geklappt: {0}", error.Message)),
                action: new BubbleAction(Texts.L("Zur Download-Seite"), OpenReleasesPage));
        }
        finally
        {
            updating = false;
        }
    }

    private static void OpenReleasesPage()
    {
        try
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(GitHubUpdate.ReleasesPage.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Diagnostics.Write("Update", error.Message);
        }
    }

    private async void ApplyUpdate(AvailableUpdate update)
    {
        if (updating)
            return;
        updating = true;
        Say(new Message(MessageKind.Tip, "Neue Version!",
            Texts.F("Ich lade Chlämmerli {0} herunter und starte danach kurz neu.", update.Version.ToString(3))));
        try
        {
            UpdateCheck.Launch(await Task.Run(() => UpdateCheck.PrepareAsync(update)));
            Exit();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
                                          or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Diagnostics.Write("Update", error.ToString());
            Say(new Message(MessageKind.Tip, "Hoppla!", Texts.F("Die neue Version liess sich nicht starten: {0}", error.Message)));
        }
        finally
        {
            updating = false;
        }
    }

    // ── Einstellungen ──

    private void RestartTimer()
    {
        messageTimer.Stop();
        if (settings.IsPaused(DateTime.UtcNow) || !settings.ShowsAutomatically ||
            (settings.Kinds.Count == 0 && !settings.ShowContextMessages))
            return;
        messageTimer.Interval = TimeSpan.FromMinutes(settings.IntervalMinutes);
        messageTimer.Start();
    }

    private void OpenSettings()
    {
        if (settingsWindow is not null)
        {
            settingsWindow.Activate();
            return;
        }
        settingsWindow = new SettingsWindow(settings);
        settingsWindow.Closed += (_, _) =>
        {
            if (settingsWindow?.Result is { } edited)
            {
                // Was sich ändern kann, während das Fenster offen ist, kommt vom aktuellen Stand.
                var result = edited with
                {
                    HiddenMessages = settingsWindow.RestoreHidden ? [] : settings.HiddenMessages,
                    PausedUntil = settings.PausedUntil,
                    AnchorX = settings.AnchorX,
                    AnchorY = settings.AnchorY
                };
                var teamChanged = result.TeamDirectory != settings.TeamDirectory;
                SaveSettings(result);
                if (store.KeyUnavailable)
                    ShowKeyWarning();
                Texts.Use(result.Language);
                if (teamChanged)
                {
                    RefreshTeamTips();
                    CheckForUpdate(manual: false);
                }
                RestartTimer();
                UpdateCostume();
                if (askItem is not null)
                    askItem.IsVisible = result.AiEnabled;
                if (assistant is not null)
                    assistant.CanAsk = result.AiEnabled;
                if (!result.QuietWhenBusy && pendingMessage is { } show)
                    ShowAutomatically(show);
                if (assistant is not null)
                {
                    if (result.StayVisible && !assistant.IsVisible)
                        assistant.Show();
                    else if (!result.StayVisible && !assistant.IsBubbleOpen)
                        assistant.Hide();
                }
            }
            settingsWindow = null;
        };
        settingsWindow.Show();
        settingsWindow.Activate();
    }

    private void ShowKeyWarning() => Say(new Message(MessageKind.Tip, "Hoppla!",
        "Schlüsselbund nicht verfügbar. Die bisherige Einstellungsdatei bleibt unverändert. Entsperre den Schlüsselbund und starte Chlämmerli neu."));

    private void SaveSettings(AppSettings value)
    {
        settings = value;
        try
        {
            store.Save(value);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Diagnostics.Write("Einstellungen", error.Message);
        }
    }

    private void Exit()
    {
        messageTimer.Stop();
        presenceTimer.Stop();
        updateTimer.Stop();
        teamTipsTimer.Stop();
        askCancel?.Cancel();
        ai.Dispose();
        settingsWindow?.Close();
        assistant?.Close();
        desktop?.Shutdown();
    }
}
