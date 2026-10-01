using System.Threading.Channels;

namespace CineMatch.Infrastructure.Recommendations;

/// <summary>
/// Bounded, non-blocking hand-off from a request to a background worker: <see cref="TryEnqueue"/> returns immediately and says
/// "no" when the queue is full, so a slow database can never slow a recommendation response down.
/// </summary>
public sealed class WorkQueue<T>(int capacity)
{
    private readonly Channel<T> _channel = Channel.CreateBounded<T>(new BoundedChannelOptions(Math.Max(1, capacity))
    {
        FullMode = BoundedChannelFullMode.Wait, // TryWrite then reports a full queue instead of silently dropping
        SingleReader = true,
        SingleWriter = false,
    });

    public bool TryEnqueue(T item) => _channel.Writer.TryWrite(item);

    public ChannelReader<T> Reader => _channel.Reader;

    public int Count => _channel.Reader.Count;
}
