using System.Net;

namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>
/// When the server rejects an HMAC-signed request with <c>timestamp_too_far</c>, learns the clock offset from the response
/// and sends the request once more. It sits outside the rate limiter, so the resend waits for a token like any other
/// request, and the inner signing handler re-signs it with the corrected timestamp. Resending is safe for writes too:
/// the server rejected the request during authentication, before acting on it.
/// </summary>
internal sealed class ClockSyncRetryHandler(OndoClock clock) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!clock.AutoSync
            || response.StatusCode != HttpStatusCode.Unauthorized
            || !request.Options.TryGetValue(OndoRequestContext.Key, out var context)
            || context.Credentials is not { } credentials
            || credentials.Value is not ApiKeyCredentials)
        {
            return response;
        }

        await response.Content.LoadIntoBufferAsync(cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!OndoClock.IsTimestampRejection(body) || !clock.TryLearn(body, response.Headers.Date))
        {
            return response;
        }

        response.Dispose();
        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
