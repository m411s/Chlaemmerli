using System.Net.Http.Headers;
using Chlaemmerli.Settings;

namespace Chlaemmerli.Ai;

/// <summary>
/// Woher ein Modell kommt: eine Datei im Team-Ordner oder ein Download aus dem Internet.
/// Mit <paramref name="Sha256"/> prüft <see cref="ModelStore"/> die Datei, bevor es sie behält.
/// </summary>
internal sealed record ModelSource(
    string FileName,
    long Length,
    string Origin,
    Func<CancellationToken, Task<Stream>> OpenAsync,
    string? Sha256 = null,
    bool IsDownload = false)
{
    /// <summary>
    /// Ein Modell aus dem Team-Ordner. Heisst es wie das Standardmodell, muss es auch dieselbe Prüfsumme haben.
    /// Von anderen Modellen kennt Chlämmerli keine.
    /// </summary>
    public static ModelSource FromFile(FileInfo file) => new(file.Name, file.Length, file.FullName,
        _ => Task.FromResult<Stream>(new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, useAsync: true)),
        string.Equals(file.Name, ModelDownload.FileName, StringComparison.OrdinalIgnoreCase) ? ModelDownload.Sha256 : null);
}

/// <summary>
/// Das Standardmodell zum Herunterladen, wenn im Team-Ordner keins liegt (etwa unter Linux ohne Freigabe).
/// Dieselbe Datei wie in <c>ai\</c> auf der Freigabe, direkt von Hugging Face.
/// </summary>
internal static class ModelDownload
{
    internal const string FileName = "qwen2.5-1.5b-instruct-q4_k_m.gguf";
    internal const string Url = "https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/resolve/main/" + FileName;
    internal const long Length = 1_117_320_736;
    internal const string Sha256 = "6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e";

    private static readonly Lazy<HttpClient> SharedClient = new(() =>
    {
        // Die Zeitgrenze gilt nur bis zu den Kopfzeilen. Hängt der Download danach, merkt das ModelStore.
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Chlaemmerli", LocalInstall.CurrentVersion.ToString()));
        return client;
    });

    public static ModelSource Source(HttpClient? client = null, string url = Url, long length = Length, string sha256 = Sha256,
        string fileName = FileName) =>
        new(fileName, length, url, cancellation => OpenAsync(client ?? SharedClient.Value, url, cancellation), sha256, IsDownload: true);

    private static async Task<Stream> OpenAsync(HttpClient client, string url, CancellationToken cancellation)
    {
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellation);
        if (!response.IsSuccessStatusCode)
        {
            response.Dispose();
            throw new HttpRequestException(Texts.F("Der Server antwortet mit {0} {1}.", (int)response.StatusCode, response.ReasonPhrase), null,
                response.StatusCode);
        }
        return await response.Content.ReadAsStreamAsync(cancellation);
    }
}
