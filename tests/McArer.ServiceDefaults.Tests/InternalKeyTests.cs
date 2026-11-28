namespace McArer.ServiceDefaults.Tests;

public class InternalKeyTests
{
    static readonly string Key = new('k', 32);

    static Task<HttpClient> StartWithPing() =>
        TestApp.Start(a => a.MapInternal().MapGet("/ping", () => "pong"), new Dictionary<string, string?> { ["InternalApiKey"] = Key });

    [Fact]
    public async Task Internal_route_without_header_returns_401()
    {
        var c = await StartWithPing();
        (await c.GetAsync("/internal/ping", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Internal_route_with_wrong_key_returns_401()
    {
        var c = await StartWithPing();
        c.DefaultRequestHeaders.Add(InternalKey.HeaderName, new string('x', 32));
        (await c.GetAsync("/internal/ping", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Internal_route_with_right_key_returns_200()
    {
        var c = await StartWithPing();
        c.DefaultRequestHeaders.Add(InternalKey.HeaderName, Key);
        var r = await c.GetAsync("/internal/ping", TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe("pong");
    }

    [Fact]
    public async Task Startup_fails_when_internal_key_is_short()
    {
        var ex = await Should.ThrowAsync<InvalidOperationException>(() =>
            TestApp.Start(_ => { }, new Dictionary<string, string?> { ["InternalApiKey"] = "short" }));
        ex.Message.ShouldBe("InternalApiKey must be at least 32 characters");
    }
}
