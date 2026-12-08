using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Web;
using McArer.TestSupport;

namespace McArer.Identity.Tests;

public class ProfileTests(PostgresFixture postgres)
{
    static string Raw(HttpResponseMessage r) =>
        r.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("mcarer_rt=")).Split(';')[0]["mcarer_rt=".Length..];

    static async Task<JsonNode> Json(HttpResponseMessage r) =>
        JsonNode.Parse(await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;

    static Task<HttpResponseMessage> Refresh(HttpClient c, string raw)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/auth/refresh");
        req.Headers.Add("Cookie", $"mcarer_rt={raw}");
        return c.SendAsync(req, TestContext.Current.CancellationToken);
    }

    // Registers dana (family A), logs in again (family B), and returns a client carrying A's access token.
    async Task<(IdentityFactory F, HttpClient C, string RawA, string RawB)> Setup()
    {
        var f = new IdentityFactory(await postgres.CreateDatabaseAsync());
        var c = f.CreateClient();
        var ct = TestContext.Current.CancellationToken;
        var reg = await c.PostAsJsonAsync("/auth/register", new { email = "dana@example.com", password = "password1", displayName = "Dana" }, ct);
        var login = await c.PostAsJsonAsync("/auth/login", new { email = "dana@example.com", password = "password1" }, ct);
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await Json(reg))["accessToken"]!.GetValue<string>());
        return (f, c, Raw(reg), Raw(login));
    }

    [Fact]
    public async Task Patch_me_updates_display_name()
    {
        var (_, c, _, _) = await Setup();
        var r = await c.PatchAsJsonAsync("/me", new { displayName = "  דנה  " }, TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Json(r))["displayName"]!.GetValue<string>().ShouldBe("דנה");
        (await Json(await c.GetAsync("/me", TestContext.Current.CancellationToken)))["displayName"]!.GetValue<string>().ShouldBe("דנה");
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("012345678901234567890123456789012345678901234567890")]
    public async Task Patch_me_rejects_bad_display_name(string name)
    {
        var (_, c, _, _) = await Setup();
        (await c.PatchAsJsonAsync("/me", new { displayName = name }, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Change_password_without_cookie_keeps_this_device_and_kills_all_old_sessions()
    {
        // The browser never sends the cookie to /me/password (its path is /api/identity/auth), so none is sent here.
        var (_, c, rawA, rawB) = await Setup();
        var ct = TestContext.Current.CancellationToken;
        var r = await c.PostAsJsonAsync("/me/password", new { currentPassword = "password1", newPassword = "newpassword1" }, ct);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Json(r))["accessToken"]!.GetValue<string>().ShouldNotBeNullOrEmpty();
        r.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("mcarer_rt=")).ShouldContain("path=/api/identity/auth", Case.Insensitive);

        (await Refresh(c, Raw(r))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Refresh(c, rawA)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Refresh(c, rawB)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await c.PostAsJsonAsync("/auth/login", new { email = "dana@example.com", password = "newpassword1" }, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Change_password_kills_outstanding_reset_links()
    {
        var (f, c, _, _) = await Setup();
        var ct = TestContext.Current.CancellationToken;
        await c.PostAsJsonAsync("/auth/forgot-password", new { email = "dana@example.com" }, ct);
        var line = f.Emails.Sent.Last().Text.Split('\n').Single(l => l.StartsWith("https://app.test/reset-password?"));
        var token = HttpUtility.ParseQueryString(new Uri(line).Query)["token"]!;
        (await c.PostAsJsonAsync("/me/password", new { currentPassword = "password1", newPassword = "newpassword1" }, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await c.PostAsJsonAsync("/auth/reset-password", new { email = "dana@example.com", token, newPassword = "another1234" }, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Change_password_with_wrong_current_returns_400()
    {
        var (_, c, rawA, _) = await Setup();
        var r = await c.PostAsJsonAsync("/me/password", new { currentPassword = "nope-nope", newPassword = "newpassword1" }, TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Json(r))["type"]!.GetValue<string>().ShouldEndWith("WrongPassword");
        (await Refresh(c, rawA)).StatusCode.ShouldBe(HttpStatusCode.OK); // nothing revoked
    }

    [Fact]
    public async Task Change_password_rejects_short_new_password()
    {
        var (_, c, _, _) = await Setup();
        (await c.PostAsJsonAsync("/me/password", new { currentPassword = "password1", newPassword = "short" }, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Wrong_current_password_counts_toward_lockout()
    {
        var (_, c, _, _) = await Setup();
        var ct = TestContext.Current.CancellationToken;
        for (var i = 0; i < 10; i++)
            (await c.PostAsJsonAsync("/me/password", new { currentPassword = "nope-nope", newPassword = "newpassword1" }, ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await c.PostAsJsonAsync("/me/password", new { currentPassword = "password1", newPassword = "newpassword1" }, ct)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
