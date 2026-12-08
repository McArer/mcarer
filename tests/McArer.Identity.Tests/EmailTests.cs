using System.Text.Json.Nodes;
using McArer.Identity.Email;
using McArer.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace McArer.Identity.Tests;

public class EmailTests(PostgresFixture postgres)
{
    const string Link = "https://app.test/reset-password?email=a%2Bb%40x.com&token=t%2F1&x=<y>";

    [Theory]
    [InlineData("he", "איפוס סיסמה ל-McArer", "dir=\"rtl\"")]
    [InlineData("en", "Reset your McArer password", "<html")]
    public void Reset_email_he_and_en_contain_link(string lang, string subject, string htmlMarker)
    {
        var m = ResetEmail.Build("a@x.com", Link, lang);
        m.To.ShouldBe("a@x.com");
        m.Subject.ShouldBe(subject);
        m.Text.ShouldContain(Link);
        m.Html.ShouldContain(htmlMarker);
        m.Html.ShouldContain("&lt;y&gt;"); // link is HTML-escaped
        m.Html.ShouldNotContain("<y>");
        (lang == "he" ? m.Text.Contains("שעה") : m.Text.Contains("one hour")).ShouldBeTrue();
    }

    sealed class Handler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Request;
        public string? Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Request = r;
            Body = await r.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(status) { Content = new StringContent("SECRET-BODY") };
        }
    }

    sealed class ListLogger : ILogger<ResendEmailSender>
    {
        public List<string> Lines = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel l) => true;
        public void Log<TState>(LogLevel l, EventId e, TState s, Exception? ex, Func<TState, Exception?, string> f) => Lines.Add(f(s, ex));
    }

    static IConfiguration Config(string? key = "key-123") => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Email:From"] = "McArer <noreply@x.com>",
        ["Email:Resend:ApiKey"] = key,
    }).Build();

    [Fact]
    public async Task Resend_sender_posts_expected_json()
    {
        var h = new Handler(HttpStatusCode.OK);
        var sender = new ResendEmailSender(new HttpClient(h), Config(), new ListLogger());
        await sender.SendAsync(new EmailMessage("a@x.com", "S", "T", "<p>H</p>"), TestContext.Current.CancellationToken);

        h.Request!.Method.ShouldBe(HttpMethod.Post);
        h.Request.RequestUri!.ToString().ShouldBe("https://api.resend.com/emails");
        h.Request.Headers.Authorization!.ToString().ShouldBe("Bearer key-123");
        var j = JsonNode.Parse(h.Body!)!;
        j["from"]!.ToString().ShouldBe("McArer <noreply@x.com>");
        j["to"]![0]!.ToString().ShouldBe("a@x.com");
        j["subject"]!.ToString().ShouldBe("S");
        j["text"]!.ToString().ShouldBe("T");
        j["html"]!.ToString().ShouldBe("<p>H</p>");
    }

    [Fact]
    public async Task Resend_sender_throws_on_500_without_logging_body()
    {
        var log = new ListLogger();
        var sender = new ResendEmailSender(new HttpClient(new Handler(HttpStatusCode.InternalServerError)), Config(), log);
        await Should.ThrowAsync<EmailSendException>(() =>
            sender.SendAsync(new EmailMessage("a@x.com", "S", "T", "H"), TestContext.Current.CancellationToken));
        log.Lines.ShouldContain(l => l.Contains("500"));
        log.Lines.ShouldNotContain(l => l.Contains("SECRET-BODY") || l.Contains("key-123"));
    }

    [Fact]
    public async Task Resend_sender_throws_without_api_key()
    {
        var sender = new ResendEmailSender(new HttpClient(new Handler(HttpStatusCode.OK)), Config(null), new ListLogger());
        await Should.ThrowAsync<EmailSendException>(() =>
            sender.SendAsync(new EmailMessage("a@x.com", "S", "T", "H"), TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("Bogus", "Testing")]
    [InlineData("", "Testing")]
    [InlineData("Log", "Production")]
    public async Task Startup_fails_on_bad_provider(string provider, string env)
    {
        using var f = new IdentityFactory(await postgres.CreateDatabaseAsync(), provider, env);
        var ex = Should.Throw<Exception>(() => f.CreateClient());
        ex.ToString().ShouldContain("Email:Provider");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Validate_fails_without_base_url(string? baseUrl)
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Email:Provider"] = "Log", ["App:BaseUrl"] = baseUrl,
        }).Build();
        var env = new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = "Development" };
        Should.Throw<InvalidOperationException>(() => EmailSetup.Validate(cfg, env)).Message.ShouldContain("App:BaseUrl");
    }
}
