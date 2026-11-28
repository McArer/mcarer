using System.Net.Http.Json;
using System.Text.Json;

namespace McArer.ServiceDefaults.Tests;

public record Thing(string Name);

public class ThingValidator : AbstractValidator<Thing>
{
    public ThingValidator() => RuleFor(t => t.Name).Length(1, 50);
}

public class ValidationTests
{
    static Task<HttpClient> Start() => TestApp.Start(a =>
    {
        a.MapPost("/things", (Thing t) => t).Validate<Thing>().AllowAnonymous();
    }, services: s => s.AddSingleton<IValidator<Thing>, ThingValidator>());

    [Fact]
    public async Task Invalid_body_returns_400_with_field_errors()
    {
        var c = await Start();
        var r = await c.PostAsJsonAsync("/things", new { name = "" }, TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var json = await r.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        json.GetProperty("errors").GetProperty("name").GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task Valid_body_passes_through()
    {
        var c = await Start();
        var r = await c.PostAsJsonAsync("/things", new { name = "Milk" }, TestContext.Current.CancellationToken);
        r.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
