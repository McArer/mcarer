using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using McArer.TestSupport;

namespace McArer.Identity.Tests;

public class RefreshLogoutTests(PostgresFixture postgres)
{
    async Task<(IdentityFactory F, HttpClient C, HttpResponseMessage Reg)> Setup()
    {
        var f = new IdentityFactory(await postgres.CreateDatabaseAsync());
        var c = f.CreateClient();
        var reg = await c.PostAsJsonAsync("/auth/register", new { email = "dana@example.com", password = "password1", displayName = "Dana" }, TestContext.Current.CancellationToken);
        return (f, c, reg);
    }

    // TestServer keeps no cookies, so the Cookie header is set by hand.
    static string Raw(HttpResponseMessage r) =>
        r.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("mcarer_rt=")).Split(';')[0]["mcarer_rt=".Length..];

    static Task<HttpResponseMessage> Post(HttpClient c, string path, string? raw)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, path);
        if (raw is not null) req.Headers.Add("Cookie", $"mcarer_rt={raw}");
        return c.SendAsync(req, TestContext.Current.CancellationToken);
    }

    static async Task<JsonNode> Json(HttpResponseMessage r) =>
        JsonNode.Parse(await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;

    [Fact]
    public async Task Set_cookie_has_browser_path_and_flags()
    {
        var (_, _, reg) = await Setup();
        var cookie = reg.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("mcarer_rt="));
        foreach (var part in new[] { "path=/api/identity/auth", "httponly", "secure", "samesite=strict", "max-age=2592000" })
            cookie.ShouldContain(part, Case.Insensitive);
    }

    [Fact]
    public async Task Refresh_rotates_cookie_and_returns_new_access_token()
    {
        var (_, c, reg) = await Setup();
        var old = Raw(reg);
        var r = await Post(c, "/auth/refresh", old);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await Json(r);
        body["accessToken"]!.GetValue<string>().ShouldNotBeNullOrEmpty();
        body["user"]!["email"]!.GetValue<string>().ShouldBe("dana@example.com");
        Raw(r).ShouldNotBe(old);
    }

    [Fact]
    public async Task Refresh_without_cookie_returns_401_and_clears_cookie()
    {
        var (_, c, _) = await Setup();
        var r = await Post(c, "/auth/refresh", null);
        r.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var cookie = r.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("mcarer_rt="));
        cookie.ShouldContain("path=/api/identity/auth", Case.Insensitive);
        cookie.ShouldContain("expires=", Case.Insensitive);
    }

    [Fact]
    public async Task Two_parallel_refreshes_one_ok_one_race_then_retry_ok()
    {
        var (_, c, reg) = await Setup();
        var old = Raw(reg);
        var first = await Post(c, "/auth/refresh", old);
        var second = await Post(c, "/auth/refresh", old);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        second.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Json(second))["type"]!.GetValue<string>().ShouldEndWith("RefreshRace");
        second.Headers.Contains("Set-Cookie").ShouldBeFalse();
        (await Post(c, "/auth/refresh", Raw(first))).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Old_cookie_after_30s_kills_session()
    {
        var (f, c, reg) = await Setup();
        var old = Raw(reg);
        var first = await Post(c, "/auth/refresh", old);
        f.Time.Advance(TimeSpan.FromSeconds(31));
        (await Post(c, "/auth/refresh", old)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Post(c, "/auth/refresh", Raw(first))).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_then_refresh_returns_401()
    {
        var (_, c, reg) = await Setup();
        var raw = Raw(reg);
        var r = await Post(c, "/auth/logout", raw);
        r.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        r.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("mcarer_rt=")).ShouldContain("path=/api/identity/auth", Case.Insensitive);
        (await Post(c, "/auth/refresh", raw)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_without_or_with_unknown_cookie_returns_204()
    {
        var (_, c, _) = await Setup();
        (await Post(c, "/auth/logout", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await Post(c, "/auth/logout", "bogus")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
