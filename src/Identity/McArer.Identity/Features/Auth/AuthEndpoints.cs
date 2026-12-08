using McArer.Identity.Auth;
using McArer.Identity.Data;
using McArer.ServiceDefaults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace McArer.Identity.Features.Auth;

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/auth").AllowAnonymous();
        g.MapPost("/register", Register).Validate<RegisterRequest>().Produces<AuthResponse>();
        g.MapPost("/login", Login).Validate<LoginRequest>().Produces<AuthResponse>();
        g.MapPost("/refresh", Refresh).Produces<AuthResponse>();
        g.MapPost("/logout", Logout).Produces(StatusCodes.Status204NoContent);
    }

    static async Task<IResult> Register(RegisterRequest req, HttpContext http, UserManager<User> users,
        AccessTokenIssuer tokens, RefreshTokenStore refresh, TimeProvider time, IConfiguration config)
    {
        var email = req.Email.Trim();
        var user = new User { UserName = email, Email = email, DisplayName = req.DisplayName.Trim(), CreatedAt = time.GetUtcNow() };
        IdentityResult created;
        try { created = await users.CreateAsync(user, req.Password); }
        catch (DbUpdateException e) when (IsEmailTaken(e)) { return EmailTaken(); }
        if (!created.Succeeded)
        {
            if (created.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
                return EmailTaken();
            return TypedResults.ValidationProblem(created.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
        }
        return await SignIn(http, user, tokens, refresh, time, config);
    }

    static IResult EmailTaken() =>
        Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Email already registered", type: "EmailTaken");

    // A concurrent registration of the same email loses at the unique index instead of in UserManager's check.
    public static bool IsEmailTaken(DbUpdateException e) =>
        e.InnerException is Npgsql.PostgresException { SqlState: "23505", ConstraintName: "ix_users_normalized_email" };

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

    internal static string CookiePath(IConfiguration config) => config.GetValue("Auth:CookiePath", "/api/identity/auth")!;

    static async Task<IResult> Refresh(HttpContext http, UserManager<User> users, AccessTokenIssuer tokens,
        RefreshTokenStore refresh, TimeProvider time, IConfiguration config)
    {
        var path = CookiePath(config);
        var raw = RefreshCookie.Read(http.Request);
        var result = raw is null ? new RotateResult.Invalid() : await refresh.RotateAsync(raw);
        switch (result)
        {
            case RotateResult.Ok ok when await users.FindByIdAsync(ok.UserId.ToString()) is { } user:
                RefreshCookie.Set(http.Response, ok.NewToken, path, time.GetUtcNow() + RefreshCookie.MaxAge);
                return TypedResults.Ok(new AuthResponse(tokens.Issue(user), UserDto.From(user)));
            case RotateResult.Race:
                // Cookie untouched: the winning request already delivered the new one.
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Refresh already in progress, retry", type: "RefreshRace");
            default:
                RefreshCookie.Clear(http.Response, path);
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Session expired");
        }
    }

    static async Task<IResult> Logout(HttpContext http, RefreshTokenStore refresh, IConfiguration config)
    {
        if (RefreshCookie.Read(http.Request) is { } raw) await refresh.RevokeFamilyOfAsync(raw);
        RefreshCookie.Clear(http.Response, CookiePath(config));
        return TypedResults.NoContent();
    }

    static IResult WrongCredentials() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Wrong email or password");

    internal static async Task<IResult> SignIn(HttpContext http, User user, AccessTokenIssuer tokens, RefreshTokenStore refresh, TimeProvider time, IConfiguration config)
    {
        var raw = await refresh.IssueAsync(user.Id);
        RefreshCookie.Set(http.Response, raw, CookiePath(config),
            time.GetUtcNow() + RefreshCookie.MaxAge);
        return TypedResults.Ok(new AuthResponse(tokens.Issue(user), UserDto.From(user)));
    }
}
