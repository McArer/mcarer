using McArer.Identity.Auth;
using McArer.Identity.Data;
using McArer.ServiceDefaults;
using McArer.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace McArer.Identity.Tests;

public class AccessTokenIssuerTests
{
    static readonly User Ada = new() { DisplayName = "Ada" };

    static (AccessTokenIssuer Issuer, FakeTimeProvider Time) Create()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mcarer-test-{Guid.NewGuid():N}.pem");
        File.WriteAllText(path, TestJwt.PrivateKeyPem);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:PrivateKeyPath"] = path }).Build();
        var time = new FakeTimeProvider(DateTimeOffset.Parse("2026-12-01T07:00:00Z"));
        return (new AccessTokenIssuer(config, time), time);
    }

    [Fact]
    public void Token_has_sub_name_iss_aud()
    {
        var jwt = new JsonWebToken(Create().Issuer.Issue(Ada));
        jwt.Subject.ShouldBe(Ada.Id.ToString());
        jwt.GetClaim("name").Value.ShouldBe("Ada");
        jwt.Issuer.ShouldBe(JwtDefaults.Issuer);
        jwt.Audiences.ShouldContain(JwtDefaults.Audience);
    }

    [Fact]
    public void Token_expires_after_15_minutes()
    {
        var jwt = new JsonWebToken(Create().Issuer.Issue(Ada));
        (new DateTimeOffset(jwt.ValidTo) - new DateTimeOffset(jwt.ValidFrom)).ShouldBe(TimeSpan.FromSeconds(900));
        jwt.GetPayloadValue<long>("exp").ShouldBe(jwt.GetPayloadValue<long>("iat") + 900);
    }

    [Fact]
    public async Task Token_validates_with_public_key()
    {
        var (issuer, time) = Create();
        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(TestJwt.PublicKeyPath));
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(issuer.Issue(Ada), new TokenValidationParameters
        {
            ValidIssuer = JwtDefaults.Issuer,
            ValidAudience = JwtDefaults.Audience,
            IssuerSigningKey = new RsaSecurityKey(rsa),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            LifetimeValidator = (nbf, exp, _, _) => nbf <= time.GetUtcNow().UtcDateTime && exp > time.GetUtcNow().UtcDateTime,
        });
        result.IsValid.ShouldBeTrue(result.Exception?.Message);
    }

    [Fact]
    public void Missing_key_path_fails_clearly()
    {
        var config = new ConfigurationBuilder().Build();
        Should.Throw<InvalidOperationException>(() => new AccessTokenIssuer(config, TimeProvider.System))
            .Message.ShouldContain("Jwt:PrivateKeyPath");
    }
}
