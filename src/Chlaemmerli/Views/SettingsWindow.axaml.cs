using System.Security;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Chlaemmerli.Ai;
using Chlaemmerli.Settings;

namespace Chlaemmerli.Views;

public partial class SettingsWindow : Window
{
    private readonly AppSettings original;
    private readonly bool autostartWasEnabled;
    private CancellationTokenSource? serverTest;

    /// <summary>Für die Tests: ein HttpClient mit nachgebautem Server.</summary>
    internal HttpClient? ServerClient { get; init; }

    public SettingsWindow() : this(new AppSettings()) { }

    public SettingsWindow(AppSettings settings)
    {
        InitializeComponent();
        UiTexts.Apply(this, VersionText, AutostartHint, HiddenText, ErrorText, LanguageBox, ServerStatus, ServerModelBox);
        ThemedImages.ShowAiLogo(AiLogo, this);
        original = settings;
        VersionText.Text = Texts.F("Version {0}", App.DisplayVersion);

        autostartWasEnabled = SafeIsAutostartEnabled();
        AutostartBox.IsChecked = autostartWasEnabled;
        AutostartBox.IsEnabled = Autostart.IsSupported;
        AutostartHint.Text = Autostart.IsSupported
            ? Texts.F("Chlämmerli startet dann aus einer lokalen Kopie in {0}, auch ohne Netzlaufwerk. Neuere Versionen ersetzen sie beim Start.",
                LocalInstall.DefaultDirectory)
            : Texts.L("Autostart ist nur mit der veröffentlichten App möglich, nicht unter «dotnet run».");

        LanguageBox.ItemsSource = Texts.Choices.Select(c => c.Name).ToList();
        LanguageBox.SelectedIndex = Math.Max(0, Texts.Choices.ToList().FindIndex(c => c.Dialect == settings.Language));

        GreetBox.IsChecked = settings.GreetOnStart;
        QuietBox.IsChecked = settings.QuietWhenBusy;
        StayVisibleBox.IsChecked = settings.StayVisible;
        SeasonalBox.IsChecked = settings.SeasonalLook;
        IntervalBox.ItemsSource = AppSettings.IntervalChoices.Select(c => Texts.L(c.Label)).ToList();
        IntervalBox.SelectedIndex = IndexOfInterval(settings.IntervalMinutes);
        AutoCloseBox.Value = settings.AutoCloseSeconds;
        TipsBox.IsChecked = settings.ShowTips;
        JokesBox.IsChecked = settings.ShowJokes;
        SayingsBox.IsChecked = settings.ShowSayings;
        ContextBox.IsChecked = settings.ShowContextMessages;
        TeamDirectoryBox.Text = settings.TeamDirectory ?? "";
        UpdatesBox.IsChecked = settings.CheckForUpdates;
        AiBox.IsChecked = settings.AiEnabled;
        AiBuiltInRadio.IsChecked = !settings.AiUseServer;
        AiServerRadio.IsChecked = settings.AiUseServer;
        ServerUrlBox.Text = settings.AiServerUrl ?? "";
        ServerModelBox.Text = settings.AiServerModel ?? "";
        ServerKeyBox.Text = settings.AiServerKey ?? "";
        ServerModelBox.PlaceholderText = Texts.L("Modell-ID");
        AiBox.IsCheckedChanged += (_, _) => EnableAiChoices();
        AiServerRadio.IsCheckedChanged += (_, _) => EnableAiChoices();
        EnableAiChoices();
        ServerUrlBox.TextChanged += (_, _) => WarnIfExposed();
        ServerKeyBox.TextChanged += (_, _) => WarnIfExposed();
        WarnIfExposed();
        Closed += (_, _) => serverTest?.Cancel();
        Opened += (_, _) => FitScreen();
        ShowHiddenCount(settings.HiddenMessages.Count);
    }

    /// <summary>Höchstens so hoch wie der Bildschirm ohne Taskleiste. Was nicht Platz hat, scrollt.</summary>
    private void FitScreen()
    {
        if (Screens.ScreenFromWindow(this) is { } screen)
            MaxHeight = screen.WorkingArea.Height / screen.Scaling - 40;
    }

