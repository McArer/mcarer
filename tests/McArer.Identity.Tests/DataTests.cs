using McArer.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace McArer.Identity.Tests;

public class DataTests(PostgresFixture postgres)
{
    static Task<HealthReport> RunReady(IdentityFactory factory) =>
        factory.Services.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(r => r.Tags.Contains("ready"), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Startup_applies_migrations()
    {
        var cs = await postgres.CreateDatabaseAsync();
        await using var factory = new IdentityFactory(cs);
        _ = factory.Server; // starts the host, which migrates

        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync(TestContext.Current.CancellationToken);
        await using var cmd = new NpgsqlCommand(
            "select table_name from information_schema.tables where table_schema = 'identity'", conn);
        var tables = new List<string>();
        await using var reader = await cmd.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken)) tables.Add(reader.GetString(0));

        tables.ShouldContain("users");
        tables.ShouldContain("refresh_tokens");
        tables.ShouldContain("__ef_migrations_history");
    }

    [Fact]
    public async Task Ready_checks_database()
    {
        await using var factory = new IdentityFactory(await postgres.CreateDatabaseAsync());
        (await factory.CreateClient().GetAsync("/health/ready", TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        var report = await RunReady(factory);
        report.Status.ShouldBe(HealthStatus.Healthy);
        report.Entries.ShouldContainKey("db");
    }
}
