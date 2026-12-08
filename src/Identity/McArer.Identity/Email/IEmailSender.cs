namespace McArer.Identity.Email;

public sealed record EmailMessage(string To, string Subject, string Text, string Html);

public interface IEmailSender
{
    Task SendAsync(EmailMessage m, CancellationToken ct);
}

public sealed class EmailSendException(string message) : Exception(message);

public static class EmailSetup
{
    /// <summary>Registers the sender named by Email:Provider (Log or Resend, case-insensitive). Validate() fails startup on anything else.</summary>
    public static void AddEmail(this WebApplicationBuilder builder)
    {
        if (string.Equals(builder.Configuration["Email:Provider"], "Resend", StringComparison.OrdinalIgnoreCase))
            builder.Services.AddHttpClient<IEmailSender, ResendEmailSender>();
        else
            builder.Services.AddSingleton<IEmailSender, LogEmailSender>();
    }

    public static void Validate(IConfiguration config, IHostEnvironment env, ILogger? log = null)
    {
        var p = config["Email:Provider"];
        if (!string.Equals(p, "Log", StringComparison.OrdinalIgnoreCase) && !string.Equals(p, "Resend", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Email:Provider must be 'Log' or 'Resend', got '{p}'.");
        if (string.Equals(p, "Log", StringComparison.OrdinalIgnoreCase) && env.IsProduction())
            throw new InvalidOperationException("Email:Provider 'Log' is not allowed in Production (it writes reset links to the log).");
        if (string.IsNullOrWhiteSpace(config["App:BaseUrl"]))
            throw new InvalidOperationException("App:BaseUrl must be set (reset links are built from it).");
        // Warning only: the Resend key arrives in M4.
        if (string.Equals(p, "Resend", StringComparison.OrdinalIgnoreCase)
            && (string.IsNullOrWhiteSpace(config["Email:Resend:ApiKey"]) || string.IsNullOrWhiteSpace(config["Email:From"])))
            log?.LogWarning("Email:Provider is Resend but Email:Resend:ApiKey or Email:From is empty; reset emails will fail to send.");
    }
}
