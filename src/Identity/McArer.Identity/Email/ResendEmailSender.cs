namespace McArer.Identity.Email;

public sealed class ResendEmailSender(HttpClient http, IConfiguration c, ILogger<ResendEmailSender> log) : IEmailSender
{
    public async Task SendAsync(EmailMessage m, CancellationToken ct)
    {
        var key = c["Email:Resend:ApiKey"];
        if (string.IsNullOrWhiteSpace(key)) throw new EmailSendException("Email:Resend:ApiKey is not configured.");
        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails")
        {
            Content = JsonContent.Create(new { from = c["Email:From"], to = new[] { m.To }, subject = m.Subject, text = m.Text, html = m.Html }),
        };
        req.Headers.Authorization = new("Bearer", key);
        using var res = await http.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode)
        {
            log.LogError("Resend returned {Status}", (int)res.StatusCode); // never the body
            throw new EmailSendException($"Resend returned {(int)res.StatusCode}.");
        }
    }
}
