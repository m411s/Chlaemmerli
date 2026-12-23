using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Chlaemmerli.Ai;
using Chlaemmerli.Settings;
using Chlaemmerli.Views;

namespace Chlaemmerli.Tests;

/// <summary>«Frag Chlämmerli» über einen eigenen OpenAI-kompatiblen Server, mit nachgebautem Server statt LM Studio oder ollama.</summary>
public sealed class ServerBackendTests
{
    private static readonly AiServer Server = new(new Uri("http://localhost:1234/v1"), "qwen3-4b", "geheim");

    private static readonly IReadOnlyList<ChatTurn> Question =
        [new(ChatRole.System, "Du bist Chlämmerli."), new(ChatRole.User, "Wie heisst du?")];

    /// <summary>Antwortet der Reihe nach mit den vorbereiteten Antworten und merkt sich jede Anfrage samt Inhalt.</summary>
    private sealed class FakeServer(params Func<HttpResponseMessage>[] responses) : HttpMessageHandler
    {
        private int next;
        public List<(HttpRequestMessage Request, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request, body));
            var response = responses[Math.Min(next++, responses.Length - 1)]();
            response.RequestMessage = request;
            return response;
        }
    }

    private static Func<HttpResponseMessage> Stream(params string[] events) => () => new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = new StringContent(string.Concat(events.Select(e => $"data: {e}\n\n")) + "data: [DONE]\n\n", Encoding.UTF8, "text/event-stream")
    };

    private static string Delta(string content) => new JsonObject
    {
        ["choices"] = new JsonArray(new JsonObject { ["delta"] = new JsonObject { ["content"] = content } })
    }.ToJsonString();

    private static string Reasoning(string field, string text) => new JsonObject
    {
        ["choices"] = new JsonArray(new JsonObject { ["delta"] = new JsonObject { [field] = text } })
    }.ToJsonString();

    private static Func<HttpResponseMessage> Status(HttpStatusCode status, string body = "") =>
        () => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static async Task<string> Generate(IChatBackend backend)
    {
        var answer = new StringBuilder();
        await foreach (var piece in backend.GenerateAsync(Question, CancellationToken.None))
            answer.Append(piece);
        return answer.ToString();
    }

    [Theory]
    [InlineData("http://localhost:1234/v1", "http://localhost:1234/v1")]
    [InlineData("localhost:11434", "http://localhost:11434/v1")]
    [InlineData("http://localhost:1234/", "http://localhost:1234/v1")]
    [InlineData(" http://localhost:1234/v1/ ", "http://localhost:1234/v1")]
    [InlineData("http://localhost:1234/v1/chat/completions", "http://localhost:1234/v1")]
    [InlineData("http://ai.intern:8080/api/v1/models", "http://ai.intern:8080/api/v1")]
    [InlineData("https://strata.example.ch/openai/v1", "https://strata.example.ch/openai/v1")]
    public void Url_TakesWhatPeopleCopy(string input, string expected)
    {
        Assert.True(AiServer.TryParseUrl(input, out var url));
        Assert.Equal(expected, url.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ftp://localhost/v1")]
    [InlineData("http://localhost:1234/v1?key=1")]
    [InlineData("http://")]
    [InlineData("http://anna:geheim@ai.intern/v1")]
    [InlineData("anna:geheim@ai.intern")]
    [InlineData("https://token@ai.intern/v1")]
    public void Url_RejectsNonsense(string input) => Assert.False(AiServer.TryParseUrl(input, out _));

    [Theory]
    [InlineData("http://anna:geheim@ai.intern:8080/v1", "http://ai.intern:8080/v1")]
    [InlineData("anna:geheim@ai.intern", "ai.intern")]
    [InlineData("https://token@ai.intern", "https://ai.intern")]
    [InlineData("http://anna:p@ss@ai.intern/v1", "http://ai.intern/v1")]
    [InlineData("http://anna:ge/heim@ai.intern/v1", "http://ai.intern/v1")]
    [InlineData("http://ai.intern/@team/v1", "http://ai.intern/@team/v1")]
    [InlineData("localhost:1234", "localhost:1234")]
    [InlineData("@", "")]
    [InlineData("http://", "http://")]
    [InlineData("/", "/")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void Url_WithoutCredentials(string? input, string? expected) =>
        Assert.Equal(expected, AiServer.WithoutCredentials(input));

    [Theory]
    [InlineData("http://ai.intern/v1", true)]
    [InlineData("http://192.168.1.20:1234/v1", true)]
    [InlineData("https://ai.intern/v1", false)]
    [InlineData("http://localhost:1234/v1", false)]
    [InlineData("http://127.0.0.1:1234/v1", false)]
    [InlineData("http://[::1]:1234/v1", false)]
    public void Url_IsExposed(string url, bool expected) => Assert.Equal(expected, AiServer.IsExposed(new Uri(url)));

    [Fact]
    public void Server_NeedsAddressAndModel()
    {
        Assert.Null(AiServer.Create("localhost:1234", " ", null));
        Assert.Null(AiServer.Create("", "qwen", null));
        var server = AiServer.Create("localhost:1234", " qwen ", " ");
        Assert.Equal(new AiServer(new Uri("http://localhost:1234/v1"), "qwen", null), server);
        Assert.Equal("localhost:1234", server!.Host);
        Assert.True(server.IsLocal);
        Assert.False(AiServer.Create("https://ai.example.ch", "qwen", null)!.IsLocal);
        Assert.Equal("ai.example.ch", AiServer.Create("https://ai.example.ch", "qwen", null)!.Host);
    }

    [Fact]
    public async Task Ask_StreamsTheAnswerFromTheServer()
    {
        var fake = new FakeServer(Stream(Delta("Ich bin "), Delta("Chlämmerli."), """{"choices":[{"delta":{},"finish_reason":"stop"}]}"""));
        var backend = new ServerBackend(Server, new HttpClient(fake));

        Assert.Equal("Ich bin Chlämmerli.", await Generate(backend));

        var (request, body) = Assert.Single(fake.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("http://localhost:1234/v1/chat/completions", request.RequestUri!.ToString());
        Assert.Equal("Bearer geheim", request.Headers.Authorization?.ToString());
        var json = JsonNode.Parse(body)!;
        Assert.Equal("qwen3-4b", (string?)json["model"]);
        Assert.True((bool)json["stream"]!);
        Assert.Equal(ServerBackend.MaxTokens, (int)json["max_tokens"]!);
        Assert.False((bool)json["chat_template_kwargs"]!["enable_thinking"]!);
        var messages = json["messages"]!.AsArray();
        Assert.Equal(["system", "user"], messages.Select(m => (string?)m!["role"]));
        Assert.Equal("Wie heisst du?", (string?)messages[1]!["content"]);
    }

    [Fact]
    public async Task Ask_WithoutKey_SendsNoAuthorization()
    {
        var fake = new FakeServer(Stream(Delta("ok")));
        await Generate(new ServerBackend(Server with { ApiKey = null }, new HttpClient(fake)));
        Assert.Null(fake.Requests[0].Request.Headers.Authorization);
    }

    [Fact]
    public async Task Ask_HidesWhatTheModelThinks()
    {
        var fake = new FakeServer(Stream(
            Reasoning("reasoning_content", "LM Studio denkt …"),
            Reasoning("reasoning", "ollama denkt …"),
            Delta("<thi"), Delta("nk>Hmm, wer bin ich?</th"), Delta("ink>\n\nIch bin "), Delta("Chlämmerli.")));
        Assert.Equal("Ich bin Chlämmerli.", await Generate(new ServerBackend(Server, new HttpClient(fake))));
    }

    [Theory]
    [InlineData(new[] { "Ein <b>fetter</b> Tipp" }, "Ein <b>fetter</b> Tipp")]
    [InlineData(new[] { "a <", "thinking b" }, "a <thinking b")]
    [InlineData(new[] { "<think>", "nur gedacht" }, "")]
    [InlineData(new[] { "vorher ", "<think>x</think>", "nachher" }, "vorher nachher")]
    public void ThinkFilter_KeepsOrdinaryText(string[] pieces, string expected)
    {
        var filter = new ThinkFilter();
        var text = string.Concat(pieces.Select(filter.Push)) + filter.Flush();
        Assert.Equal(expected, text);
    }

    [Fact]
    public async Task Ask_RetriesWithoutThinkingSwitch_WhenTheServerRefusesIt()
    {
        var fake = new FakeServer(
            Status(HttpStatusCode.BadRequest, """{"error":{"message":"Unrecognized request argument supplied: chat_template_kwargs"}}"""),
            Stream(Delta("Gut.")));
        var backend = new ServerBackend(Server, new HttpClient(fake));

        Assert.Equal("Gut.", await Generate(backend));
        Assert.Equal(2, fake.Requests.Count);
        Assert.Contains("chat_template_kwargs", fake.Requests[0].Body);
        Assert.DoesNotContain("chat_template_kwargs", fake.Requests[1].Body);

        // Das merkt es sich fürs nächste Mal.
        Assert.Equal("Gut.", await Generate(backend));
        Assert.Equal(3, fake.Requests.Count);
        Assert.DoesNotContain("chat_template_kwargs", fake.Requests[2].Body);
    }

    [Fact]
    public async Task Ask_AcceptsAServerThatDoesNotStream()
    {
        var fake = new FakeServer(Status(HttpStatusCode.OK, """{"choices":[{"message":{"role":"assistant","content":"<think>…</think>Ganz."}}]}"""));
        Assert.Equal("Ganz.", await Generate(new ServerBackend(Server, new HttpClient(fake))));
    }

    [Fact]
    public async Task Ask_StopsAtTheLengthOfABubble()
    {
        var fake = new FakeServer(Stream(Enumerable.Repeat(Delta(new string('a', 100)), 20).ToArray()));
        Assert.Equal(ServerBackend.MaxAnswerChars, (await Generate(new ServerBackend(Server, new HttpClient(fake)))).Length);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "API-Schlüssel")]
    [InlineData(HttpStatusCode.Forbidden, "API-Schlüssel")]
    [InlineData(HttpStatusCode.NotFound, "«qwen3-4b»")]
    [InlineData(HttpStatusCode.InternalServerError, "Modell ist abgestürzt")]
    public async Task Ask_ExplainsServerErrors(HttpStatusCode status, string expected)
    {
        var fake = new FakeServer(Status(status, """{"error":{"message":"Modell ist abgestürzt"}}"""));
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() => Generate(new ServerBackend(Server, new HttpClient(fake))));
        Assert.Contains(expected, error.Message);
        Assert.Contains("localhost:1234", error.Message);
        Assert.Single(fake.Requests); // Nur 400 bekommt einen zweiten Versuch.
    }

    [Fact]
    public async Task Ask_ExplainsAnErrorInTheMiddleOfTheStream()
    {
        var fake = new FakeServer(Stream(Delta("Ich "), """{"error":{"message":"Kontext voll"}}"""));
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() => Generate(new ServerBackend(Server, new HttpClient(fake))));
        Assert.Contains("Kontext voll", error.Message);
    }

    [Fact]
    public async Task Ask_ExplainsAServerThatIsNotRunning()
    {
        var server = Server with { BaseUrl = new Uri($"http://127.0.0.1:{FreePort()}/v1") };
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() => Generate(new ServerBackend(server)));
        Assert.Contains("erreiche den Server", error.Message);
    }

    [Fact]
    public async Task Ask_ExplainsAServerThatTakesTooLong()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var server = Server with { BaseUrl = new Uri($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/v1") };
        // Nimmt die Verbindung an, antwortet aber nie.
        var backend = new ServerBackend(server, ServerBackend.CreateClient(TimeSpan.FromMilliseconds(300)));
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() => Generate(backend));
        Assert.Contains("antwortet nicht", error.Message);
    }

    /// <summary>Über ein echtes Socket, mit Stücken, die nacheinander ankommen: so wie LM Studio oder ollama streamen.</summary>
    [Fact]
    public async Task Ask_ReadsARealStreamPieceByPiece()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var secondPiece = new TaskCompletionSource();
        var serving = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            await using var stream = client.GetStream();
            var reader = new StreamReader(stream, Encoding.ASCII);
            var length = 0;
            while (await reader.ReadLineAsync() is { Length: > 0 } header)
                if (header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    length = int.Parse(header[15..].Trim());
            var body = new char[length];
            for (var read = 0; read < length;)
                read += await reader.ReadAsync(body.AsMemory(read));

            async Task Chunk(string text)
            {
                var bytes = Encoding.UTF8.GetBytes(text);
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"{bytes.Length:X}\r\n"));
                await stream.WriteAsync(bytes);
                await stream.WriteAsync("\r\n"u8.ToArray());
                await stream.FlushAsync();
            }

            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n"));
            await Chunk($"data: {Delta("Grüezi ")}\n\n");
            await secondPiece.Task.WaitAsync(TimeSpan.FromSeconds(10)); // Erst weiter, wenn Chlämmerli das erste Stück hat.
            await Chunk($"data: {Delta("mitenand!")}\n\ndata: [DONE]\n\n");
            await stream.WriteAsync("0\r\n\r\n"u8.ToArray());
            return new string(body);
        });

        var backend = new ServerBackend(Server with { BaseUrl = new Uri($"http://127.0.0.1:{port}/v1"), ApiKey = null });
        var pieces = new List<string>();
        await foreach (var piece in backend.GenerateAsync(Question, CancellationToken.None))
        {
            pieces.Add(piece);
            secondPiece.TrySetResult();
        }
        Assert.Equal(["Grüezi ", "mitenand!"], pieces);
        Assert.Equal("qwen3-4b", (string?)JsonNode.Parse(await serving)!["model"]);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    [Fact]
    public async Task Models_ListsWhatTheServerOffers()
    {
        var fake = new FakeServer(Status(HttpStatusCode.OK,
            """{"object":"list","data":[{"id":"qwen3-4b","object":"model"},{"id":"Bonsai-4B","object":"model"},{"object":"model"}]}"""));
        var models = await ServerBackend.ListModelsAsync(Server, new HttpClient(fake), CancellationToken.None);
        Assert.Equal(["Bonsai-4B", "qwen3-4b"], models);
        Assert.Equal("http://localhost:1234/v1/models", fake.Requests[0].Request.RequestUri!.ToString());
        Assert.Equal(HttpMethod.Get, fake.Requests[0].Request.Method);
        Assert.Equal("Bearer geheim", fake.Requests[0].Request.Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task Models_NoticesAWrongAddress()
    {
        var fake = new FakeServer(Status(HttpStatusCode.OK, "<html>Router-Login</html>"));
        var error = await Assert.ThrowsAsync<AiUnavailableException>(
            () => ServerBackend.ListModelsAsync(Server, new HttpClient(fake), CancellationToken.None));
        Assert.Contains("Stimmt die Adresse?", error.Message);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[{\"id\":\"qwen3-4b\"}]")]
    [InlineData("42")]
    [InlineData("\"ok\"")]
    [InlineData("null")]
    [InlineData("{\"data\":{}}")]
    [InlineData("{\"data\":[],\"data\":[]}")]
    public async Task Models_ExplainsAnUnexpectedAnswer(string body)
    {
        var fake = new FakeServer(Status(HttpStatusCode.OK, body));
        var error = await Assert.ThrowsAsync<AiUnavailableException>(
            () => ServerBackend.ListModelsAsync(Server, new HttpClient(fake), CancellationToken.None));
        Assert.Contains("Stimmt die Adresse?", error.Message);
    }

    [Fact]
    public async Task Models_SkipsEntriesWithoutAnId()
    {
        var fake = new FakeServer(Status(HttpStatusCode.OK, """{"data":[1,"x",null,[],{"id":7},{"id":"\ud800"},{"id":"qwen3-4b"}]}"""));
        Assert.Equal(["qwen3-4b"], await ServerBackend.ListModelsAsync(Server, new HttpClient(fake), CancellationToken.None));
    }

    [Theory]
    [InlineData("[]", "[]")]
    [InlineData("{\"error\":\"kaputt\"}", "kaputt")]
    [InlineData("{\"error\":[1]}", "[1]")]
    public async Task Models_ExplainsAnErrorInAnyShape(string body, string detail)
    {
        var fake = new FakeServer(Status(HttpStatusCode.InternalServerError, body));
        var error = await Assert.ThrowsAsync<AiUnavailableException>(
            () => ServerBackend.ListModelsAsync(Server, new HttpClient(fake), CancellationToken.None));
        Assert.Contains($"(500): {detail}", error.Message);
    }

    /// <summary>Die Verbindung bricht ab, nachdem die Kopfzeilen da sind.</summary>
    private sealed class BrokenContent : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new IOException("abgebrochen");

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    [Fact]
    public async Task Models_ExplainsABrokenConnection()
    {
        var fake = new FakeServer(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new BrokenContent() });
        await Assert.ThrowsAsync<AiUnavailableException>(
            () => ServerBackend.ListModelsAsync(Server, new HttpClient(fake), CancellationToken.None));
    }

    [Fact]
    public async Task Answer_SkipsEventsWithoutText()
    {
        var fake = new FakeServer(Stream("[]", "7", """{"choices":[],"usage":{}}""", """{"choices":[1]}""", Delta("Hallo")));
        Assert.Equal("Hallo", await Generate(new ServerBackend(Server, new HttpClient(fake))));
    }

    // ── Chlämmerli mit Server ──

    private sealed class FakeBackend(AiServer server) : IChatBackend
    {
        public AiServer Server => server;
        public List<IReadOnlyList<ChatTurn>> Calls { get; } = [];
        public bool Disposed { get; private set; }

        public async IAsyncEnumerable<string> GenerateAsync(IReadOnlyList<ChatTurn> conversation,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
        {
            Calls.Add(conversation.ToList());
            await Task.Yield();
            yield return "Antwort von " + server.Model;
        }

        public void Dispose() => Disposed = true;
    }

    private static async Task<string> Ask(AiAssistant ai, string question, List<string>? status = null)
    {
        var answer = new StringBuilder();
        await foreach (var piece in ai.AskAsync(question, s => status?.Add(s), CancellationToken.None))
            answer.Append(piece);
        return answer.ToString();
    }

    [Fact]
    public async Task Assistant_AsksTheServerWithoutALocalModel()
    {
        var directory = Path.Combine(Path.GetTempPath(), "chlaemmerli-server-" + Guid.NewGuid().ToString("N"));
        var server = Server;
        var backends = new List<FakeBackend>();
        var ai = new AiAssistant(new ModelStore(directory), () => null,
            (_, _) => throw new InvalidOperationException("Das eingebaute Modell darf nicht laden."),
            () => server, s =>
            {
                backends.Add(new FakeBackend(s));
                return backends[^1];
            });
        var status = new List<string>();

        Assert.False(ai.HasLocalModel);
        Assert.Equal("Antwort von qwen3-4b", await Ask(ai, "Eins?", status));
        Assert.Equal("Antwort von qwen3-4b", await Ask(ai, "Zwei?", status));
        Assert.Empty(status); // Kein «ich wache auf»: Es lädt nichts.
        Assert.Single(backends);
        Assert.Equal(["system", "user", "assistant", "user"], backends[0].Calls[1].Select(t => t.Role.ToString().ToLowerInvariant()));

        // Anderes Modell in den Einstellungen: neues Gespräch mit dem neuen Modell.
        server = Server with { Model = "Bonsai-4B" };
        Assert.Equal("Antwort von Bonsai-4B", await Ask(ai, "Drei?"));
        Assert.True(backends[0].Disposed);
        Assert.Equal(2, backends[1].Calls[0].Count);
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public async Task Assistant_SwitchesBackToTheBuiltInModel()
    {
        AiServer? server = Server;
        var local = new FakeBackend(Server with { Model = "eingebaut" });
        var directory = Path.Combine(Path.GetTempPath(), "chlaemmerli-server-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllBytes(Path.Combine(directory, "mini.gguf"), new byte[1000]);
            var ai = new AiAssistant(new ModelStore(directory), () => null, (_, _) => Task.FromResult<IChatBackend>(local),
                () => server, s => new FakeBackend(s));
            Assert.Equal("Antwort von qwen3-4b", await Ask(ai, "Server?"));
            server = null;
            Assert.Equal("Antwort von eingebaut", await Ask(ai, "Lokal?"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    // ── Einstellungen ──

    [Fact]
    public void Settings_RememberTheServer()
    {
        var path = Path.Combine(Path.GetTempPath(), $"chlaemmerli-server-{Guid.NewGuid():N}.json");
        try
        {
            var store = new SettingsStore(path);
            store.Save(new AppSettings
            {
                AiUseServer = true, AiServerUrl = " http://localhost:11434/v1 ", AiServerModel = "qwen3:4b", AiServerKey = "  "
            });
            var loaded = store.Load();
            Assert.True(loaded.AiUseServer);
            Assert.Equal("http://localhost:11434/v1", loaded.AiServerUrl);
            Assert.Null(loaded.AiServerKey);
            Assert.Equal(new AiServer(new Uri("http://localhost:11434/v1"), "qwen3:4b", null), loaded.AiServer);
            Assert.DoesNotContain("\"AiServer\"", File.ReadAllText(path));

            // Ohne Server, oder ohne Modell: kein Server.
            Assert.Null((loaded with { AiUseServer = false }).AiServer);
            Assert.Null((loaded with { AiServerModel = null }).AiServer);
            Assert.False(new AppSettings().AiUseServer);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public void SettingsWindow_ChoosesTheServer()
    {
        var fake = new FakeServer(Status(HttpStatusCode.OK, """{"data":[{"id":"qwen3-4b"},{"id":"Bonsai-4B"}]}"""));
        var window = new SettingsWindow(new AppSettings()) { ServerClient = new HttpClient(fake) };
        window.Show();
        var serverPanel = window.FindControl<Grid>("ServerPanel")!;
        Assert.True(window.FindControl<RadioButton>("AiBuiltInRadio")!.IsChecked);
        Assert.False(serverPanel.IsVisible);
        Assert.True(window.FindControl<TextBlock>("BuiltInHint")!.IsVisible);

        window.FindControl<RadioButton>("AiServerRadio")!.IsChecked = true;
        Assert.True(serverPanel.IsVisible);
        Assert.False(window.FindControl<TextBlock>("BuiltInHint")!.IsVisible);

        // Ohne Adresse lässt es sich nicht speichern.
        Click(window, "SaveButton");
        Assert.Null(window.Result);
        Assert.True(window.FindControl<TextBlock>("ErrorText")!.IsVisible);

        window.FindControl<TextBox>("ServerUrlBox")!.Text = "localhost:1234";
        Click(window, "TestServerButton");
        WaitFor(() => window.FindControl<Button>("TestServerButton")!.IsEnabled);
        Assert.Equal("http://localhost:1234/v1/models", fake.Requests[0].Request.RequestUri!.ToString());
        Assert.Equal("http://localhost:1234/v1", window.FindControl<TextBox>("ServerUrlBox")!.Text);
        var model = window.FindControl<ComboBox>("ServerModelBox")!;
        Assert.Equal("Bonsai-4B", model.Text);
        Assert.Equal(["Bonsai-4B", "qwen3-4b"], model.ItemsSource!.Cast<string>());
        Assert.Equal("Verbunden, 2 Modelle. Die Liste steht beim Modell.", window.FindControl<TextBlock>("ServerStatus")!.Text);
        Capture(window, "settings-server");

        Click(window, "SaveButton");
        var result = Assert.IsType<AppSettings>(window.Result);
        Assert.True(result.AiUseServer);
        Assert.Equal(new AiServer(new Uri("http://localhost:1234/v1"), "Bonsai-4B", null), result.AiServer);
    }

    [AvaloniaFact]
    public void SettingsWindow_ShowsWhyTheServerIsNotReachable()
    {
        var window = new SettingsWindow(new AppSettings
        {
            AiUseServer = true, AiServerUrl = $"http://127.0.0.1:{FreePort()}/v1", AiServerModel = "qwen3-4b"
        });
        window.Show();
        Assert.True(window.FindControl<Grid>("ServerPanel")!.IsVisible);
        Assert.Equal("qwen3-4b", window.FindControl<ComboBox>("ServerModelBox")!.Text);
        Click(window, "TestServerButton");
        WaitFor(() => window.FindControl<Button>("TestServerButton")!.IsEnabled);
        Assert.Contains("erreiche den Server", window.FindControl<TextBlock>("ServerStatus")!.Text);
        Capture(window, "settings-server-error");
        window.Close();
    }

    [AvaloniaFact]
    public void SettingsWindow_SurvivesAnUnexpectedAnswer()
    {
        var window = new SettingsWindow(new AppSettings { AiUseServer = true, AiServerUrl = "http://localhost:1234/v1", AiServerModel = "qwen3-4b" })
        {
            ServerClient = new HttpClient(new FakeServer(Status(HttpStatusCode.OK, "[]")))
        };
        window.Show();
        Click(window, "TestServerButton");
        WaitFor(() => window.FindControl<Button>("TestServerButton")!.IsEnabled);
        Assert.Contains("Stimmt die Adresse?", window.FindControl<TextBlock>("ServerStatus")!.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void SettingsWindow_WarnsAboutUnencryptedServers()
    {
        var window = new SettingsWindow(new AppSettings { AiEnabled = true, AiUseServer = true, AiServerUrl = "http://localhost:1234/v1" });
        window.Show();
        var warning = window.FindControl<TextBlock>("ServerWarning")!;
        var url = window.FindControl<TextBox>("ServerUrlBox")!;
        Assert.False(warning.IsVisible);

        url.Text = "ai.intern:1234";
        Dispatcher.UIThread.RunJobs();
        Assert.True(warning.IsVisible);
        Assert.DoesNotContain("API-Schlüssel", warning.Text);

        window.FindControl<TextBox>("ServerKeyBox")!.Text = "geheim";
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("API-Schlüssel", warning.Text);
        Capture(window, "settings-server-warning");

        url.Text = "https://ai.intern/v1";
        Dispatcher.UIThread.RunJobs();
        Assert.False(warning.IsVisible);
        window.Close();
    }

    [AvaloniaFact]
    public void SettingsWindow_RejectsCredentialsInTheAddress()
    {
        var fake = new FakeServer(Status(HttpStatusCode.OK, """{"data":[]}"""));
        var window = new SettingsWindow(new AppSettings { AiEnabled = true, AiUseServer = true, AiServerModel = "qwen3-4b" })
        {
            ServerClient = new HttpClient(fake)
        };
        window.Show();
        window.FindControl<TextBox>("ServerUrlBox")!.Text = "http://anna:geheim@ai.intern/v1";
        Click(window, "TestServerButton");
        Assert.Contains("eigenes Feld", window.FindControl<TextBlock>("ServerStatus")!.Text);
        Assert.Empty(fake.Requests);
        Click(window, "SaveButton");
        Assert.Null(window.Result);
        Assert.Contains("eigenes Feld", window.FindControl<TextBlock>("ErrorText")!.Text);

        // Mit dem eingebauten Modell prüft das Fenster die Adresse nicht, speichert die Zugangsdaten aber trotzdem nicht.
        window.FindControl<RadioButton>("AiBuiltInRadio")!.IsChecked = true;
        Click(window, "SaveButton");
        Assert.Equal("http://ai.intern/v1", window.Result!.AiServerUrl);
    }

    private static void Click(Window window, string name) =>
        window.FindControl<Button>(name)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static void WaitFor(Func<bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(10);
        do
        {
            Dispatcher.UIThread.RunJobs();
            if (done())
                return;
            Thread.Sleep(10);
        } while (DateTime.UtcNow < until);
        throw new TimeoutException();
    }

    /// <summary>Bild vom unteren Teil, wo «Chlämmerli AI» steht.</summary>
    private static void Capture(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();
        Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<ScrollViewer>().First().ScrollToEnd();
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Kein Frame gerendert.");
        var directory = Path.Combine(AppContext.BaseDirectory, "screenshots");
        Directory.CreateDirectory(directory);
        frame.Save(Path.Combine(directory, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }
}
