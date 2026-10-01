using System.Net;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CineMatch.Infrastructure.Providers.Tmdb;

/// <summary>Adds credentials. Bearer (v4 read token) is preferred because it keeps secrets out of URLs.</summary>
internal sealed class TmdbAuthenticationHandler(IOptions<TmdbOptions> options) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!string.IsNullOrWhiteSpace(settings.ReadAccessToken))
        {
            request.Headers.Authorization = new("Bearer", settings.ReadAccessToken);
        }
        else if (!string.IsNullOrWhiteSpace(settings.ApiKey) && request.RequestUri is { } uri)
        {
            var separator = string.IsNullOrEmpty(uri.Query) ? "?" : "&";
            request.RequestUri = new Uri($"{uri}{separator}api_key={Uri.EscapeDataString(settings.ApiKey)}");
        }
        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>Process-wide request budget shared by every TMDB call.</summary>
public sealed class TmdbRateLimiter : IDisposable
{
    public TmdbRateLimiter(IOptions<TmdbOptions> options)
    {
        var perSecond = Math.Max(1, (int)Math.Ceiling(options.Value.RequestsPerSecond));
        Limiter = new TokenBucketRateLimiter(new TokenBucketRateLimiterOptions
        {
            TokenLimit = perSecond,
            TokensPerPeriod = perSecond,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            QueueLimit = 10_000,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true,
        });
    }

    public RateLimiter Limiter { get; }

    public void Dispose() => Limiter.Dispose();
}

/// <summary>
/// Rate limiting + bounded retries: 429 honours Retry-After, 5xx/network/timeouts back off exponentially
/// (0.5s → 1s → 2s … capped at 8s, with jitter). Other 4xx responses are returned immediately.
/// </summary>
internal sealed class TmdbResilienceHandler(
    TmdbRateLimiter rateLimiter,
    IOptions<TmdbOptions> options,
    ILogger<TmdbResilienceHandler> logger,
    Func<TimeSpan, CancellationToken, Task>? delay = null) : DelegatingHandler
{
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromSeconds(8);
    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? Task.Delay;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var maxRetries = Math.Max(0, options.Value.MaxRetries);
        for (var attempt = 0; ; attempt++)
        {
            using (var lease = await rateLimiter.Limiter.AcquireAsync(1, cancellationToken))
            {
                if (!lease.IsAcquired) throw new HttpRequestException("TMDB request budget exhausted.");
            }

            HttpResponseMessage? response = null;
            try
            {
                response = await base.SendAsync(request, cancellationToken);
                if (!IsTransient(response.StatusCode) || attempt >= maxRetries) return response;
            }
            catch (Exception ex) when (IsTransient(ex, cancellationToken) && attempt < maxRetries)
            {
                // fall through to retry
            }

            var wait = RetryDelay(response, attempt);
            logger.LogWarning(
                "TMDB request {Path} failed ({Status}); retry {Attempt}/{MaxRetries} in {DelayMs} ms",
                request.RequestUri?.AbsolutePath, (int?)response?.StatusCode, attempt + 1, maxRetries, (long)wait.TotalMilliseconds);
            response?.Dispose();
            await _delay(wait, cancellationToken);
        }
    }

    private static bool IsTransient(HttpStatusCode status) =>
        status is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout || (int)status >= 500;

    private static bool IsTransient(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested);

    private static TimeSpan RetryDelay(HttpResponseMessage? response, int attempt)
    {
        if (response?.StatusCode == HttpStatusCode.TooManyRequests && response.Headers.RetryAfter is { } retryAfter)
        {
            var hinted = retryAfter.Delta ?? (retryAfter.Date - DateTimeOffset.UtcNow) ?? TimeSpan.Zero;
            if (hinted > TimeSpan.Zero) return hinted < MaxRetryAfter ? hinted : MaxRetryAfter;
        }

        var backoff = TimeSpan.FromMilliseconds(500 * Math.Pow(2, attempt));
        return (backoff < MaxBackoff ? backoff : MaxBackoff) + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250));
    }
}
