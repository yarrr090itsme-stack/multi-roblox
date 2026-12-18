using System.Net;

namespace MyRobloxLauncher;

/// <summary>
/// The ONE place in the app that makes web requests.
/// Every request is checked before it is sent:
///   - it must use HTTPS, and
///   - its host must end in ".roblox.com".
/// Anything else is refused with an exception, so nothing can leak elsewhere.
///
/// The only other host allowed is Roblox's own image CDN (".rbxcdn.com"),
/// and only through GetImageBytesAsync, which never sends a cookie.
/// Roblox serves avatar pictures from that CDN; there is no .roblox.com address for them.
/// To turn avatar pictures off completely, delete the ImageHostSuffix line and its use below.
/// </summary>
public static class RobloxHttp
{
    private const string AllowedHostSuffix = ".roblox.com";
    private const string ImageHostSuffix = ".rbxcdn.com";

    // Client for roblox.com API calls. Cookies are added by hand per request,
    // automatic cookie storage is off, and redirects are off so a request can
    // never be bounced to a host that was not checked.
    private static readonly HttpClient Api = new(new HttpClientHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false,
    })
    { Timeout = TimeSpan.FromSeconds(20) };

    // Separate client for avatar pictures. It never carries a cookie.
    private static readonly HttpClient Images = new(new HttpClientHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false,
    })
    { Timeout = TimeSpan.FromSeconds(20) };

    /// <summary>True if the address is HTTPS and on *.roblox.com.</summary>
    public static bool IsAllowed(Uri uri) => IsHttpsOnHost(uri, AllowedHostSuffix);

    private static bool IsHttpsOnHost(Uri uri, string suffix) =>
        uri.Scheme == Uri.UriSchemeHttps &&
        uri.Host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Sends a request to a roblox.com address.
    /// If a cookie is given, it is sent only to that address and nowhere else.
    /// </summary>
    public static async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string url, string? cookie = null,
        HttpContent? body = null, string? csrfToken = null)
    {
        var uri = new Uri(url);
        if (!IsAllowed(uri))
            throw new InvalidOperationException("Blocked: the app only talks to https://*.roblox.com");

        var request = new HttpRequestMessage(method, uri) { Content = body };
        if (cookie != null)
            request.Headers.Add("Cookie", ".ROBLOSECURITY=" + cookie);
        if (csrfToken != null)
            request.Headers.Add("x-csrf-token", csrfToken);
        // Roblox checks the Referer on some endpoints.
        request.Headers.Referrer = new Uri("https://www.roblox.com/");

        return await Api.SendAsync(request);
    }

    /// <summary>Downloads an avatar picture from Roblox's image CDN. No cookie is ever sent.</summary>
    public static async Task<byte[]> GetImageBytesAsync(string url)
    {
        var uri = new Uri(url);
        if (!IsHttpsOnHost(uri, ImageHostSuffix) && !IsAllowed(uri))
            throw new InvalidOperationException("Blocked: image is not on a Roblox host");

        return await Images.GetByteArrayAsync(uri);
    }
}
