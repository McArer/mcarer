using System.Security.Claims;
using McArer.Identity.Data;
using McArer.Identity.Features.Auth;
using McArer.ServiceDefaults;
using Microsoft.AspNetCore.Identity;

namespace McArer.Identity.Features.Me;

public static class MeEndpoints
{
    public static void MapMe(this IEndpointRouteBuilder app) =>
        app.MapGet("/me", async (ClaimsPrincipal principal, UserManager<User> users) =>
            await users.FindByIdAsync(principal.UserId().ToString()) is { } u
                ? Results.Ok(UserDto.From(u))
                : Results.Unauthorized());
}
