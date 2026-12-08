using McArer.Identity.Data;

namespace McArer.Identity.Features.Auth;

public record RegisterRequest(string Email, string Password, string DisplayName);
public record LoginRequest(string Email, string Password);
public record UserDto(Guid Id, string Email, string DisplayName)
{
    public static UserDto From(User u) => new(u.Id, u.Email!, u.DisplayName);
}
public record AuthResponse(string AccessToken, UserDto User);
