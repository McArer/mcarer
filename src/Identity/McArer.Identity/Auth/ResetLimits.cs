using System.Threading.RateLimiting;

namespace McArer.Identity.Auth;

/// <summary>Forgot-password limits: 3 per email and 20 per IP per hour. In memory, which is enough for one instance.</summary>
public sealed class ResetLimits
{
    static PartitionedRateLimiter<string> PerHour(int permits) => PartitionedRateLimiter.Create<string, string>(key =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits, Window = TimeSpan.FromHours(1), QueueLimit = 0,
        }));

    readonly PartitionedRateLimiter<string> _byEmail = PerHour(3);
    readonly PartitionedRateLimiter<string> _byIp = PerHour(20);

    public bool TryTakeEmail(string normalizedEmail) => _byEmail.AttemptAcquire(normalizedEmail).IsAcquired;
    public bool TryTakeIp(string? ip) => _byIp.AttemptAcquire(ip ?? "unknown").IsAcquired;
}
