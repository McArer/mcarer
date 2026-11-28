using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace McArer.TestSupport;

/// One RSA key per test run; services under test validate against <see cref="PublicKeyPath"/>.
public static class TestJwt
{
    public const string Issuer = "mcarer-identity";
    public const string Audience = "mcarer";

    static readonly RSA Rsa = RSA.Create(2048);

    public static string PrivateKeyPem { get; } = Rsa.ExportRSAPrivateKeyPem();

    public static string PublicKeyPath { get; } = WritePublicKey();

    static string WritePublicKey()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mcarer-test-jwt-{Guid.NewGuid():N}.pem");
        File.WriteAllText(path, Rsa.ExportSubjectPublicKeyInfoPem());
        return path;
    }

    public static string Issue(Guid userId, string displayName = "Test User", TimeSpan? lifetime = null, DateTimeOffset? now = null)
    {
        var at = (now ?? DateTimeOffset.UtcNow).UtcDateTime;
        var expires = at + (lifetime ?? TimeSpan.FromMinutes(15));
        var issuedAt = expires < at ? expires.AddMinutes(-15) : at;
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Claims = new Dictionary<string, object> { ["sub"] = userId.ToString(), ["name"] = displayName },
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = expires,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(Rsa), SecurityAlgorithms.RsaSha256),
        });
    }
}
