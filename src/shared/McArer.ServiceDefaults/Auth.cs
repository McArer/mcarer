using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace McArer.ServiceDefaults;

public static class JwtDefaults
{
    public const string Issuer = "mcarer-identity";
    public const string Audience = "mcarer";
}

public static class Auth
{
    internal static void AddJwtAuth(IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IConfiguration, TimeProvider>((o, config, time) =>
            {
                var skew = TimeSpan.FromSeconds(30);
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = JwtDefaults.Issuer,
                    ValidAudience = JwtDefaults.Audience,
                    IssuerSigningKey = LoadPublicKey(config),
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    NameClaimType = "name",
                    // Check nbf/exp against the injected clock, so tests with a FakeTimeProvider see consistent time.
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = time.GetUtcNow().UtcDateTime;
                        return expires is not null && expires.Value > now - skew && (notBefore is null || notBefore.Value <= now + skew);
                    },
                };
            });
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    internal static RsaSecurityKey LoadPublicKey(IConfiguration config)
    {
        var path = config["Jwt:PublicKeyPath"];
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new InvalidOperationException("Jwt:PublicKeyPath must point to the JWT public key PEM");
        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(path));
        return new RsaSecurityKey(rsa);
    }

    public static Guid UserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue("sub") ?? throw new InvalidOperationException("No sub claim"));
}
