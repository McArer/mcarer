using Microsoft.AspNetCore.Identity;

namespace McArer.Identity.Data;

public class User : IdentityUser<Guid>
{
    public User() => Id = Guid.CreateVersion7();

    public string DisplayName { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
