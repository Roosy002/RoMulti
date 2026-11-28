using System.Diagnostics;
using System.Net;
using System.Text.Json;

namespace RoMulti;

internal sealed record RobloxUser(long Id, string Name, string DisplayName);

/// <summary>
/// Minimal Roblox web API client. Same flow the open-source Roblox Account Manager uses:
/// cookie -> authentication ticket -> roblox-player: protocol launch.
/// </summary>
internal static class RobloxApi
{
    private static readonly HttpClient Http = new(new HttpClientHandler { UseCookies = false, AutomaticDecompression = DecompressionMethods.All })
    {
        Timeout = TimeSpan.FromSeconds(20)
    };
    private static readonly Random Rng = new();

    private static HttpRequestMessage Request(HttpMethod m, string url, string cookie)
    {
        var r = new HttpRequestMessage(m, url);
        r.Headers.Add("Cookie", ".ROBLOSECURITY=" + cookie);
        r.Headers.Referrer = new Uri("https://www.roblox.com/");
        r.Headers.Add("Origin", "https://www.roblox.com");
        r.Headers.UserAgent.ParseAdd("RoMulti/1.0");
        return r;
    }

    /// <summary>Returns the logged-in user, or null if the cookie is invalid/expired.</summary>
    public static async Task<RobloxUser> GetUserAsync(string cookie)
    {
        using var res = await Http.SendAsync(Request(HttpMethod.Get, "https://users.roblox.com/v1/users/authenticated", cookie));
        if (!res.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        return new RobloxUser(root.GetProperty("id").GetInt64(), root.GetProperty("name").GetString(),
            root.GetProperty("displayName").GetString());
    }

    /// <summary>Gets a one-time authentication ticket (needs an x-csrf-token handshake).</summary>
    public static async Task<string> GetAuthTicketAsync(string cookie)
    {
        const string url = "https://auth.roblox.com/v1/authentication-ticket";
        string csrf = null;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var req = Request(HttpMethod.Post, url, cookie);
            req.Content = new StringContent("", System.Text.Encoding.UTF8, "application/json");
            if (csrf != null) req.Headers.Add("x-csrf-token", csrf);
            using var res = await Http.SendAsync(req);

            if (res.Headers.TryGetValues("rbx-authentication-ticket", out var t)) return t.First();
            if (res.Headers.TryGetValues("x-csrf-token", out var c)) { csrf = c.First(); continue; }
            if (res.StatusCode == HttpStatusCode.Unauthorized) throw new Exception("Cookie geçersiz veya süresi dolmuş. Hesabı yeniden ekleyin.");
            throw new Exception($"Ticket alınamadı (HTTP {(int)res.StatusCode}).");
        }
        throw new Exception("Ticket alınamadı (CSRF).");
    }

    /// <summary>Launches the Roblox client for one account into a place (optionally a specific server JobId).</summary>
    public static async Task LaunchAsync(string cookie, long placeId, string jobId)
    {
        string ticket = await GetAuthTicketAsync(cookie);
        long tracker = 55393295400L + Rng.Next(10000, 99999);
        long launchTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        string placeLauncher = string.IsNullOrWhiteSpace(jobId)
            ? $"https://www.roblox.com/Game/PlaceLauncher.ashx?request=RequestGame&browserTrackerId={tracker}&placeId={placeId}&isPlayTogetherGame=false&joinAttemptId={Guid.NewGuid()}&joinAttemptOrigin=PlayButton"
            : $"https://www.roblox.com/Game/PlaceLauncher.ashx?request=RequestGameJob&browserTrackerId={tracker}&placeId={placeId}&gameId={jobId.Trim()}&isPlayTogetherGame=false&joinAttemptId={Guid.NewGuid()}&joinAttemptOrigin=publicServerListJoin";

        string uri = "roblox-player:1+launchmode:play" +
                     $"+gameinfo:{ticket}" +
                     $"+launchtime:{launchTime}" +
                     $"+placelauncherurl:{Uri.EscapeDataString(placeLauncher)}" +
                     $"+browsertrackerid:{tracker}" +
                     "+robloxLocale:en_us+gameLocale:en_us+channel:+LaunchExp:InApp";

        Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
    }
}
