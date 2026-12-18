using System.Diagnostics;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MyRobloxLauncher;

/// <summary>
/// The few Roblox web calls the app needs. All of them go through RobloxHttp,
/// which only allows https://*.roblox.com (and Roblox's image CDN for avatars).
/// Error messages only ever contain status codes, never cookies or tickets.
/// </summary>
public static class RobloxApi
{
    /// <summary>Asks Roblox which account a cookie belongs to. Returns null if the cookie no longer works.</summary>
    public static async Task<Account?> GetAccountAsync(string cookie)
    {
        using var response = await RobloxHttp.SendAsync(HttpMethod.Get,
            "https://users.roblox.com/v1/users/authenticated", cookie);
        if (!response.IsSuccessStatusCode) return null;

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        return new Account
        {
            UserId = root.GetProperty("id").GetInt64(),
            Username = root.GetProperty("name").GetString() ?? "",
            DisplayName = root.GetProperty("displayName").GetString() ?? "",
        };
    }

    /// <summary>Downloads a small avatar headshot. Returns null if anything goes wrong. No cookie is used.</summary>
    public static async Task<Image?> GetAvatarAsync(long userId)
    {
        try
        {
            using var response = await RobloxHttp.SendAsync(HttpMethod.Get,
                $"https://thumbnails.roblox.com/v1/users/avatar-headshot?userIds={userId}&size=48x48&format=Png&isCircular=false");
            if (!response.IsSuccessStatusCode) return null;

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            string? imageUrl = json.RootElement.GetProperty("data")[0].GetProperty("imageUrl").GetString();
            if (string.IsNullOrEmpty(imageUrl)) return null;

            byte[] bytes = await RobloxHttp.GetImageBytesAsync(imageUrl);
            using var stream = new MemoryStream(bytes);
            return new Bitmap(Image.FromStream(stream));
        }
        catch
        {
            return null; // No picture is fine; the account still works.
        }
    }

    /// <summary>
    /// Gets a one-time authentication ticket for launching Roblox.
    /// Roblox first answers 403 with a CSRF token; we then repeat the request with that token.
    /// </summary>
    public static async Task<string> GetAuthTicketAsync(string cookie)
    {
        const string url = "https://auth.roblox.com/v1/authentication-ticket";
        string? csrf = null;

        for (int attempt = 0; attempt < 2; attempt++)
        {
            using var body = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
            using var response = await RobloxHttp.SendAsync(HttpMethod.Post, url, cookie, body, csrf);

            if (response.StatusCode == HttpStatusCode.Forbidden &&
                response.Headers.TryGetValues("x-csrf-token", out var tokens))
            {
                csrf = tokens.First();
                continue; // try again with the token
            }

            if (response.Headers.TryGetValues("rbx-authentication-ticket", out var tickets))
                return tickets.First();

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new Exception("This account is signed out. Remove it and add it again.");
            throw new Exception($"Roblox did not give a launch ticket (HTTP {(int)response.StatusCode}).");
        }
        throw new Exception("Roblox did not give a launch ticket.");
    }

    /// <summary>
    /// Accepts either a plain Place ID ("1818") or a game link
    /// ("https://www.roblox.com/games/1818/Classic-Crossroads"). Returns null if neither.
    /// </summary>
    public static long? ParsePlaceId(string input)
    {
        input = input.Trim();
        if (long.TryParse(input, out long id) && id > 0) return id;

        var match = Regex.Match(input, @"roblox\.com/games/(\d+)", RegexOptions.IgnoreCase);
        if (match.Success && long.TryParse(match.Groups[1].Value, out id)) return id;
        return null;
    }

    /// <summary>Starts the installed Roblox player through the roblox-player: link, just like the website's Play button.</summary>
    public static void LaunchGame(string ticket, long placeId)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long browserTrackerId = Random.Shared.NextInt64(100_000_000_000, 999_999_999_999);

        // The Roblox player (not this app) opens this address to join the game.
        string placeLauncherUrl =
            "https://www.roblox.com/Game/PlaceLauncher.ashx?request=RequestGame" +
            $"&browserTrackerId={browserTrackerId}&placeId={placeId}&isPlayTogetherGame=false" +
            $"&joinAttemptId={Guid.NewGuid()}&joinAttemptOrigin=PlayButton";

        string launchUri =
            "roblox-player:1+launchmode:play" +
            $"+gameinfo:{ticket}" +
            $"+launchtime:{now}" +
            $"+placelauncherurl:{Uri.EscapeDataString(placeLauncherUrl)}" +
            $"+browsertrackerid:{browserTrackerId}" +
            "+robloxLocale:en_us+gameLocale:en_us+channel:";

        // Windows hands the roblox-player: link to the Roblox player you already installed.
        Process.Start(new ProcessStartInfo(launchUri) { UseShellExecute = true });
    }
}
