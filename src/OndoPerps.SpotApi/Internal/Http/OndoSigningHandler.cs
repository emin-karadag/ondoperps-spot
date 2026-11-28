using System.Net.Http.Headers;

namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>
/// Adds authentication to each attempt of a request. It is the innermost handler (it wraps the primary handler),
/// so every retry added by any outer handler gets a fresh timestamp and signature over the exact bytes sent.
/// </summary>
internal sealed class OndoSigningHandler : DelegatingHandler
{
    internal const string KeyIdHeader = "ONDO-KEY-ID";
    internal const string TimestampHeader = "ONDO-TIMESTAMP";
    internal const string SignatureHeader = "ONDO-SIGN";

    private readonly OndoClock _clock;

    public OndoSigningHandler(OndoClock clock)
    {
        _clock = clock;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove(KeyIdHeader);
        request.Headers.Remove(TimestampHeader);
        request.Headers.Remove(SignatureHeader);
        request.Headers.Authorization = null;

        if (request.Options.TryGetValue(OndoRequestContext.Key, out var context) && context.Credentials is { } credentials)
        {
            switch (credentials)
            {
                case ApiKeyCredentials key:
                    var body = request.Content is null
                        ? []
                        : await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                    var timestamp = _clock.Timestamp();
                    var pathAndQuery = request.RequestUri?.PathAndQuery
                        ?? throw new InvalidOperationException("Request URI is required.");
                    var signature = OndoSigner.SignRest(key.Secret, timestamp, request.Method.Method, pathAndQuery, body);
                    request.Headers.TryAddWithoutValidation(KeyIdHeader, key.KeyId);
                    request.Headers.TryAddWithoutValidation(TimestampHeader, timestamp);
                    request.Headers.TryAddWithoutValidation(SignatureHeader, signature);
                    break;

                case JwtCredentials jwt:
                    var token = await jwt.TokenProvider.GetTokenAsync(cancellationToken).ConfigureAwait(false);
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    break;
            }
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