    /// <summary>Unter der gewählten Quelle stehen ihre Angaben, die andere bleibt eine Zeile.</summary>
    private void EnableAiChoices()
    {
        AiPanel.IsEnabled = AiBox.IsChecked == true;
        ServerPanel.IsVisible = AiServerRadio.IsChecked == true;
        BuiltInHint.IsVisible = !ServerPanel.IsVisible;
    }

    /// <summary>Warnt schon beim Tippen, wenn Fragen und Schlüssel unverschlüsselt an einen anderen Rechner gehen.</summary>
    private void WarnIfExposed()
    {
        ServerWarning.IsVisible = AiServer.TryParseUrl(ServerUrlBox.Text, out var url) && AiServer.IsExposed(url);
        ServerWarning.Text = string.IsNullOrWhiteSpace(ServerKeyBox.Text)
            ? Texts.L("Nicht verschlüsselt: Andere im Netz können deine Fragen mitlesen. Nimm wenn möglich eine Adresse mit https://.")
            : Texts.L("Nicht verschlüsselt: Andere im Netz können deine Fragen und den API-Schlüssel mitlesen. Nimm wenn möglich eine Adresse mit https://.");
    }

    private static string CredentialsInUrl =>
        Texts.L("Benutzername und Passwort gehören nicht in die Adresse. Ein API-Schlüssel hat ein eigenes Feld.");

    /// <summary>Holt die Modelle des Servers. Ist noch keins eingetragen, nimmt es das erste.</summary>
    private async void TestServerClicked(object? sender, RoutedEventArgs e)
    {
        serverTest?.Cancel();
        var cancel = serverTest = new CancellationTokenSource();
        if (!AiServer.TryParseUrl(ServerUrlBox.Text, out var url))
        {
            ShowServerStatus(AiServer.HasCredentials(ServerUrlBox.Text) ? CredentialsInUrl : Texts.L("Diese Adresse verstehe ich nicht."), ok: false);
            return;
        }
        // Für die Liste der Modelle braucht es noch keins.
        var server = new AiServer(url, ServerModelBox.Text?.Trim() ?? "", string.IsNullOrWhiteSpace(ServerKeyBox.Text) ? null : ServerKeyBox.Text.Trim());
        TestServerButton.IsEnabled = false;
        ShowServerStatus(Texts.L("Ich frage nach …"), ok: true);
        try
        {
            var models = await ServerBackend.ListModelsAsync(server, ServerClient, cancel.Token);
            if (cancel.IsCancellationRequested)
                return;
            ServerUrlBox.Text = url.ToString();
            ServerModelBox.ItemsSource = models;
            ErrorText.IsVisible = false;
            if (string.IsNullOrWhiteSpace(ServerModelBox.Text) && models.Count > 0)
                ServerModelBox.Text = models[0];
            ShowServerStatus(models.Count switch
            {
                0 => Texts.L("Verbunden, aber der Server bietet kein Modell an."),
                1 => Texts.L("Verbunden, 1 Modell."),
                _ => Texts.F("Verbunden, {0} Modelle. Die Liste steht beim Modell.", models.Count)
            }, ok: models.Count > 0);
        }
        catch (OperationCanceledException)
        {
            // Fenster geschlossen oder nochmals geklickt.
        }
        catch (AiUnavailableException error)
        {
            if (!cancel.IsCancellationRequested)
                ShowServerStatus(error.Message, ok: false);
        }
        finally
        {
            if (ReferenceEquals(serverTest, cancel))
            {
                serverTest = null;
                TestServerButton.IsEnabled = true;
            }
            cancel.Dispose();
        }
    }

