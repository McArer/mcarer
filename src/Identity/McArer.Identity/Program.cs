using McArer.Identity.Auth;
using McArer.Identity.Data;
using McArer.ServiceDefaults;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults("identity");
builder.Services.AddDbContext<IdentityDb>(o => o
    .UseNpgsql(builder.Configuration.GetConnectionString("Default"),
        n => n.MigrationsHistoryTable("__ef_migrations_history", "identity"))
    .UseSnakeCaseNamingConvention());
builder.Services.AddHealthChecks().AddDbContextCheck<IdentityDb>("db", tags: ["ready"]);

builder.Services.AddSingleton<AccessTokenIssuer>();
builder.Services.AddScoped<RefreshTokenStore>();

var app = builder.Build();
app.Services.GetRequiredService<AccessTokenIssuer>(); // fail at startup if the private key is missing
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<IdentityDb>().Database.Migrate();
app.MapServiceDefaults();
app.Run();

public partial class Program;
