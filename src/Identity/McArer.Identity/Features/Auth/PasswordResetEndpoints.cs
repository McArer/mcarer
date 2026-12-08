using FluentValidation;
using McArer.Identity.Auth;
using McArer.Identity.Data;
using McArer.Identity.Email;
using McArer.ServiceDefaults;
using Microsoft.AspNetCore.Identity;
using System.Text.Json;

namespace McArer.Identity.Features.Auth;

public record ForgotPasswordRequest(string Email);
public record ResetPasswordRequest(string Email, string Token, string NewPassword);

public class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() => RuleFor(x => x.Email).Must(RegisterRequestValidator.IsEmail).WithMessage("Enter a valid email address");
}

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty();
        RuleFor(x => x.Token).NotEmpty();
        RuleFor(x => x.NewPassword).ValidPassword();
    }
}

public static class PasswordResetEndpoints
{
    public static void MapPasswordReset(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/auth").AllowAnonymous();
        g.MapPost("/forgot-password", Forgot); // validated inside, after the IP limiter
        g.MapPost("/reset-password", Reset).Validate<ResetPasswordRequest>();
    }

    static async Task<IResult> Forgot(ForgotPasswordRequest req, HttpContext http, IValidator<ForgotPasswordRequest> validator,
        ResetLimits limits, UserManager<User> users, IEmailSender email, IConfiguration config, ILogger<ResetLimits> log)
    {
        if (!limits.TryTakeIp(http.Connection.RemoteIpAddress?.ToString()))
        {
            log.LogWarning("Forgot-password rate limit hit for {ClientIp}", http.Connection.RemoteIpAddress);
            return Results.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too many requests, try again later");
        }

        var shape = await validator.ValidateAsync(req, http.RequestAborted);
        if (!shape.IsValid)
            return TypedResults.ValidationProblem(shape.Errors.GroupBy(e => JsonNamingPolicy.CamelCase.ConvertName(e.PropertyName))
                .ToDictionary(x => x.Key, x => x.Select(e => e.ErrorMessage).ToArray()));

        var address = req.Email.Trim();
        var allowed = limits.TryTakeEmail(address.ToUpperInvariant());
        var user = await users.FindByEmailAsync(address);
        if (user is null || !allowed) return TypedResults.Accepted((string?)null);

        try
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var link = $"{config["App:BaseUrl"]!.TrimEnd('/')}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
            await email.SendAsync(ResetEmail.Build(user.Email!, link, Language(http)), http.RequestAborted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A 500 here would tell the caller the account exists.
            log.LogError(ex, "Sending the reset email failed");
        }
        return TypedResults.Accepted((string?)null);
    }

    static async Task<IResult> Reset(ResetPasswordRequest req, UserManager<User> users, RefreshTokenStore refresh)
    {
        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user is null) return InvalidToken();
        var result = await users.ResetPasswordAsync(user, req.Token, req.NewPassword);
        if (!result.Succeeded) return InvalidToken();
        await users.ResetAccessFailedCountAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        await refresh.RevokeAllAsync(user.Id);
        return TypedResults.NoContent();
    }

    static IResult InvalidToken() =>
        Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The reset link is invalid or has expired", type: "InvalidResetToken");

    static string Language(HttpContext http)
    {
        var best = http.Request.GetTypedHeaders().AcceptLanguage.OrderByDescending(l => l.Quality ?? 1).FirstOrDefault()?.Value.Value;
        return best is not null && (best.StartsWith("he", StringComparison.OrdinalIgnoreCase) || best.StartsWith("iw", StringComparison.OrdinalIgnoreCase)) ? "he" : "en";
    }
}
