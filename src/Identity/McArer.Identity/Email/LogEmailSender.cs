namespace McArer.Identity.Email;

/// <summary>Local only: writes the reset link to the log instead of sending.</summary>
public sealed class LogEmailSender(ILogger<LogEmailSender> log) : IEmailSender
{
    public Task SendAsync(EmailMessage m, CancellationToken ct)
    {
        log.LogInformation("Email to {To}: {Subject}\n{Text}", m.To, m.Subject, m.Text);
        return Task.CompletedTask;
    }
}
