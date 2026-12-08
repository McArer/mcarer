using McArer.Identity.Email;

namespace McArer.Identity.Tests.Fakes;

public sealed class CapturingEmailSender : IEmailSender
{
    public List<EmailMessage> Sent { get; } = [];

    public Task SendAsync(EmailMessage m, CancellationToken ct)
    {
        lock (Sent) Sent.Add(m);
        return Task.CompletedTask;
    }
}
