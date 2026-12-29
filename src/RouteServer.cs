using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace Dofleche;

/// <summary>Échange un code long contre un code court gardé en ligne (voir le dossier serveur). Contacté seulement pour un partage ou un import.</summary>
public static partial class RouteServer
{
    /// <summary>Adresse du serveur, sans « / » final. La changer coupe les codes courts des versions déjà installées.</summary>
    public static string Address { get; set; } = "https://dofleche.vexhyl.workers.dev";

    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 64 * 1024 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Dofleche"); // Cloudflare refuse les programmes qui ne se nomment pas
        return client;
    }

    // Sans 0, O, 1, I ni L, faciles à confondre.
    [GeneratedRegex("^[2-9A-HJKMNP-Z]{8}$")]
    private static partial Regex ShortCode();

    /// <summary>Le code court contenu dans le texte (minuscules, espaces et tirets acceptés), ou null.</summary>
    public static string? ReadShortCode(string text)
    {
        var code = string.Concat(text.Where(c => !char.IsWhiteSpace(c) && c != '-')).ToUpperInvariant();
        return ShortCode().IsMatch(code) ? code : null;
    }

    public static async Task<string> ShareAsync(string longCode)
    {
        var answer = await SendAsync(new HttpRequestMessage(HttpMethod.Post, $"{Address}/routes") { Content = new StringContent(longCode) });
        return ReadShortCode(answer) ?? throw new RouteCodeException("Le serveur des codes ne répond pas correctement.");
    }

    /// <summary>Renvoie le code long, que RouteCode vérifie ensuite comme s'il avait été collé.</summary>
    public static Task<string> FindAsync(string shortCode) => SendAsync(new HttpRequestMessage(HttpMethod.Get, $"{Address}/routes/{shortCode}"));

    private static async Task<string> SendAsync(HttpRequestMessage request)
    {
        using (request)
            try
            {
                using var response = await Client.SendAsync(request);
                if (response.IsSuccessStatusCode) return await response.Content.ReadAsStringAsync();
                throw new RouteCodeException(response.StatusCode switch
                {
                    HttpStatusCode.NotFound => "Aucune route n'a ce code : vérifie-le.",
                    HttpStatusCode.Gone => "Cette route a été retirée.",
                    HttpStatusCode.RequestEntityTooLarge => "Cette route est trop longue pour un code court.",
                    HttpStatusCode.TooManyRequests => "Le serveur des codes est très demandé : réessaie plus tard.",
                    _ => "Le serveur des codes ne marche pas pour le moment."
                });
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                throw new RouteCodeException("Le serveur des codes est injoignable. Vérifie ta connexion Internet.");
            }
    }
}
