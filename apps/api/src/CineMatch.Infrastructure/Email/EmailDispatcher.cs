using System.Threading.Channels;
using CineMatch.Application.Abstractions;
using CineMatch.Application.Abstractions.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CineMatch.Infrastructure.Email;

/// <summary>Bounded in-memory queue drained by <see cref="EmailDispatcher"/>. When full, the newest message is dropped (and logged).</summary>
public sealed class ChannelEmailOutbox(ILogger<ChannelEmailOutbox> logger, IOperationalSignals? signals = null) : IEmailOutbox
{
    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(256) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public void Enqueue(EmailMessage message)
    {
        if (!_channel.Writer.TryWrite(message))
        {
            signals?.Record(OperationalSignal.EmailFailure);
            logger.LogWarning("E-mail queue is full: a message was dropped");
        }
    }
}

public sealed class EmailDispatcher(
    ChannelEmailOutbox outbox, IServiceScopeFactory scopes, ILogger<EmailDispatcher> logger, IOperationalSignals? signals = null) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in outbox.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IEmailSender>().SendAsync(message, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // The recipient address is personal data: log the failure, not who it was for.
                signals?.Record(OperationalSignal.EmailFailure);
                logger.LogError(ex, "Sending an e-mail failed");
            }
        }
    }
}
