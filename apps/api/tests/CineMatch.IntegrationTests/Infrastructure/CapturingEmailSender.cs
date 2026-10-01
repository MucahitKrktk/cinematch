using System.Collections.Concurrent;
using CineMatch.Application.Abstractions.Email;

namespace CineMatch.IntegrationTests.Infrastructure;

/// <summary>Stands in for SMTP: keeps every message the dispatcher delivers so tests can read the reset link.</summary>
public sealed class CapturingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public IReadOnlyList<EmailMessage> To(string address) => _sent.Where(m => m.To == address).ToList();

    /// <summary>The outbox is asynchronous: waits until <paramref name="count"/> messages for the address have arrived.</summary>
    public async Task<IReadOnlyList<EmailMessage>> WaitForAsync(string address, int count = 1)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            var messages = To(address);
            if (messages.Count >= count) return messages;
            await Task.Delay(25);
        }
        throw new TimeoutException($"Expected {count} e-mail(s) for {address}, got {To(address).Count}.");
    }
}
