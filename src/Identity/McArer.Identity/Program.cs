using FluentValidation;
using McArer.Identity.Auth;
using McArer.Identity.Data;
using McArer.Identity.Email;
using McArer.Identity.Features.Auth;
using McArer.Identity.Features.Internal;
using McArer.Identity.Features.Me;
using McArer.ServiceDefaults;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults("identity");
builder.Services.AddDbContext<IdentityDb>(o => o
    .UseNpgsql(builder.Configuration.GetConnectionString("Default"),
        n => n.MigrationsHistoryTable("__ef_migrations_history", "identity"))
    .UseSnakeCaseNamingConvention());
builder.Services.AddHealthChecks().AddDbContextCheck<IdentityDb>("db", tags: ["ready"]);

builder.Services.AddIdentityCore<User>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireDigit = o.Password.RequireLowercase = o.Password.RequireUppercase = o.Password.RequireNonAlphanumeric = false;
        o.Lockout.MaxFailedAccessAttempts = 10;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<IdentityDb>()
    .AddDefaultTokenProviders();
// shortcut: Data Protection keys are in memory, so a restart voids outstanding reset links (1 hour lifetime); use PersistKeysToDbContext if this bites.
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(1));
builder.Services.AddSingleton<ResetLimits>();
// Explicit: ServiceDefaults scans the entry assembly, which is the test host under WebApplicationFactory.
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddSingleton<AccessTokenIssuer>();
builder.Services.AddScoped<RefreshTokenStore>();
builder.AddEmail();
builder.Services.AddHostedService<RefreshTokenCleanup>();
// Trust X-Forwarded-For only from the Docker network, where Caddy sets it to the real client IP.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    foreach (var n in new[] { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16" })
        o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(n));
});

var app = builder.Build();
EmailSetup.Validate(app.Configuration, app.Environment);
app.Services.GetRequiredService<AccessTokenIssuer>(); // fail at startup if the private key is missing
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<IdentityDb>().Database.Migrate();
app.UseForwardedHeaders(); // before anything that reads the client IP
app.MapServiceDefaults();
app.MapAuth();
app.MapPasswordReset();
app.MapMe();
app.MapInternalEndpoints();
app.Run();

public partial class Program;
