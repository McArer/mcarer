using McArer.ServiceDefaults;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;

namespace McArer.ServiceDefaults.Tests;

public static class TestApp
{
    public static async Task<HttpClient> Start(Action<WebApplication> map, IDictionary<string, string?>? config = null, Action<IServiceCollection>? services = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        var settings = new Dictionary<string, string?>
        {
            ["InternalApiKey"] = new string('k', 32),
            ["Jwt:PublicKeyPath"] = McArer.TestSupport.TestJwt.PublicKeyPath,
        };
        foreach (var (k, v) in config ?? new Dictionary<string, string?>()) settings[k] = v;
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddServiceDefaults("test");
        services?.Invoke(builder.Services);
        var app = builder.Build();
        app.MapServiceDefaults();
        map(app);
        await app.StartAsync();
        return app.GetTestClient();
    }
}
