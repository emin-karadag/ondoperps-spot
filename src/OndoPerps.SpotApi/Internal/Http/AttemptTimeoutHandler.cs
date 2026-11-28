namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>
/// Enforces <see cref="OndoSpotClientOptions.RequestTimeout"/> per attempt, including reading the response body.
/// It sits inside the rate limiter, so time spent waiting for a rate-limit token or a retry backoff never counts
/// against the request timeout (<see cref="HttpClient.Timeout"/> is set to infinite for that reason).
/// </summary>
internal sealed class AttemptTimeoutHandler(TimeSpan timeout) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (timeout == Timeout.InfiniteTimeSpan)
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        HttpResponseMessage? response = null;
        try
        {
            response = await base.SendAsync(request, timeoutSource.Token).ConfigureAwait(false);
            var streaming = request.Options.TryGetValue(OndoRequestContext.Key, out var context) && context.IsStreaming;
            if (!streaming)
            {
                await response.Content.LoadIntoBufferAsync(timeoutSource.Token).ConfigureAwait(false);
            }

            return response;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested && timeoutSource.IsCancellationRequested)
        {
            response?.Dispose();
            throw new OndoRequestTimeoutException(
                $"Ondo API request {request.Method.Method} {request.RequestUri?.PathAndQuery} timed out after {timeout.TotalSeconds:0.###} s. " +
                "For writes the outcome is unknown: reconcile before retrying.",
                timeout,
                request.Method.Method,
                request.RequestUri?.PathAndQuery,
                ex);
        }
        catch
        {
            response?.Dispose();
            throw;
        }
    }
}
