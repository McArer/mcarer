using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace McArer.TestSupport;

public static class ServiceFactory
{
    public const string InternalKey = "test-internal-key-0123456789abcdef";
}

public class ServiceFactory<TProgram>(string connectionString) : WebApplicationFactory<TProgram> where TProgram : class
{
    public FakeTimeProvider Time { get; } = new(DateTimeOffset.Parse("2026-12-01T07:00:00Z"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseEnvironment: the factory default is Development, which would turn OpenAPI on.
        builder.UseEnvironment("Testing");
        // UseSetting (not ConfigureAppConfiguration) so values are visible while Program.cs runs.
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Jwt:PublicKeyPath", TestJwt.PublicKeyPath);
        builder.UseSetting("InternalApiKey", ServiceFactory.InternalKey);
        builder.UseSetting("Logging:Directory", "");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            ConfigureTestServices(services);
        });
    }

    protected virtual void ConfigureTestServices(IServiceCollection services) { }

    public HttpClient CreateUserClient(Guid userId, string name = "Test User")
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwt.Issue(userId, name, now: Time.GetUtcNow()));
        return client;
    }

    public HttpClient CreateInternalClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Internal-Key", ServiceFactory.InternalKey);
        return client;
    }
}
