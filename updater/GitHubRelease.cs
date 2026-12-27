using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Dofleche.Updater;

public sealed record Release(Version Version, string AssetUrl, string Digest);

public sealed class GitHubClient : IDisposable
{
    private const string LatestUrl = "https://api.github.com/repos/Vexhyl/Dofleche/releases/latest";
    private const string AssetName = "Dofleche.zip";
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(5) };
    private string? _token;

    public GitHubClient() => _http.DefaultRequestHeaders.UserAgent.ParseAdd("Dofleche-Updater");

    public async Task<Release> GetLatestAsync()
    {
        var response = await SendAsync(LatestUrl, "application/vnd.github+json");
        if (response.StatusCode == HttpStatusCode.NotFound && _token is null)
        {
            // GitHub répond 404 pour un dépôt privé : on réessaie avec la connexion de GitHub CLI, si elle existe.
            response.Dispose();
            _token = await ReadGhTokenAsync() ?? throw new UpdateException(
                "Aucune version accessible. Si le dépôt est privé, installe GitHub CLI et connecte-toi avec « gh auth login ».");
            response = await SendAsync(LatestUrl, "application/vnd.github+json");
        }
        using (response)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new UpdateException("Aucune version publiée, ou ton compte GitHub n'a pas accès au dépôt.");
            Check(response);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = json.RootElement;
            var version = Installer.ParseVersion(root.GetProperty("tag_name").GetString())
                ?? throw new UpdateException("Le numéro de la version publiée est illisible.");
            foreach (var asset in root.GetProperty("assets").EnumerateArray())
                if (asset.GetProperty("name").GetString() == AssetName
                    && asset.TryGetProperty("digest", out var digest) && digest.GetString() is { } hash)
                    return new Release(version, asset.GetProperty("url").GetString()!, hash);
            throw new UpdateException($"La version {version} ne contient pas de fichier {AssetName} vérifiable.");
        }
    }

    public async Task DownloadAsync(Release release, string file, IProgress<double> progress)
    {
        using var response = await SendAsync(release.AssetUrl, "application/octet-stream");
        Check(response);
        var total = response.Content.Headers.ContentLength;
        await using var source = await response.Content.ReadAsStreamAsync();
        await using var target = File.Create(file);
        var buffer = new byte[81920];
        long done = 0;
        int read;
        while ((read = await source.ReadAsync(buffer)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read));
            done += read;
            if (total > 0) progress.Report((double)done / total.Value);
        }
    }

    private Task<HttpResponseMessage> SendAsync(string url, string accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd(accept);
        // .NET retire cet en-tête en cas de redirection : le jeton n'est envoyé qu'à api.github.com.
        if (_token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        return _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
    }

    private static void Check(HttpResponseMessage response)
    {
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            throw new UpdateException("GitHub limite les demandes pour le moment. Réessaie plus tard.");
        if (!response.IsSuccessStatusCode)
            throw new UpdateException($"GitHub a répondu avec l'erreur {(int)response.StatusCode}.");
    }

    private static async Task<string?> ReadGhTokenAsync()
    {
        try
        {
            using var gh = Process.Start(new ProcessStartInfo("gh", "auth token --hostname github.com")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            if (gh is null) return null;
            var token = (await gh.StandardOutput.ReadToEndAsync()).Trim();
            await gh.WaitForExitAsync();
            return gh.ExitCode == 0 && token.Length > 0 ? token : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null; // GitHub CLI n'est pas installé
        }
    }

    public void Dispose() => _http.Dispose();
}
