using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Web;
using McArer.TestSupport;

namespace McArer.Identity.Tests;

public class PasswordResetTests(PostgresFixture postgres)
{
    async Task<(IdentityFactory F, HttpClient C, HttpResponseMessage Reg)> Setup(string email = "dana@example.com")
    {
        var f = new IdentityFactory(await postgres.CreateDatabaseAsync());
        var c = f.CreateClient();
        var reg = await c.PostAsJsonAsync("/auth/register", new { email, password = "password1", displayName = "Dana" }, TestContext.Current.CancellationToken);
        return (f, c, reg);
    }

    static Task<HttpResponseMessage> Forgot(HttpClient c, string email, string? lang = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/auth/forgot-password") { Content = JsonContent.Create(new { email }) };
        if (lang is not null) req.Headers.Add("Accept-Language", lang);
        return c.SendAsync(req, TestContext.Current.CancellationToken);
    }

    static Task<HttpResponseMessage> Reset(HttpClient c, string email, string token, string pw = "newpassword1") =>
        c.PostAsJsonAsync("/auth/reset-password", new { email, token, newPassword = pw }, TestContext.Current.CancellationToken);

    static (string Email, string Token) ParseLink(IdentityFactory f)
    {
        var line = f.Emails.Sent.Last().Text.Split('\n').Single(l => l.StartsWith("https://app.test/reset-password?"));
        var q = HttpUtility.ParseQueryString(new Uri(line).Query);
        return (q["email"]!, q["token"]!);
    }

    static string Raw(HttpResponseMessage r) =>
        r.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("mcarer_rt=")).Split(';')[0]["mcarer_rt=".Length..];

    [Fact]
    public async Task Forgot_unknown_email_returns_202_and_sends_nothing()
    {
        var (f, c, _) = await Setup();
        (await Forgot(c, "nobody@example.com")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        f.Emails.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task Forgot_known_email_sends_link_that_resets_once()
    {
        var (f, c, reg) = await Setup();
        (await Forgot(c, "dana@example.com")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var (email, token) = ParseLink(f);
        (await Reset(c, email, token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var again = await Reset(c, email, token, "another-password1");
        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        JsonNode.Parse(await again.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!["type"]!.GetValue<string>().ShouldEndWith("InvalidResetToken");

        var refresh = new HttpRequestMessage(HttpMethod.Post, "/auth/refresh");
        refresh.Headers.Add("Cookie", $"mcarer_rt={Raw(reg)}");
        (await c.SendAsync(refresh, TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        (await c.PostAsJsonAsync("/auth/login", new { email = "dana@example.com", password = "newpassword1" }, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reset_with_unknown_email_or_short_password_is_rejected()
    {
        var (f, c, _) = await Setup();
        await Forgot(c, "dana@example.com");
        var (email, token) = ParseLink(f);
        (await Reset(c, "nobody@example.com", token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Reset(c, email, token, "short")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Email_with_plus_sign_round_trips_through_link()
    {
        var (f, c, _) = await Setup("dana+test@example.com");
        await Forgot(c, "dana+test@example.com");
        f.Emails.Sent.Last().Text.ShouldContain("email=dana%2Btest%40example.com");
        var (email, token) = ParseLink(f);
        email.ShouldBe("dana+test@example.com");
        (await Reset(c, email, token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Fourth_forgot_for_same_email_in_hour_returns_202_but_sends_nothing()
    {
        var (f, c, _) = await Setup();
        for (var i = 0; i < 4; i++)
            (await Forgot(c, "dana@example.com")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        f.Emails.Sent.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Twenty_first_forgot_from_same_ip_returns_429()
    {
        var (_, c, _) = await Setup();
        for (var i = 0; i < 20; i++)
            (await Forgot(c, $"u{i}@example.com")).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await Forgot(c, "u21@example.com")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Hebrew_accept_language_gets_hebrew_email()
    {
        var (f, c, _) = await Setup();
        await Forgot(c, "dana@example.com", "he-IL,he;q=0.9,en;q=0.8");
        f.Emails.Sent.Single().Subject.ShouldContain("איפוס");
    }
}
