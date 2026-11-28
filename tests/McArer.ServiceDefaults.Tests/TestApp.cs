using McArer.ServiceDefaults;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;

namespace McArer.ServiceDefaults.Tests;

public static class TestApp
{
    public static async Task<HttpClient> Start(Action<WebApplication> map, IDictionary<string, string?>? config = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        if (config is not null) builder.Configuration.AddInMemoryCollection(config);
        builder.AddServiceDefaults("test");
        var app = builder.Build();
        app.MapServiceDefaults();
        map(app);
        await app.StartAsync();
        return app.GetTestClient();
    }
}
