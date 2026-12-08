using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using McArer.Identity.Data;
using McArer.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace McArer.Identity.Tests;

public class RegisterLoginTests(PostgresFixture postgres)
{
    async Task<(IdentityFactory F, HttpClient C)> Setup()
    {
        var f = new IdentityFactory(await postgres.CreateDatabaseAsync());
        return (f, f.CreateClient());
    }

    static Task<HttpResponseMessage> Register(HttpClient c, string email = "dana@example.com", string password = "password1", string name = "Dana") =>
        c.PostAsJsonAsync("/auth/register", new { email, password, displayName = name }, TestContext.Current.CancellationToken);

    static Task<HttpResponseMessage> Login(HttpClient c, string email, string password) =>
        c.PostAsJsonAsync("/auth/login", new { email, password }, TestContext.Current.CancellationToken);

    static async Task<JsonNode> Json(HttpResponseMessage r) =>
        JsonNode.Parse(await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;

    [Fact]
    public async Task Register_returns_token_and_sets_cookie()
    {
        var (_, c) = await Setup();
        var r = await Register(c);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await Json(r);
        body["accessToken"]!.GetValue<string>().ShouldNotBeNullOrEmpty();
        body["user"]!["email"]!.GetValue<string>().ShouldBe("dana@example.com");
        body["user"]!["displayName"]!.GetValue<string>().ShouldBe("Dana");
        var cookie = r.Headers.GetValues("Set-Cookie").Single(h => h.StartsWith("mcarer_rt="));
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("secure", Case.Insensitive);
        cookie.ShouldContain("samesite=strict", Case.Insensitive);
        cookie.ShouldContain("path=/api/identity/auth", Case.Insensitive);
        cookie.ShouldContain("max-age=2592000", Case.Insensitive);
    }

    [Fact]
    public async Task Register_duplicate_email_any_case_returns_409()
    {
        var (_, c) = await Setup();
        (await Register(c, "dana@example.com")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var r = await Register(c, "DANA@Example.com");
        r.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await Json(r))["type"]!.GetValue<string>().ShouldBe("EmailTaken");
    }

    [Theory]
    [InlineData("o'brien@example.com")]
    [InlineData("dañ@example.com")]
    public async Task Register_accepts_valid_emails_with_apostrophe_or_non_ascii(string email)
    {
        var (_, c) = await Setup();
        (await Register(c, email)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Login(c, email, "password1")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Parallel_registrations_of_one_email_never_500()
    {
        var (_, c) = await Setup();
        var rs = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Register(c, "race@example.com")));
        rs.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        rs.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(7);
    }

    [Fact]
    public void Unique_violation_on_email_index_is_recognised()
    {
        var pg = new Npgsql.PostgresException("m", "ERROR", "ERROR", "23505", constraintName: "ix_users_normalized_email");
        McArer.Identity.Features.Auth.AuthEndpoints.IsEmailTaken(new DbUpdateException("x", pg)).ShouldBeTrue();
        var other = new Npgsql.PostgresException("m", "ERROR", "ERROR", "23505", constraintName: "other");
        McArer.Identity.Features.Auth.AuthEndpoints.IsEmailTaken(new DbUpdateException("x", other)).ShouldBeFalse();
    }

    [Fact]
    public async Task Register_trims_email_and_login_ignores_case()
    {
        var (_, c) = await Setup();
        (await Register(c, " Dana@Example.com ")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Login(c, "dana@example.com", "password1")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_rejects_short_password_and_bad_email_and_blank_name()
    {
        var (_, c) = await Setup();
        var r = await Register(c, "not-an-email", "short", "   ");
        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var errors = (await Json(r))["errors"]!.AsObject();
        errors.ContainsKey("password").ShouldBeTrue();
        errors.ContainsKey("email").ShouldBeTrue();
        errors.ContainsKey("displayName").ShouldBeTrue();
    }

    [Fact]
    public async Task Register_accepts_hebrew_display_name()
    {
        var (_, c) = await Setup();
        var r = await Register(c, name: "דנה");
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Json(r))["user"]!["displayName"]!.GetValue<string>().ShouldBe("דנה");
    }

    [Fact]
    public async Task Login_wrong_password_and_unknown_email_return_identical_401_bodies()
    {
        var (_, c) = await Setup();
        await Register(c);
        var wrong = await Login(c, "dana@example.com", "nope-nope");
        var unknown = await Login(c, "ghost@example.com", "nope-nope");
        wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        // ServiceDefaults' ProblemDetails adds a per-request traceId; compare everything else.
        var a = (await Json(wrong)).AsObject(); a.Remove("traceId");
        var b = (await Json(unknown)).AsObject(); b.Remove("traceId");
        a.ToJsonString().ShouldBe(b.ToJsonString());
        a["title"]!.GetValue<string>().ShouldBe("Wrong email or password");
    }

    [Fact]
    public async Task Eleventh_failed_login_returns_429_even_with_right_password()
    {
        var (f, c) = await Setup();
        await Register(c);
        for (var i = 0; i < 10; i++)
            (await Login(c, "dana@example.com", "bad-password")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await Login(c, "dana@example.com", "password1")).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        // Identity's UserManager uses the wall clock, not TimeProvider, so expire the lockout in the database.
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IdentityDb>();
            await db.Users.ExecuteUpdateAsync(u => u.SetProperty(x => x.LockoutEnd, DateTimeOffset.UtcNow.AddMinutes(-1)), TestContext.Current.CancellationToken);
        }
        (await Login(c, "dana@example.com", "password1")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Me_returns_current_user()
    {
        var (f, c) = await Setup();
        var reg = await Json(await Register(c));
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", reg["accessToken"]!.GetValue<string>());
        var r = await c.GetAsync("/me", TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        var me = await Json(r);
        me["id"]!.GetValue<Guid>().ShouldBe(reg["user"]!["id"]!.GetValue<Guid>());
        me["email"]!.GetValue<string>().ShouldBe("dana@example.com");
        me["displayName"]!.GetValue<string>().ShouldBe("Dana");
        (await f.CreateClient().GetAsync("/me", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
