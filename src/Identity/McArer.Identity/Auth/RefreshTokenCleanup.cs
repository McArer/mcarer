namespace McArer.Identity.Auth;

public class RefreshTokenCleanup(IServiceScopeFactory scopes, TimeProvider time, ILogger<RefreshTokenCleanup> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(24), time);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var n = await scope.ServiceProvider.GetRequiredService<RefreshTokenStore>().DeleteExpiredAsync();
                    log.LogInformation("Deleted {Count} expired refresh tokens", n);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Refresh token cleanup failed");
                }
            }
        }
        catch (OperationCanceledException) { }
    }
}
