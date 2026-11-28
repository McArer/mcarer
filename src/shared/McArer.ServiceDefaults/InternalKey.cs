using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace McArer.ServiceDefaults;

public static class InternalKey
{
    public const string HeaderName = "X-Internal-Key";
    public const int MinLength = 32;

    internal static byte[] LoadOrThrow(IConfiguration config)
    {
        var key = config["InternalApiKey"];
        if (key is null || key.Length < MinLength)
            throw new InvalidOperationException("InternalApiKey must be at least 32 characters");
        return Encoding.UTF8.GetBytes(key);
    }

    public static RouteGroupBuilder MapInternal(this WebApplication app)
    {
        var expected = LoadOrThrow(app.Configuration);
        var group = app.MapGroup("/internal").ExcludeFromDescription().AllowAnonymous(); // protected by the key, not a JWT
        group.AddEndpointFilter(async (ctx, next) =>
        {
            var given = Encoding.UTF8.GetBytes(ctx.HttpContext.Request.Headers[HeaderName].ToString());
            return CryptographicOperations.FixedTimeEquals(given, expected)
                ? await next(ctx)
                : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Missing or wrong internal key");
        });
        return group;
    }
}
