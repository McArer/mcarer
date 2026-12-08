using McArer.Identity.Auth;
using McArer.Identity.Data;
using McArer.ServiceDefaults;
using Microsoft.AspNetCore.Identity;

namespace McArer.Identity.Features.Auth;

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/auth").AllowAnonymous();
        g.MapPost("/register", Register).Validate<RegisterRequest>();
        g.MapPost("/login", Login).Validate<LoginRequest>();
    }

    static async Task<IResult> Register(RegisterRequest req, HttpContext http, UserManager<User> users,
        AccessTokenIssuer tokens, RefreshTokenStore refresh, TimeProvider time, IConfiguration config)
    {
        var email = req.Email.Trim();
        var user = new User { UserName = email, Email = email, DisplayName = req.DisplayName.Trim(), CreatedAt = time.GetUtcNow() };
        var created = await users.CreateAsync(user, req.Password);
        if (!created.Succeeded)
        {
            if (created.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
                return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Email already registered", type: "EmailTaken");
            return TypedResults.ValidationProblem(created.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
        }
        return await SignIn(http, user, tokens, refresh, time, config);
    }

    static async Task<IResult> Login(LoginRequest req, HttpContext http, UserManager<User> users,
        AccessTokenIssuer tokens, RefreshTokenStore refresh, TimeProvider time, IConfiguration config)
    {
        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user is null)
        {
            users.PasswordHasher.HashPassword(null!, req.Password); // comparable work, so timing doesn't reveal unknown emails
            return WrongCredentials();
        }
        if (await users.IsLockedOutAsync(user))
            return Results.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many failed attempts, try again later");
        if (!await users.CheckPasswordAsync(user, req.Password))
        {
            await users.AccessFailedAsync(user);
            return WrongCredentials();
        }
        await users.ResetAccessFailedCountAsync(user);
        return await SignIn(http, user, tokens, refresh, time, config);
    }

    static IResult WrongCredentials() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Wrong email or password");

    static async Task<IResult> SignIn(HttpContext http, User user, AccessTokenIssuer tokens, RefreshTokenStore refresh, TimeProvider time, IConfiguration config)
    {
        var raw = await refresh.IssueAsync(user.Id);
        RefreshCookie.Set(http.Response, raw, config.GetValue("Auth:CookiePath", "/api/identity/auth")!,
            time.GetUtcNow() + RefreshCookie.MaxAge);
        return TypedResults.Ok(new AuthResponse(tokens.Issue(user), UserDto.From(user)));
    }
}
