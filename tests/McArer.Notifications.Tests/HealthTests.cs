using McArer.TestSupport;

[assembly: AssemblyFixture(typeof(PostgresFixture))]

namespace McArer.Notifications.Tests;

public class HealthTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Ready_returns_200()
    {
        await using var factory = new ServiceFactory<Program>(await postgres.CreateDatabaseAsync());
        var r = await factory.CreateClient().GetAsync("/health/ready", TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Openapi_document_is_not_served_in_testing()
    {
        await using var factory = new ServiceFactory<Program>(await postgres.CreateDatabaseAsync());
        var client = factory.CreateUserClient(Guid.CreateVersion7());
        var r = await client.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
