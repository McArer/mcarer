using System.Security.Cryptography;
using McArer.Identity.Data;
using McArer.ServiceDefaults;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace McArer.Identity.Auth;

public sealed class AccessTokenIssuer
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    readonly SigningCredentials _credentials;
    readonly TimeProvider _time;
    readonly JsonWebTokenHandler _handler = new();

    public AccessTokenIssuer(IConfiguration config, TimeProvider time)
    {
        _time = time;
        var path = config["Jwt:PrivateKeyPath"];
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            throw new InvalidOperationException("Jwt:PrivateKeyPath must point to the JWT private key PEM");
        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(path));
        _credentials = new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256);
    }

    public string Issue(User user)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        return _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = JwtDefaults.Issuer,
            Audience = JwtDefaults.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + Lifetime,
            SigningCredentials = _credentials,
            Claims = new Dictionary<string, object> { ["sub"] = user.Id.ToString(), ["name"] = user.DisplayName },
        });
    }
}
