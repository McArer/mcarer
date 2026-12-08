using McArer.Identity.Data;
using McArer.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace McArer.Identity.Tests;

public class CleanupTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Cleanup_deletes_expired_tokens_after_a_day()
    {
        var ct = TestContext.Current.CancellationToken;
        var f = new IdentityFactory(await postgres.CreateDatabaseAsync(), cleanup: true);
        _ = f.Server; // migrates and starts the hosted service
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDb>();
        var user = new User { UserName = "ada", NormalizedUserName = "ADA", Email = "ada@x.io", NormalizedEmail = "ADA@X.IO", DisplayName = "ada" };
        db.Users.Add(user);
        var now = f.Time.GetUtcNow();
        db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = [1], FamilyId = Guid.NewGuid(), CreatedAt = now, ExpiresAt = now.AddHours(1) });
        db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = [2], FamilyId = Guid.NewGuid(), CreatedAt = now, ExpiresAt = now.AddYears(10) });
        await db.SaveChangesAsync(ct);

        var deadline = DateTime.UtcNow.AddSeconds(5);
        // Advance in steps: a jump made before the hosted service created its timer would be missed.
        while (await db.RefreshTokens.AsNoTracking().CountAsync(ct) != 1 && DateTime.UtcNow < deadline)
        {
            f.Time.Advance(TimeSpan.FromHours(24));
            await Task.Delay(100, ct);
        }
        (await db.RefreshTokens.AsNoTracking().CountAsync(ct)).ShouldBe(1);
    }
}
