using System.Security.Claims;
using McArer.Identity.Auth;
using McArer.Identity.Data;
using McArer.Identity.Features.Auth;
using FluentValidation;
using McArer.ServiceDefaults;
using Microsoft.AspNetCore.Identity;

namespace McArer.Identity.Features.Me;

public record UpdateProfileRequest(string DisplayName);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator() => RuleFor(x => x.DisplayName).ValidDisplayName();
}

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).ValidPassword();
    }
}

public static class MeEndpoints
{
    public static void MapMe(this IEndpointRouteBuilder app)
    {
        app.MapGet("/me", async (ClaimsPrincipal principal, UserManager<User> users) =>
            await users.FindByIdAsync(principal.UserId().ToString()) is { } u
                ? Results.Ok(UserDto.From(u))
                : Results.Unauthorized()).Produces<UserDto>();
        app.MapPatch("/me", UpdateProfile).Validate<UpdateProfileRequest>().Produces<UserDto>();
        app.MapPost("/me/password", ChangePassword).Validate<ChangePasswordRequest>().Produces<AuthResponse>();
    }

    static async Task<IResult> UpdateProfile(UpdateProfileRequest req, ClaimsPrincipal principal, UserManager<User> users)
    {
        if (await users.FindByIdAsync(principal.UserId().ToString()) is not { } user) return Results.Unauthorized();
        user.DisplayName = req.DisplayName.Trim();
        await users.UpdateAsync(user);
        return Results.Ok(UserDto.From(user));
    }

    // The refresh cookie's path (/api/identity/auth) means browsers don't send it here, so every session is
    // revoked and this device gets a fresh one in the response.
    static async Task<IResult> ChangePassword(ChangePasswordRequest req, HttpContext http, ClaimsPrincipal principal,
        UserManager<User> users, AccessTokenIssuer tokens, RefreshTokenStore refresh, TimeProvider time, IConfiguration config)
    {
        if (await users.FindByIdAsync(principal.UserId().ToString()) is not { } user) return Results.Unauthorized();
        if (await users.IsLockedOutAsync(user))
            return Results.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many failed attempts, try again later");
        if (!await users.CheckPasswordAsync(user, req.CurrentPassword))
        {
            await users.AccessFailedAsync(user);
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Current password is wrong", type: "WrongPassword");
        }
        var changed = await users.ChangePasswordAsync(user, req.CurrentPassword, req.NewPassword);
        if (!changed.Succeeded)
            return TypedResults.ValidationProblem(changed.Errors.ToDictionary(e => e.Code, e => new[] { e.Description }));
        await users.ResetAccessFailedCountAsync(user);
        await refresh.RevokeAllAsync(user.Id);
        return await AuthEndpoints.SignIn(http, user, tokens, refresh, time, config);
    }
}
