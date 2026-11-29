using McArer.TestSupport;
using Npgsql;

[assembly: AssemblyFixture(typeof(PostgresFixture))]

namespace McArer.ServiceDefaults.Tests;

public class PostgresFixtureTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Created_database_accepts_connections()
    {
        await using var conn = new NpgsqlConnection(await postgres.CreateDatabaseAsync());
        await conn.OpenAsync(TestContext.Current.CancellationToken);
        await using var cmd = new NpgsqlCommand("SELECT 1", conn);
        (await cmd.ExecuteScalarAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
    }
}
