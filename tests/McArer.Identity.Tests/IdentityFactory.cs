using McArer.Identity.Auth;
using McArer.Identity.Email;
using McArer.Identity.Tests.Fakes;
using McArer.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace McArer.Identity.Tests;

public class IdentityFactory : ServiceFactory<Program>
{
    readonly string _provider;
    readonly string? _env;
    readonly bool _cleanup;
    public CapturingEmailSender Emails { get; } = new();

    readonly string _privateKeyPath = Path.Combine(Path.GetTempPath(), $"mcarer-test-{Guid.NewGuid():N}.pem");

    public IdentityFactory(string connectionString, string provider = "Log", string? env = null, bool cleanup = false) : base(connectionString)
    {
        _cleanup = cleanup;
        _provider = provider;
        _env = env;
        File.WriteAllText(_privateKeyPath, TestJwt.PrivateKeyPem);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Jwt:PrivateKeyPath", _privateKeyPath);
        builder.UseSetting("Email:Provider", _provider);
        builder.UseSetting("Email:From", "McArer <noreply@test>");
        builder.UseSetting("App:BaseUrl", "https://app.test");
        if (_env is not null) builder.UseEnvironment(_env);
    }

    protected override void ConfigureTestServices(IServiceCollection services)
    {
        // The background cleanup would race with tests that move the clock; only CleanupTests opts in.
        if (!_cleanup)
            foreach (var d in services.Where(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(RefreshTokenCleanup)).ToList())
                services.Remove(d);
        services.RemoveAll<IEmailSender>();
        services.AddSingleton<IEmailSender>(Emails);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) File.Delete(_privateKeyPath);
    }
}
