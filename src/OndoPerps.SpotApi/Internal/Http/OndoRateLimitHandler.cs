namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>Waits for a token from the shared <see cref="OndoRateLimiter"/> before each attempt.</summary>
internal sealed class OndoRateLimitHandler : DelegatingHandler
{
    private readonly OndoRateLimiter _limiter;

    public OndoRateLimitHandler(OndoRateLimiter limiter)
    {
        _limiter = limiter;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!_limiter.IsEnabled)
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        var partition = request.Options.TryGetValue(OndoRequestContext.Key, out var context)
            ? context.RateLimitPartition
            : OndoRequestContext.PublicPartition;

        using var lease = await _limiter.AcquireAsync(partition, cancellationToken).ConfigureAwait(false);
        if (!lease.IsAcquired)
        {
            throw new OndoRateLimitException(
                "The client-side rate limiter queue is full. Reduce request concurrency or raise OndoRateLimitOptions.",
                statusCode: null,
                errorCode: OndoErrorCodes.TooManyRequests,
                errorMessage: null,
                requestMethod: request.Method.Method,
                requestPath: request.RequestUri?.PathAndQuery,
                responseBody: null,
                retryAfter: null,
                isClientSide: true);
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
