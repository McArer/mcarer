using System.ComponentModel.DataAnnotations;
using FluentValidation;

namespace McArer.Identity.Features.Auth;

public static class SharedRules
{
    public static IRuleBuilderOptions<T, string> ValidPassword<T>(this IRuleBuilder<T, string> r) => r.NotEmpty().MinimumLength(8).MaximumLength(128);

    public static IRuleBuilderOptions<T, string> ValidDisplayName<T>(this IRuleBuilder<T, string> r) =>
        r.Must(n => n?.Trim() is { Length: > 0 and <= 50 }).WithMessage("Display name must be 1 to 50 characters");
}

public class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).Must(IsEmail).WithMessage("Enter a valid email address");
        RuleFor(x => x.Password).ValidPassword();
        RuleFor(x => x.DisplayName).ValidDisplayName();
    }

    public static bool IsEmail(string? e) => e?.Trim() is { Length: > 0 and <= 254 } t && new EmailAddressAttribute().IsValid(t);
}

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty();
        RuleFor(x => x.Password).NotEmpty();
    }
}
