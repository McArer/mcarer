using System.Reflection;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Formatting.Compact;

namespace McArer.ServiceDefaults;

public static class ServiceDefaultsExtensions
{
    public const string ReadyTag = "ready";

    public static WebApplicationBuilder AddServiceDefaults(this WebApplicationBuilder builder, string serviceName)
    {
        var logDirectory = builder.Configuration["Logging:Directory"];
        builder.Services.AddSerilog((services, log) =>
        {
            log.ReadFrom.Configuration(builder.Configuration)
               .Enrich.FromLogContext()
               .Enrich.WithProperty("Service", serviceName)
               .WriteTo.Console(new CompactJsonFormatter());
            if (!string.IsNullOrWhiteSpace(logDirectory))
                log.WriteTo.File(new CompactJsonFormatter(), Path.Combine(logDirectory, $"{serviceName}-.log"),
                    rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14);
        });

        builder.Services.AddProblemDetails();
        builder.Services.AddHealthChecks();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddOpenApi();
        Auth.AddJwtAuth(builder.Services);
        // ApplicationName is the service's assembly, also under WebApplicationFactory where the entry assembly is the test host.
        builder.Services.AddValidatorsFromAssembly(Assembly.Load(builder.Environment.ApplicationName));
        return builder;
    }

    public static WebApplication MapServiceDefaults(this WebApplication app)
    {
        // Validated after Build() so test-factory config overrides are visible.
        InternalKey.LoadOrThrow(app.Configuration);
        Auth.LoadPublicKey(app.Configuration);

        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains(ReadyTag) }).AllowAnonymous();

        if (app.Configuration.GetValue<bool>("OpenApi:Enabled"))
            app.MapOpenApi().AllowAnonymous();
        return app;
    }
}
