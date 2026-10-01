namespace CineMatch.Application.Abstractions.Email;

public sealed record EmailMessage(string To, string Subject, string TextBody);

/// <summary>Transport (SMTP, or a console writer in development).</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// Hands a message to a background dispatcher and returns immediately, so request latency (and with it, whether a
/// message was sent at all) never depends on the mail server. Delivery failures are logged, never surfaced to the caller.
/// </summary>
public interface IEmailOutbox
{
    void Enqueue(EmailMessage message);
}
