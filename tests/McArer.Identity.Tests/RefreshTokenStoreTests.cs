using McArer.Identity.Auth;
using McArer.Identity.Data;
using McArer.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text;

namespace McArer.Identity.Tests;

public class RefreshTokenStoreTests(PostgresFixture postgres)
{
    sealed record Ctx(IdentityFactory Factory, Guid UserId);

    async Task<Ctx> Setup()
    {
        var factory = new IdentityFactory(await postgres.CreateDatabaseAsync());
        _ = factory.Server; // migrates
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDb>();
        var user = await NewUser(db, "ada");
        return new(factory, user);
    }

    static async Task<Guid> NewUser(IdentityDb db, string name)
    {
        var u = new User { UserName = name, NormalizedUserName = name.ToUpperInvariant(), Email = $"{name}@x.io", NormalizedEmail = $"{name}@X.IO", DisplayName = name };
        db.Users.Add(u);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return u.Id;
    }

    static T Get<T>(IServiceScope s) where T : notnull => s.ServiceProvider.GetRequiredService<T>();

    [Fact]
    public async Task Rotate_returns_new_token_for_same_user()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        var raw = await store.IssueAsync(c.UserId);

        var ok = (await store.RotateAsync(raw)).ShouldBeOfType<RotateResult.Ok>();
        ok.UserId.ShouldBe(c.UserId);
        ok.NewToken.ShouldNotBe(raw);
        (await store.FamilyOfAsync(ok.NewToken)).ShouldBe(await store.FamilyOfAsync(raw));
    }

    [Fact]
    public async Task Rotated_token_reused_within_30s_is_race_and_family_survives()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        var raw = await store.IssueAsync(c.UserId);
        var ok = (RotateResult.Ok)await store.RotateAsync(raw);

        c.Factory.Time.Advance(TimeSpan.FromSeconds(30));
        (await store.RotateAsync(raw)).ShouldBeOfType<RotateResult.Race>();
        (await store.RotateAsync(ok.NewToken)).ShouldBeOfType<RotateResult.Ok>();
    }

    [Fact]
    public async Task Rotated_token_reused_after_30s_revokes_family()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        var raw = await store.IssueAsync(c.UserId);
        var ok = (RotateResult.Ok)await store.RotateAsync(raw);

        c.Factory.Time.Advance(TimeSpan.FromSeconds(31));
        (await store.RotateAsync(raw)).ShouldBeOfType<RotateResult.Invalid>();
        (await store.RotateAsync(ok.NewToken)).ShouldBeOfType<RotateResult.Invalid>();
    }

    [Fact]
    public async Task Parallel_rotations_of_same_token_yield_one_ok_and_one_race()
    {
        var c = await Setup();
        string raw;
        using (var s = c.Factory.Services.CreateScope()) raw = await Get<RefreshTokenStore>(s).IssueAsync(c.UserId);

        for (var i = 0; i < 5; i++)
        {
            using var s1 = c.Factory.Services.CreateScope();
            using var s2 = c.Factory.Services.CreateScope();
            var gate = new TaskCompletionSource();
            async Task<RotateResult> Go(IServiceScope s) { await gate.Task; return await Get<RefreshTokenStore>(s).RotateAsync(raw); }
            var t1 = Task.Run(() => Go(s1));
            var t2 = Task.Run(() => Go(s2));
            gate.SetResult();
            var results = await Task.WhenAll(t1, t2);

            results.Count(r => r is RotateResult.Ok).ShouldBe(1);
            results.Count(r => r is RotateResult.Race).ShouldBe(1);
            var ok = results.OfType<RotateResult.Ok>().Single();
            using var s3 = c.Factory.Services.CreateScope();
            var db = Get<IdentityDb>(s3);
            (await db.RefreshTokens.CountAsync(t => t.RevokedAt != null, TestContext.Current.CancellationToken)).ShouldBe(0);
            (await db.RefreshTokens.CountAsync(t => t.ReplacedAt == null && t.RevokedAt == null && t.FamilyId == db.RefreshTokens.Where(x => x.TokenHash == System.Security.Cryptography.SHA256.HashData(Encoding.ASCII.GetBytes(ok.NewToken))).Select(x => x.FamilyId).First(), TestContext.Current.CancellationToken)).ShouldBe(1);
            raw = ok.NewToken; // next round rotates the successor
            c.Factory.Time.Advance(TimeSpan.FromMinutes(1));
        }
    }

    [Fact]
    public async Task Successor_surviving_a_overlapping_revoke_cannot_rotate_and_ends_revoked()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        var db = Get<IdentityDb>(s);
        var raw = await store.IssueAsync(c.UserId);
        var live = ((RotateResult.Ok)await store.RotateAsync(raw)).NewToken;
        // simulate the race outcome: revoke the family's rows except the live successor
        await db.RefreshTokens.Where(t => t.ReplacedAt != null).ExecuteUpdateAsync(u => u.SetProperty(t => t.RevokedAt, c.Factory.Time.GetUtcNow()), TestContext.Current.CancellationToken);

        (await store.RotateAsync(live)).ShouldBeOfType<RotateResult.Invalid>();
        (await db.RefreshTokens.AsNoTracking().CountAsync(t => t.RevokedAt == null, TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    [Fact]
    public async Task Revoked_token_revokes_whole_family()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        var db = Get<IdentityDb>(s);
        var raw = await store.IssueAsync(c.UserId);
        var live = ((RotateResult.Ok)await store.RotateAsync(raw)).NewToken;
        await db.RefreshTokens.Where(t => t.ReplacedAt != null).ExecuteUpdateAsync(u => u.SetProperty(t => t.RevokedAt, c.Factory.Time.GetUtcNow()), TestContext.Current.CancellationToken);

        (await store.RotateAsync(raw)).ShouldBeOfType<RotateResult.Invalid>();
        (await db.RefreshTokens.AsNoTracking().CountAsync(t => t.RevokedAt == null, TestContext.Current.CancellationToken)).ShouldBe(0);
    }

    [Fact]
    public async Task Expired_token_is_invalid()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        var raw = await store.IssueAsync(c.UserId);
        c.Factory.Time.Advance(TimeSpan.FromDays(30) + TimeSpan.FromSeconds(1));
        (await store.RotateAsync(raw)).ShouldBeOfType<RotateResult.Invalid>();
    }

    [Fact]
    public async Task Unknown_token_is_invalid_and_logout_of_it_is_noop()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        (await store.RotateAsync("nope")).ShouldBeOfType<RotateResult.Invalid>();
        await store.RevokeFamilyOfAsync("nope");
        (await store.FamilyOfAsync("nope")).ShouldBeNull();
    }

    [Fact]
    public async Task Revoke_family_of_kills_that_family_only()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        var a = await store.IssueAsync(c.UserId);
        var b = await store.IssueAsync(c.UserId);
        await store.RevokeFamilyOfAsync(a);
        (await store.RotateAsync(a)).ShouldBeOfType<RotateResult.Invalid>();
        (await store.RotateAsync(b)).ShouldBeOfType<RotateResult.Ok>();
    }

    [Fact]
    public async Task Revoke_all_except_family_keeps_current_session()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        var a = await store.IssueAsync(c.UserId);
        var b = await store.IssueAsync(c.UserId);
        await store.RevokeAllAsync(c.UserId, await store.FamilyOfAsync(a));
        (await store.RotateAsync(b)).ShouldBeOfType<RotateResult.Invalid>();
        (await store.RotateAsync(a)).ShouldBeOfType<RotateResult.Ok>();

        await store.RevokeAllAsync(c.UserId);
        (await store.RotateAsync(a)).ShouldBeOfType<RotateResult.Invalid>();
    }

    [Fact]
    public async Task Only_hash_is_stored()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var raw = await Get<RefreshTokenStore>(s).IssueAsync(c.UserId);
        var rows = await Get<IdentityDb>(s).RefreshTokens.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
        rows.ShouldNotBeEmpty();
        var rawBytes = Encoding.ASCII.GetBytes(raw);
        foreach (var r in rows) { r.TokenHash.Length.ShouldBe(32); r.TokenHash.SequenceEqual(rawBytes).ShouldBeFalse(); }
    }

    [Fact]
    public async Task Delete_expired_removes_only_expired()
    {
        var c = await Setup();
        using var s = c.Factory.Services.CreateScope();
        var store = Get<RefreshTokenStore>(s);
        var old = await store.IssueAsync(c.UserId);
        c.Factory.Time.Advance(TimeSpan.FromDays(20));
        var fresh = await store.IssueAsync(c.UserId);
        c.Factory.Time.Advance(TimeSpan.FromDays(11));

        // The hosted cleanup also fires on the 24 h time jumps, so it may have deleted the row first.
        (await store.DeleteExpiredAsync()).ShouldBeLessThanOrEqualTo(1);
        (await store.FamilyOfAsync(old)).ShouldBeNull();
        (await store.FamilyOfAsync(fresh)).ShouldNotBeNull();
    }
}
