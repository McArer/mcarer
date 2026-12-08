namespace McArer.Identity.Features.Auth;

public static class RefreshCookie
{
    public const string Name = "mcarer_rt";
    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    // Path is the browser-side path: Caddy strips /api/identity before the service sees requests.
    public static void Set(HttpResponse r, string token, string path, DateTimeOffset expires) =>
        r.Cookies.Append(Name, token, new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = path, MaxAge = MaxAge, Expires = expires,
        });

    public static void Clear(HttpResponse r, string path) =>
        r.Cookies.Delete(Name, new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = path });

    public static string? Read(HttpRequest r) => r.Cookies[Name];
}
