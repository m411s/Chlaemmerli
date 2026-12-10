using System.Runtime.CompilerServices;
using LLama;
using LLama.Common;
using LLama.Sampling;
using LLama.Transformers;

namespace Chlaemmerli.Ai;

internal enum ChatRole { System, User, Assistant }

internal sealed record ChatTurn(ChatRole Role, string Text);

/// <summary>Ein geladenes Sprachmodell. Eigene Schnittstelle, damit die Tests ohne Modell auskommen.</summary>
internal interface IChatBackend : IDisposable
{
    IAsyncEnumerable<string> GenerateAsync(IReadOnlyList<ChatTurn> conversation, CancellationToken cancellation);
}

/// <summary>llama.cpp über LLamaSharp, nur CPU. Das Chat-Format (Template) kommt aus der GGUF-Datei.</summary>
internal sealed class LlamaBackend : IChatBackend
{
    internal const int MaxAnswerTokens = 160;
    private readonly LLamaWeights weights;
    private readonly ModelParams parameters;

    private LlamaBackend(LLamaWeights weights, ModelParams parameters)
    {
        this.weights = weights;
        this.parameters = parameters;
    }

    public static async Task<IChatBackend> LoadAsync(string modelPath, CancellationToken cancellation)
    {
        LlamaRuntime.Configure();
        ModelParams parameters;
        try
        {
            parameters = CreateParameters(modelPath);
        }
        catch (TypeInitializationException error)
        {
            // llama.cpp liess sich nicht laden. LLamaSharp versucht es in diesem Prozess nicht nochmals.
            Diagnostics.Write("Chlämmerli AI", error.ToString());
            throw new AiUnavailableException(Texts.L("Mein Sprachmodell lässt sich auf diesem Rechner nicht starten (llama.cpp fehlt eine Bibliothek). " +
                                                     "Details stehen in chlaemmerli.log. Nach dem Beheben Chlämmerli neu starten."));
        }
        var weights = await LLamaWeights.LoadFromFileAsync(parameters, cancellation);
        return new LlamaBackend(weights, parameters);
    }

    private static ModelParams CreateParameters(string modelPath) =>
        new(modelPath)
        {
            ContextSize = 2048,
            GpuLayerCount = 0,
            // Die Hälfte der Kerne: Chlämmerli soll nicht den Build ausbremsen.
            Threads = Math.Max(1, Environment.ProcessorCount / 2)
        };

    public async IAsyncEnumerable<string> GenerateAsync(IReadOnlyList<ChatTurn> conversation,
        [EnumeratorCancellation] CancellationToken cancellation)
    {
        var template = new LLamaTemplate(weights) { AddAssistant = true };
        foreach (var turn in conversation)
            template.Add(turn.Role.ToString().ToLowerInvariant(), turn.Text);
        var prompt = PromptTemplateTransformer.ToModelPrompt(template);

        var executor = new StatelessExecutor(weights, parameters);
        var inference = new InferenceParams
        {
            MaxTokens = MaxAnswerTokens,
            // Falls das Modell das Ende seiner Antwort nicht als Ende-Token schreibt.
            AntiPrompts = ["<|im_end|>", "<|im_start|>", "<|eot_id|>", "<end_of_turn>"],
            SamplingPipeline = new DefaultSamplingPipeline { Temperature = 0.3f, TopP = 0.9f, RepeatPenalty = 1.1f }
        };
        await foreach (var piece in executor.InferAsync(prompt, inference, cancellation))
            yield return piece;
    }

    public void Dispose() => weights.Dispose();
}
