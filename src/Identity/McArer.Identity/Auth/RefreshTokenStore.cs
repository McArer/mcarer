using McArer.Identity.Data;
using Microsoft.EntityFrameworkCore;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace McArer.Identity.Auth;

public abstract record RotateResult
{
    public sealed record Ok(Guid UserId, string NewToken) : RotateResult;
    public sealed record Race : RotateResult;
    public sealed record Invalid : RotateResult;
}

public sealed class RefreshTokenStore(IdentityDb db, TimeProvider time)
{
    static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    static readonly TimeSpan RaceWindow = TimeSpan.FromSeconds(30);

    static byte[] Hash(string raw) => SHA256.HashData(Encoding.ASCII.GetBytes(raw));

    RefreshToken NewToken(Guid userId, Guid familyId, DateTimeOffset now, out string raw)
    {
        raw = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        return new() { UserId = userId, FamilyId = familyId, TokenHash = Hash(raw), CreatedAt = now, ExpiresAt = now + Lifetime };
    }

    public async Task<string> IssueAsync(Guid userId, Guid? familyId = null)
    {
        db.RefreshTokens.Add(NewToken(userId, familyId ?? Guid.CreateVersion7(), time.GetUtcNow(), out var raw));
        await db.SaveChangesAsync();
        return raw;
    }

    public async Task<RotateResult> RotateAsync(string rawToken)
    {
        var now = time.GetUtcNow();
        var hash = Hash(rawToken);
        var old = await db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash);
        if (old is null || old.ExpiresAt <= now) return new RotateResult.Invalid();
        if (old.RevokedAt is not null) { await RevokeFamily(old.FamilyId); return new RotateResult.Invalid(); }
        if (old.ReplacedAt is { } at) return await Reused(old, at, now);

        var successor = NewToken(old.UserId, old.FamilyId, now, out var raw);
        await using var tx = await db.Database.BeginTransactionAsync();
        // Atomic claim: a concurrent rotation of the same token blocks on the row lock, then matches 0 rows.
        var claimed = await db.RefreshTokens
            .Where(t => t.Id == old.Id && t.ReplacedAt == null && t.RevokedAt == null
                // a family with any revoked row is dead: closes the window where a revoke overlapped a rotation and missed the successor
                && !db.RefreshTokens.Any(o => o.FamilyId == t.FamilyId && o.RevokedAt != null))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedAt, now).SetProperty(t => t.ReplacedById, successor.Id));
        if (claimed == 0)
        {
            await tx.RollbackAsync();
            var current = await db.RefreshTokens.AsNoTracking().FirstAsync(t => t.Id == old.Id);
            if (current.RevokedAt is null && current.ReplacedAt is { } at2) return await Reused(current, at2, now);
            await RevokeFamily(current.FamilyId);
            return new RotateResult.Invalid();
        }
        db.RefreshTokens.Add(successor);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new RotateResult.Ok(old.UserId, raw);
    }

    async Task<RotateResult> Reused(RefreshToken t, DateTimeOffset replacedAt, DateTimeOffset now)
    {
        if (now - replacedAt <= RaceWindow) return new RotateResult.Race();
        await RevokeFamily(t.FamilyId);
        return new RotateResult.Invalid();
    }

    Task<int> RevokeFamily(Guid familyId)
    {
        var now = time.GetUtcNow();
        return db.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
    }

    public async Task RevokeFamilyOfAsync(string rawToken)
    {
        if (await FamilyOfAsync(rawToken) is { } family) await RevokeFamily(family);
    }

    public Task RevokeAllAsync(Guid userId, Guid? exceptFamilyId = null)
    {
        var now = time.GetUtcNow();
        return db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null && t.FamilyId != exceptFamilyId)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now));
    }

    public async Task<Guid?> FamilyOfAsync(string rawToken)
    {
        var hash = Hash(rawToken);
        return await db.RefreshTokens.Where(t => t.TokenHash == hash).Select(t => (Guid?)t.FamilyId).FirstOrDefaultAsync();
    }

    public Task<int> DeleteExpiredAsync()
    {
        var now = time.GetUtcNow();
        return db.RefreshTokens.Where(t => t.ExpiresAt <= now).ExecuteDeleteAsync();
    }
}
