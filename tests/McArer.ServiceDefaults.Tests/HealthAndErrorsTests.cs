namespace McArer.ServiceDefaults.Tests;

public class HealthAndErrorsTests
{
    [Fact]
    public async Task Live_returns_200()
    {
        var c = await TestApp.Start(_ => { });
        (await c.GetAsync("/health/live", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Ready_returns_200_when_no_checks()
    {
        var c = await TestApp.Start(_ => { });
        (await c.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Unhandled_exception_returns_problem_details_500()
    {
        var c = await TestApp.Start(a => a.MapGet("/boom", string () => throw new InvalidOperationException("secret")).AllowAnonymous());
        var r = await c.GetAsync("/boom", TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        r.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("secret");
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details_404()
    {
        var c = await TestApp.Start(_ => { });
        // The fallback auth policy answers 401 before routing can say 404, so send a token.
        c.DefaultRequestHeaders.Authorization = new("Bearer", McArer.TestSupport.TestJwt.Issue(Guid.CreateVersion7()));
        var r = await c.GetAsync("/nope", TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        r.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }
}
