using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using McArer.TestSupport;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace McArer.ServiceDefaults.Tests;

public class AuthTests
{
    static Task<HttpClient> Start() =>
        TestApp.Start(a => a.MapGet("/me-test", (ClaimsPrincipal user) => user.UserId().ToString()));

    static HttpClient WithToken(HttpClient c, string token)
    {
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    [Fact]
    public async Task No_token_returns_401()
    {
        var c = await Start();
        (await c.GetAsync("/me-test", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Valid_token_returns_user_id()
    {
        var id = Guid.CreateVersion7();
        var c = WithToken(await Start(), TestJwt.Issue(id));
        var r = await c.GetAsync("/me-test", TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe(id.ToString());
    }

    [Fact]
    public async Task Expired_token_returns_401()
    {
        var c = WithToken(await Start(), TestJwt.Issue(Guid.CreateVersion7(), lifetime: TimeSpan.FromMinutes(-5)));
        (await c.GetAsync("/me-test", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Token_signed_by_other_key_returns_401()
    {
        using var rsa = RSA.Create(2048);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtDefaults.Issuer,
            Audience = JwtDefaults.Audience,
            Claims = new Dictionary<string, object> { ["sub"] = Guid.CreateVersion7().ToString() },
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256),
        });
        var c = WithToken(await Start(), token);
        (await c.GetAsync("/me-test", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Health_is_anonymous()
    {
        var c = await Start();
        (await c.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}

public class AuthClockTests
{
    [Fact]
    public async Task Token_lifetime_is_checked_against_the_app_time_provider()
    {
        var future = new Microsoft.Extensions.Time.Testing.FakeTimeProvider(DateTimeOffset.UtcNow.AddDays(30));
        var c = await TestApp.Start(
            a => a.MapGet("/me-test", () => "ok"),
            services: s => s.AddSingleton<TimeProvider>(future));
        c.DefaultRequestHeaders.Authorization = new("Bearer", McArer.TestSupport.TestJwt.Issue(Guid.CreateVersion7(), now: future.GetUtcNow()));
        (await c.GetAsync("/me-test", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