    private void ShowServerStatus(string text, bool ok)
    {
        ServerStatus.Text = text;
        ServerStatus.IsVisible = true;
        // Wie {DynamicResource} im XAML: folgt dem hellen oder dunklen Modus.
        ServerStatus.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable(ok ? "SubtleText" : "ErrorText"));
    }

    /// <summary>«Ausgeblendete wieder zeigen» wurde geklickt.</summary>
    public bool RestoreHidden { get; private set; }

    private void ShowHiddenCount(int count)
    {
        RestoreHiddenButton.IsEnabled = count > 0;
        HiddenText.Text = count switch
        {
            0 => Texts.L("Keine Nachricht ausgeblendet"),
            1 => Texts.L("1 Nachricht ausgeblendet"),
            _ => Texts.F("{0} Nachrichten ausgeblendet", count)
        };
    }

    private void RestoreHiddenClicked(object? sender, RoutedEventArgs e)
    {
        RestoreHidden = true;
        ShowHiddenCount(0);
        HiddenText.Text = Texts.L("Wird beim Speichern zurückgesetzt");
    }

    private static int IndexOfInterval(int minutes)
    {
        var normalized = AppSettings.NearestInterval(minutes);
        for (var i = 0; i < AppSettings.IntervalChoices.Count; i++)
            if (AppSettings.IntervalChoices[i].Minutes == normalized)
                return i;
        return 0;
    }

    /// <summary>Die gespeicherten Einstellungen, oder null bei «Abbrechen».</summary>
    public AppSettings? Result { get; private set; }

    private static bool SafeIsAutostartEnabled()
    {
        try
        {
            return Autostart.IsEnabled();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            Diagnostics.Write("Autostart", error.Message);
            return false;
        }
    }

    private void SaveClicked(object? sender, RoutedEventArgs e)
    {
        ErrorText.IsVisible = false;
        var useServer = AiServerRadio.IsChecked == true;
        var serverUrl = ServerUrlBox.Text;
        if (useServer && AiBox.IsChecked == true)
        {
            if (!AiServer.TryParseUrl(serverUrl, out var url))
            {
                ShowError(AiServer.HasCredentials(serverUrl)
                    ? CredentialsInUrl
                    : Texts.L("Bitte gib die Adresse des Servers an, etwa http://localhost:1234/v1."));
                return;
            }
            if (string.IsNullOrWhiteSpace(ServerModelBox.Text))
            {
                ShowError(Texts.L("Bitte gib das Modell an. «Verbindung testen» zeigt, welche der Server hat."));
                return;
            }
            serverUrl = url.ToString();
        }

        var autostart = AutostartBox.IsChecked == true;
        if (autostart != autostartWasEnabled)
        {
            try
            {
                Autostart.SetEnabled(autostart);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException
                                              or InvalidOperationException or PlatformNotSupportedException)
            {
                Diagnostics.Write("Autostart", error.ToString());
                ShowError(Texts.F("Autostart konnte nicht geändert werden: {0}", error.Message));
                return;
            }
        }

        Result = (original with
        {
            GreetOnStart = GreetBox.IsChecked == true,
            StayVisible = StayVisibleBox.IsChecked == true,
            SeasonalLook = SeasonalBox.IsChecked == true,
            QuietWhenBusy = QuietBox.IsChecked == true,
            IntervalMinutes = IntervalBox.SelectedIndex >= 0
                ? AppSettings.IntervalChoices[IntervalBox.SelectedIndex].Minutes
                : original.IntervalMinutes,
            AutoCloseSeconds = (int)(AutoCloseBox.Value ?? original.AutoCloseSeconds),
            ShowTips = TipsBox.IsChecked == true,
            ShowJokes = JokesBox.IsChecked == true,
            ShowSayings = SayingsBox.IsChecked == true,
            ShowContextMessages = ContextBox.IsChecked == true,
            TeamDirectory = TeamDirectoryBox.Text,
            CheckForUpdates = UpdatesBox.IsChecked == true,
            AiEnabled = AiBox.IsChecked == true,
            AiUseServer = useServer,
            AiServerUrl = serverUrl,
            AiServerModel = ServerModelBox.Text,
            AiServerKey = ServerKeyBox.Text,
            HiddenMessages = RestoreHidden ? [] : original.HiddenMessages,
            Language = LanguageBox.SelectedIndex >= 0 ? Texts.Choices[LanguageBox.SelectedIndex].Dialect : original.Language
        }).Normalized();
        Close();
    }

    private void ShowError(string text)
    {
        ErrorText.Text = text;
        ErrorText.IsVisible = true;
    }

    private void CancelClicked(object? sender, RoutedEventArgs e) => Close();
}
