using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using McArer.TestSupport;

namespace McArer.Identity.Tests;

public class InternalTests(PostgresFixture postgres)
{
    static async Task<Guid> Register(HttpClient c, string email, string name)
    {
        var r = await c.PostAsJsonAsync("/auth/register", new { email, password = "password1", displayName = name }, TestContext.Current.CancellationToken);
        var json = JsonNode.Parse(await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!;
        return json["user"]!["id"]!.GetValue<Guid>();
    }

    [Fact]
    public async Task Lookup_returns_known_and_omits_unknown()
    {
        var f = new IdentityFactory(await postgres.CreateDatabaseAsync());
        var ct = TestContext.Current.CancellationToken;
        var dana = await Register(f.CreateClient(), "dana@example.com", "דנה");
        var res = await f.CreateInternalClient().PostAsJsonAsync("/internal/users/lookup", new { ids = new[] { dana, dana, Guid.NewGuid() } }, ct);

        res.StatusCode.ShouldBe(HttpStatusCode.OK);
        var arr = JsonNode.Parse(await res.Content.ReadAsStringAsync(ct))!.AsArray();
        arr.Count.ShouldBe(1);
        arr[0]!["id"]!.GetValue<Guid>().ShouldBe(dana);
        arr[0]!["displayName"]!.GetValue<string>().ShouldBe("דנה");
    }

    [Fact]
    public async Task Lookup_with_no_ids_returns_empty_array()
    {
        var f = new IdentityFactory(await postgres.CreateDatabaseAsync());
        var res = await f.CreateInternalClient().PostAsJsonAsync("/internal/users/lookup", new { ids = Array.Empty<Guid>() }, TestContext.Current.CancellationToken);
        res.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await res.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("[]");
    }

    [Fact]
    public async Task Lookup_requires_internal_key()
    {
        var f = new IdentityFactory(await postgres.CreateDatabaseAsync());
        var ct = TestContext.Current.CancellationToken;
        var none = await f.CreateClient().PostAsJsonAsync("/internal/users/lookup", new { ids = new Guid[0] }, ct);
        none.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var wrong = f.CreateClient();
        wrong.DefaultRequestHeaders.Add("X-Internal-Key", new string('x', 40));
        (await wrong.PostAsJsonAsync("/internal/users/lookup", new { ids = new Guid[0] }, ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Lookup_rejects_more_than_500_ids()
    {
        var f = new IdentityFactory(await postgres.CreateDatabaseAsync());
        var ct = TestContext.Current.CancellationToken;
        var c = f.CreateInternalClient();
        var ok = await c.PostAsJsonAsync("/internal/users/lookup", new { ids = Enumerable.Range(0, 500).Select(_ => Guid.NewGuid()) }, ct);
        ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        var res = await c.PostAsJsonAsync("/internal/users/lookup", new { ids = Enumerable.Range(0, 501).Select(_ => Guid.NewGuid()) }, ct);
        res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
