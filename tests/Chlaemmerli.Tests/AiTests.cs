using System.Diagnostics;
using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Chlaemmerli.Ai;

namespace Chlaemmerli.Tests;

public sealed class AiTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "chlaemmerli-ai-tests-" + Guid.NewGuid().ToString("N"));
    private string Team => Path.Combine(directory, "team");
    private string Local => Path.Combine(directory, "local");

    public AiTests() => Directory.CreateDirectory(directory);

    public void Dispose() => Directory.Delete(directory, recursive: true);

    private sealed class FakeBackend(params string[] pieces) : IChatBackend
    {
        public List<IReadOnlyList<ChatTurn>> Calls { get; } = [];
        public bool Disposed { get; private set; }

        public async IAsyncEnumerable<string> GenerateAsync(IReadOnlyList<ChatTurn> conversation,
            [EnumeratorCancellation] CancellationToken cancellation)
        {
            Calls.Add(conversation.ToList());
            foreach (var piece in pieces)
            {
                await Task.Yield();
                cancellation.ThrowIfCancellationRequested();
                yield return piece;
            }
        }

        public void Dispose() => Disposed = true;
    }

    private void PutSharedModel(string name = "mini.gguf", int size = 3_000_000)
    {
        Directory.CreateDirectory(Path.Combine(Team, "ai"));
        File.WriteAllBytes(Path.Combine(Team, "ai", name), new byte[size]);
    }

    private static async Task<string> Collect(AiAssistant ai, string question, List<string>? status = null)
    {
        var parts = new List<string>();
        await foreach (var piece in ai.AskAsync(question, s => status?.Add(s), CancellationToken.None))
            parts.Add(piece);
        return string.Concat(parts);
    }

    [Fact]
    public async Task Ask_NeverCopiesTheModelWithoutConsent()
    {
        PutSharedModel();
        var ai = new AiAssistant(new ModelStore(Local), () => Team, (_, _) => throw new InvalidOperationException("darf nicht laden"));
        Assert.False(ai.HasLocalModel);
        Assert.Equal("mini.gguf", ai.PendingCopy()?.Name);

        var error = await Assert.ThrowsAsync<AiUnavailableException>(() => Collect(ai, "Hallo?"));
        Assert.Contains("holen", error.Message);
        Assert.False(Directory.Exists(Local) && Directory.EnumerateFiles(Local).Any());
    }

    [Fact]
    public async Task CopyAsync_ThenAsk_StreamsTheAnswer()
    {
        PutSharedModel();
        var fake = new FakeBackend("Mach ", "kleine ", "Commits. Grüße!");
        string? loadedPath = null;
        var ai = new AiAssistant(new ModelStore(Local), () => Team, (path, _) =>
        {
            loadedPath = path;
            return Task.FromResult<IChatBackend>(fake);
        });

        var progress = new List<double>();
        await ai.CopyAsync(ai.PendingCopy()!, new SyncProgress(progress.Add), CancellationToken.None);
        Assert.Equal(1.0, progress[^1]);
        Assert.Null(ai.PendingCopy());
        Assert.True(ai.HasLocalModel);

        var status = new List<string>();
        var answer = await Collect(ai, "Wie committe ich richtig?", status);

        Assert.Equal("Mach kleine Commits. Grüsse!", answer);
        Assert.Equal(Path.Combine(Local, "mini.gguf"), loadedPath);
        Assert.Equal(ChatRole.System, fake.Calls[0][0].Role);
        Assert.Equal("Wie committe ich richtig?", fake.Calls[0][^1].Text);

        // Zweite Frage: kein Laden mehr, aber das Gespräch geht weiter.
        status.Clear();
        await Collect(ai, "Und warum?", status);
        Assert.Empty(status);
        Assert.Equal(4, fake.Calls[1].Count); // System, Frage, Antwort, neue Frage
        Assert.Equal("Mach kleine Commits. Grüsse!", fake.Calls[1][2].Text);
    }

    [Fact]
    public async Task Ask_KeepsOnlyTheLastExchanges()
    {
        var fake = new FakeBackend("ok");
        Directory.CreateDirectory(Local);
        File.WriteAllBytes(Path.Combine(Local, "lokal.gguf"), [1]);
        var ai = new AiAssistant(new ModelStore(Local), () => null, (_, _) => Task.FromResult<IChatBackend>(fake));
        for (var i = 0; i < 6; i++)
            await Collect(ai, "Frage " + i);
        var last = fake.Calls[^1];
        Assert.Equal(1 + AiAssistant.MaxExchanges * 2 - 1, last.Count);
        Assert.Equal("Frage 5", last[^1].Text);
        Assert.Equal("Frage 3", last[1].Text);
    }

    [Fact]
    public async Task Ask_WithoutModel_OffersToFetchOne()
    {
        var ai = new AiAssistant(new ModelStore(Local), () => null, (_, _) => throw new InvalidOperationException("darf nicht laden"));
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() => Collect(ai, "Hallo?"));
        Assert.Contains("«Frag Chlämmerli» noch einmal", error.Message);
    }

    [Fact]
    public async Task Ask_Cancelled_ForgetsTheQuestion()
    {
        Directory.CreateDirectory(Local);
        File.WriteAllBytes(Path.Combine(Local, "lokal.gguf"), [1]);
        var fake = new FakeBackend("a", "b", "c");
        var ai = new AiAssistant(new ModelStore(Local), () => null, (_, _) => Task.FromResult<IChatBackend>(fake));
        using var cancel = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in ai.AskAsync("Erste", _ => { }, cancel.Token))
                await cancel.CancelAsync();
        });
        await Collect(ai, "Zweite");
        Assert.DoesNotContain(fake.Calls[^1], t => t.Text == "Erste");
    }

    [Fact]
    public async Task UnloadIfIdle_FreesTheModelAfterTenMinutes()
    {
        Directory.CreateDirectory(Local);
        File.WriteAllBytes(Path.Combine(Local, "lokal.gguf"), [1]);
        var fake = new FakeBackend("ok");
        var ai = new AiAssistant(new ModelStore(Local), () => null, (_, _) => Task.FromResult<IChatBackend>(fake));
        await Collect(ai, "Hallo");
        Assert.False(ai.UnloadIfIdle(DateTime.UtcNow.AddMinutes(5)));
        Assert.True(ai.UnloadIfIdle(DateTime.UtcNow.Add(AiAssistant.IdleUnload).AddSeconds(1)));
        Assert.True(fake.Disposed);
        Assert.False(ai.IsLoaded);
    }

    [Fact]
    public async Task ModelStore_ReplacesOldLocalModelWithNewSharedOne()
    {
        Directory.CreateDirectory(Local);
        File.WriteAllBytes(Path.Combine(Local, "alt.gguf"), [1, 2, 3]);
        PutSharedModel("neu.gguf", 1000);
        var store = new ModelStore(Local);
        var shared = store.PendingCopy(Team);
        Assert.NotNull(shared);
        var path = await store.CopyAsync(shared, null, CancellationToken.None);
        Assert.Equal(Path.Combine(Local, "neu.gguf"), path);
        Assert.False(File.Exists(Path.Combine(Local, "alt.gguf")));
        Assert.False(store.NeedsCopy(new FileInfo(Path.Combine(Team, "ai", "neu.gguf"))));
        Assert.Empty(Directory.GetFiles(Local, "*.part"));
    }

    [Fact]
    public async Task CopyAsync_Cancelled_LeavesNoPartialFile()
    {
        PutSharedModel(size: 20_000_000);
        var store = new ModelStore(Local);
        using var cancel = new CancellationTokenSource();
        var progress = new SyncProgress(_ => cancel.Cancel());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.CopyAsync(store.PendingCopy(Team)!, progress, cancel.Token));
        Assert.Empty(Directory.GetFiles(Local));
    }

    [Theory]
    [InlineData("qwen2.5-1.5b-instruct-q4_k_m.gguf")]
    [InlineData("Qwen2.5-1.5B-Instruct-Q4_K_M.gguf")]
    public async Task CopyAsync_StandardModelWithOtherContent_KeepsNothing(string name)
    {
        Directory.CreateDirectory(Local);
        File.WriteAllBytes(Path.Combine(Local, "alt.gguf"), [1, 2, 3]);
        PutSharedModel(name, 1000);
        var store = new ModelStore(Local);
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() =>
            store.CopyAsync(store.PendingCopy(Team)!, null, CancellationToken.None));
        Assert.Contains("Prüfsumme", error.Message);
        Assert.Equal(["alt.gguf"], Directory.GetFiles(Local).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CopyOffer_SaysWhenTheModelIsUnverified(bool hasLocal)
    {
        PutSharedModel("eigenes.gguf", 1000);
        PutSharedModel(ModelDownload.FileName, 1000);
        ModelSource Shared(string name) => ModelSource.FromFile(new FileInfo(Path.Combine(Team, "ai", name)));
        Assert.Contains("nicht prüfen", App.CopyOffer(Shared("eigenes.gguf"), hasLocal));
        Assert.DoesNotContain("nicht prüfen", App.CopyOffer(Shared(ModelDownload.FileName), hasLocal));
        Assert.DoesNotContain("nicht prüfen", App.CopyOffer(ModelDownload.Source(), hasLocal));
    }

    // ── Herunterladen ──

    private sealed class StubHandler(HttpStatusCode status, byte[] body) : HttpMessageHandler
    {
        public List<Uri?> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            Requests.Add(request.RequestUri);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body) });
        }
    }

    private static byte[] Payload(int size) => Enumerable.Range(0, size).Select(i => (byte)(i * 7)).ToArray();

    private static ModelSource Download(StubHandler handler, byte[] payload, string? sha256 = null, long? length = null) =>
        ModelDownload.Source(new HttpClient(handler), "https://example.invalid/modell.gguf", length ?? payload.Length,
            sha256 ?? Convert.ToHexStringLower(SHA256.HashData(payload)), "modell.gguf");

    [Fact]
    public async Task Download_ChecksTheFileAndThenAnswers()
    {
        var payload = Payload(3_000_000);
        var handler = new StubHandler(HttpStatusCode.OK, payload);
        var fake = new FakeBackend("Hallo");
        var ai = new AiAssistant(new ModelStore(Local), () => null, (_, _) => Task.FromResult<IChatBackend>(fake));
        Assert.False(ai.HasLocalModel);
        var progress = new List<double>();

        await ai.InstallAsync(Download(handler, payload), new SyncProgress(progress.Add), CancellationToken.None);

        Assert.Equal(new Uri("https://example.invalid/modell.gguf"), Assert.Single(handler.Requests));
        Assert.Equal(payload, File.ReadAllBytes(Path.Combine(Local, "modell.gguf")));
        Assert.Equal(1, progress[^1]);
        Assert.Equal("Hallo", await Collect(ai, "Bist du da?"));
    }

    [Fact]
    public async Task Download_WithWrongChecksum_KeepsNothing()
    {
        Directory.CreateDirectory(Local);
        File.WriteAllBytes(Path.Combine(Local, "alt.gguf"), [1, 2, 3]);
        var payload = Payload(100_000);
        var store = new ModelStore(Local);
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() =>
            store.InstallAsync(Download(new StubHandler(HttpStatusCode.OK, payload), payload, sha256: new string('0', 64)), null, CancellationToken.None));
        Assert.Contains("Prüfsumme", error.Message);
        Assert.Equal(["alt.gguf"], Directory.GetFiles(Local).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Download_Incomplete_KeepsNothing()
    {
        var payload = Payload(100_000);
        var store = new ModelStore(Local);
        var error = await Assert.ThrowsAsync<AiUnavailableException>(() =>
            store.InstallAsync(Download(new StubHandler(HttpStatusCode.OK, payload), payload, length: 200_000), null, CancellationToken.None));
        Assert.Contains("halb angekommen", error.Message);
        Assert.Empty(Directory.GetFiles(Local));
    }

    [Fact]
    public async Task Download_ServerError_Explains()
    {
        var store = new ModelStore(Local);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            store.InstallAsync(Download(new StubHandler(HttpStatusCode.NotFound, []), [1]), null, CancellationToken.None));
        Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);
        Assert.Contains("404", error.Message);
        Assert.Empty(Directory.GetFiles(Local));
    }

    [Fact]
    public void Download_DefaultIsTheModelFromTheShare()
    {
        var source = ModelDownload.Source();
        Assert.True(source.IsDownload);
        Assert.Equal("qwen2.5-1.5b-instruct-q4_k_m.gguf", source.FileName);
        Assert.StartsWith("https://huggingface.co/", source.Origin);
        Assert.EndsWith("/" + source.FileName, source.Origin);
        Assert.Equal(1_117_320_736, source.Length);
        Assert.Matches("^[0-9a-f]{64}$", source.Sha256);
    }

    [Theory]
    [InlineData(500L * 1024 * 1024, "500 MB")]
    [InlineData(1_117_320_736L, "1.0 GB")]
    [InlineData(1_500_000_000L, "1.4 GB")]
    public void FormatSize_IsReadable(long bytes, string expected) => Assert.Equal(expected, ModelStore.FormatSize(bytes));

    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    [Theory]
    [InlineData(new[] { "Hallo", "<|im_end|>" }, "Hallo")]
    [InlineData(new[] { "Hallo <|im", "_end|> danach" }, "Hallo ")]
    [InlineData(new[] { "a < b", " und c" }, "a < b und c")]
    [InlineData(new[] { "Ende <" }, "Ende <")]
    public void MarkerFilter_HidesControlTokens(string[] pieces, string expected)
    {
        var filter = new MarkerFilter(["<|im_end|>", "<|im_start|>"]);
        var text = string.Concat(pieces.Select(filter.Push)) + filter.Flush();
        Assert.Equal(expected, text);
    }

    [Fact]
    public void LlamaRuntime_PicksTheBestAvailableVariant()
    {
        var library = OperatingSystem.IsWindows() ? "llama.dll" : OperatingSystem.IsMacOS() ? "libllama.dylib" : "libllama.so";
        foreach (var level in new[] { "avx", "noavx" })
        {
            Directory.CreateDirectory(Path.Combine(directory, level));
            File.WriteAllText(Path.Combine(directory, level, library), "");
        }
        Assert.Equal(Path.Combine(directory, "avx"), LlamaRuntime.PickVariant(directory, ["avx512", "avx2", "avx", "noavx"]));
        Assert.Equal(Path.Combine(directory, "noavx"), LlamaRuntime.PickVariant(directory, ["noavx"]));
        Assert.Null(LlamaRuntime.PickVariant(directory, ["avx2"]));
        if (!OperatingSystem.IsMacOS())
            Assert.Equal("noavx", LlamaRuntime.SupportedLevels()[^1]);
    }

    [Fact]
    public void LlamaRuntime_OnMacOS_UsesTheFolderItself()
    {
        var library = OperatingSystem.IsWindows() ? "llama.dll" : OperatingSystem.IsMacOS() ? "libllama.dylib" : "libllama.so";
        Directory.CreateDirectory(Path.Combine(directory, "rosetta2"));
        File.WriteAllText(Path.Combine(directory, library), "");
        Assert.Equal(directory, LlamaRuntime.PickVariant(directory, LlamaRuntime.MacLevels(intelWithoutAvx2: false)));
        // Ohne AVX2 die Fassung für Rosetta, solange sie da ist.
        Assert.Equal(directory, LlamaRuntime.PickVariant(directory, LlamaRuntime.MacLevels(intelWithoutAvx2: true)));
        File.WriteAllText(Path.Combine(directory, "rosetta2", library), "");
        Assert.Equal(Path.Combine(directory, "rosetta2"), LlamaRuntime.PickVariant(directory, LlamaRuntime.MacLevels(intelWithoutAvx2: true)));
    }

    [Fact]
    public void LlamaRuntime_ExplainsMissingOpenMpOnLinux()
    {
        Assert.Null(LlamaRuntime.MissingSystemLibrary(_ => false, linux: false));
        Assert.Null(LlamaRuntime.MissingSystemLibrary(_ => true, linux: true));
        var hint = LlamaRuntime.MissingSystemLibrary(name => name != "libgomp.so.1", linux: true);
        Assert.NotNull(hint);
        Assert.Contains("sudo apt install libgomp1", hint);
    }

    [Fact]
    public void App_ContainsTheNativeRuntime()
    {
        using var zip = typeof(LlamaRuntime).Assembly.GetManifestResourceStream("Chlaemmerli.llama-runtime.zip");
        Assert.NotNull(zip);
        Assert.True(zip.Length > 1_000_000);
    }

    [Fact]
    public void LlamaRuntime_FolderChangesWithTheLibraries()
    {
        // LLamaSharp meldet immer Version 0.0.0.0, darum zählt der Inhalt.
        var a = LlamaRuntime.FolderName(new MemoryStream([1, 2, 3]));
        Assert.Equal(a, LlamaRuntime.FolderName(new MemoryStream([1, 2, 3])));
        Assert.NotEqual(a, LlamaRuntime.FolderName(new MemoryStream([1, 2, 4])));
        Assert.Matches("^llama-[0-9a-f]{16}$", a);
    }

    [Fact]
    public void LlamaRuntime_RemovesOlderVersions()
    {
        var keep = Path.Combine(directory, "llama-neu");
        foreach (var name in new[] { "llama-0.0.0", "llama-neu", "llama-alt.tmp-123", "models" })
        {
            Directory.CreateDirectory(Path.Combine(directory, name, "avx2"));
            File.WriteAllText(Path.Combine(directory, name, "avx2", "lib"), "");
        }
        LlamaRuntime.RemoveOtherVersions(directory, keep);
        Assert.Equal(["llama-neu", "models"], Directory.GetDirectories(directory).Select(Path.GetFileName).Order());
    }

    /// <summary>Mit echtem Modell: <c>$env:CLIPPY_TEST_MODEL = 'C:\…\qwen2.5-0.5b-instruct-q4_k_m.gguf'</c>.</summary>
    [Fact]
    public async Task RealModel_AnswersInGerman()
    {
        var model = Environment.GetEnvironmentVariable("CLIPPY_TEST_MODEL");
        Assert.SkipWhen(string.IsNullOrEmpty(model) || !File.Exists(model), "CLIPPY_TEST_MODEL ist nicht gesetzt.");
        Directory.CreateDirectory(Path.Combine(Team, "ai"));
        File.Copy(model!, Path.Combine(Team, "ai", Path.GetFileName(model!)));

        using var ai = new AiAssistant(new ModelStore(Local), () => Team);
        await ai.CopyAsync(ai.PendingCopy()!, null, CancellationToken.None);
        var watch = Stopwatch.StartNew();
        var first = await Collect(ai, "Was ist ein Merge-Konflikt?");
        var firstTime = watch.Elapsed;
        watch.Restart();
        var second = await Collect(ai, "Und wie vermeide ich ihn?");
        var secondTime = watch.Elapsed;
        ai.StartConversation();
        watch.Restart();
        var third = await Collect(ai, "Wie benenne ich in C# eine private Methode?");
        var output = $"{Path.GetFileName(model)}\n[{firstTime.TotalSeconds:0.0} s inkl. Laden] {first}\n" +
                     $"[{secondTime.TotalSeconds:0.0} s] {second}\n[{watch.Elapsed.TotalSeconds:0.0} s] {third}";
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "ai-answer.txt"), output);
        TestContext.Current.SendDiagnosticMessage(output);

        Assert.False(string.IsNullOrWhiteSpace(first));
        Assert.DoesNotContain("<|", first + second);
        Assert.DoesNotContain("ß", first + second);
    }
}
