using System.Net;

namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>
/// Retries <c>GET</c> requests on transient failures (408, 429, 5xx, network errors), honoring <c>Retry-After</c>.
/// Writes (<c>POST</c>, <c>PATCH</c>, <c>PUT</c>, <c>DELETE</c>) are never retried: their outcome must be reconciled first.
/// </summary>
internal sealed class IdempotentRetryHandler : DelegatingHandler
{
    private static readonly TimeSpan BaseDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(30);

    private readonly int _maxRetries;
    private readonly TimeProvider _timeProvider;

    public IdempotentRetryHandler(int maxRetries, TimeProvider timeProvider)
    {
        _maxRetries = maxRetries;
        _timeProvider = timeProvider;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_maxRetries == 0 || (request.Method != HttpMethod.Get && request.Method != HttpMethod.Head))
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        for (var attempt = 0; ; attempt++)
        {
            HttpResponseMessage response;
            try
            {
                response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException or OndoRequestTimeoutException && attempt < _maxRetries)
            {
                await Task.Delay(Backoff(attempt, null), _timeProvider, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (attempt >= _maxRetries || !IsTransient(response.StatusCode))
            {
                return response;
            }

            var retryAfter = RetryAfter(response, _timeProvider);
            if (retryAfter > MaxDelay)
            {
                // The server asked for a longer pause than we are willing to wait: surface it (OndoRateLimitException.RetryAfter).
                return response;
            }

            var delay = Backoff(attempt, retryAfter);
            response.Dispose();
            await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    internal static bool IsTransient(HttpStatusCode status) => status is HttpStatusCode.RequestTimeout
        or HttpStatusCode.TooManyRequests
        or HttpStatusCode.InternalServerError
        or HttpStatusCode.BadGateway
        or HttpStatusCode.ServiceUnavailable
        or HttpStatusCode.GatewayTimeout;

    internal static TimeSpan? RetryAfter(HttpResponseMessage response, TimeProvider? timeProvider = null)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is { } delta)
        {
            return delta;
        }

        if (header?.Date is { } date)
        {
            var wait = date - (timeProvider ?? TimeProvider.System).GetUtcNow();
            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }

        return null;
    }

    private static TimeSpan Backoff(int attempt, TimeSpan? retryAfter)
    {
        if (retryAfter is { } hint)
        {
            return hint;
        }

        var exponential = BaseDelay * Math.Pow(2, attempt);
        var jitter = TimeSpan.FromMilliseconds(Random.Shared.Next(0, 250));
        var delay = exponential + jitter;
        return delay > MaxDelay ? MaxDelay : delay;
    }
}
