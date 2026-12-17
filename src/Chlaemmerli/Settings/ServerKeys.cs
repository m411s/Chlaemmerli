using System.Security.Cryptography;
using System.Text;
using KeySharp;

namespace Chlaemmerli.Settings;

internal interface IServerKeys
{
    string Read(string id, string? url);
    void Write(string id, string? url, string key);
    void Delete(string id, string? url);
}

internal sealed class ServerKeys : IServerKeys
{
    private const string App = "dev.m411s.chlaemmerli";

    // Die Referenz gilt nur für die ursprünglich gespeicherte Serveradresse.
    private static string Service(string? url) =>
        "Chlaemmerli-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url ?? "")));

    public string Read(string id, string? url) =>
        Access(() => Keyring.GetPassword(App, Service(url), id));

    public void Write(string id, string? url, string key)
    {
        Access(() => { Keyring.SetPassword(App, Service(url), id, key); return true; });
        if (Read(id, url) != key)
            throw new IOException("Der Schlüsselbund hat den Schlüssel nicht bestätigt.");
    }

    public void Delete(string id, string? url)
    {
        Access(() =>
        {
            try { Keyring.DeletePassword(App, Service(url), id); }
            // KeySharp 1.0.5 meldet auch eine erfolgreiche Löschung unter Linux als NoError.
            catch (KeyringException e) when (e.Type is ErrorType.NoError or ErrorType.NotFound) { }
            return true;
        });
    }

    private static T Access<T>(Func<T> action)
    {
        try { return action(); }
        catch (Exception e) when (e is KeyringException or DllNotFoundException or
            EntryPointNotFoundException or BadImageFormatException or TypeInitializationException)
        {
            throw new IOException("Systemschlüsselbund nicht verfügbar.");
        }
    }
}
