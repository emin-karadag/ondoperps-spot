namespace OndoPerps.SpotApi;

/// <summary>Options for <see cref="OndoSpotClient"/> and <see cref="WebSockets.OndoSpotSocketClient"/>.</summary>
/// <remarks>
/// Options can be bound from configuration (default section <c>OndoPerps:Spot</c>).
/// Keep <see cref="ApiSecret"/> out of source control: use user secrets, environment variables or a secret store.
/// </remarks>
public sealed class OndoSpotClientOptions
{
    /// <summary>Default configuration section name: <c>OndoPerps:Spot</c>.</summary>
    public const string DefaultSectionName = "OndoPerps:Spot";

    /// <summary>The environment to connect to. Defaults to <see cref="OndoEnvironment.Production"/>.</summary>
    public OndoEnvironment Environment { get; set; } = OndoEnvironment.Production;

    /// <summary>Overrides the REST base address derived from <see cref="Environment"/>. Must use HTTPS.</summary>
    public Uri? RestBaseAddress { get; set; }

    /// <summary>Overrides the WebSocket address derived from <see cref="Environment"/>. Must use WSS.</summary>
    public Uri? WebSocketAddress { get; set; }

    /// <summary>API key ID (<c>ondoKeyId_…</c>) used when no credentials are passed explicitly.</summary>
    public string? ApiKeyId { get; set; }

    /// <summary>API secret (<c>ondoApiSecret_…</c>) used together with <see cref="ApiKeyId"/>.</summary>
    public string? ApiSecret { get; set; }

    /// <summary>A fixed JWT used when no API key is configured and no credentials are passed explicitly.</summary>
    public string? JwtToken { get; set; }

    /// <summary>
    /// Timeout for each REST attempt, including reading the response body. Time spent waiting for the client-side rate limiter
    /// or between retries is not counted (use a <see cref="CancellationToken"/> to bound the total). Defaults to 15 seconds.
    /// </summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Offset added to the local clock when creating <c>ONDO-TIMESTAMP</c> values.
    /// The server accepts timestamps at most 10 seconds behind or 1 second ahead of its own clock.
    /// </summary>
    public TimeSpan ClockSkew { get; set; } = TimeSpan.Zero;

    /// <summary>
    /// When <see langword="true"/> (the default), a request rejected with <c>timestamp_too_far</c> teaches the client the
    /// offset between the local and server clocks, and the request is re-signed and sent once more. This also applies to
    /// writes, because the server rejects such a request before acting on it. The learned offset is shared by all clients
    /// of the same connection pool and is added to <see cref="ClockSkew"/>.
    /// </summary>
    public bool AutoSyncClock { get; set; } = true;

    /// <summary>Maximum automatic retries for idempotent <c>GET</c> requests (429, 408 and 5xx). Writes are never retried. Defaults to 2.</summary>
    public int MaxGetRetries { get; set; } = 2;

    /// <summary>
    /// When <see langword="true"/>, a placement or amend that the server rejects with a redirect to its <c>/delayed</c> path
    /// is re-signed and sent once to that path. Defaults to <see langword="false"/>; you can also call the <c>…DelayedAsync</c> methods directly.
    /// </summary>
    public bool AutoFollowDelayedPath { get; set; }

    /// <summary>Client-side REST rate limiting.</summary>
    public OndoRateLimitOptions RateLimit { get; set; } = new();

    /// <summary>Interval between application-level <c>ping</c> heartbeats. The server closes idle connections after 180 seconds. Defaults to 15 seconds.</summary>
    public TimeSpan WebSocketPingInterval { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>How long to wait for a <c>loggedIn</c>, <c>subscribed</c> or <c>unsubscribed</c> reply. Defaults to 10 seconds.</summary>
    public TimeSpan WebSocketResponseTimeout { get; set; } = TimeSpan.FromSeconds(10);

    internal Uri ResolveRestBaseAddress()
    {
        var uri = RestBaseAddress ?? (Environment == OndoEnvironment.Sandbox ? OndoEndpoints.SandboxRest : OndoEndpoints.ProductionRest);
        if (!uri.IsAbsoluteUri || !(uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
        {
            throw new InvalidOperationException($"{nameof(RestBaseAddress)} must be an absolute HTTPS URI.");
        }

        return uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");
    }

    internal Uri ResolveWebSocketAddress()
    {
        var uri = WebSocketAddress ?? (Environment == OndoEnvironment.Sandbox ? OndoEndpoints.SandboxWebSocket : OndoEndpoints.ProductionWebSocket);
        if (!uri.IsAbsoluteUri || !(uri.Scheme == Uri.UriSchemeWss || (uri.Scheme == Uri.UriSchemeWs && uri.IsLoopback)))
        {
            throw new InvalidOperationException($"{nameof(WebSocketAddress)} must be an absolute WSS URI.");
        }

        return uri;
    }

    internal OndoCredentials? ResolveCredentials()
    {
        if (!string.IsNullOrWhiteSpace(ApiKeyId) || !string.IsNullOrWhiteSpace(ApiSecret))
        {
            if (string.IsNullOrWhiteSpace(ApiKeyId) || string.IsNullOrWhiteSpace(ApiSecret))
            {
                throw new InvalidOperationException($"Both {nameof(ApiKeyId)} and {nameof(ApiSecret)} must be set.");
            }

            return new ApiKeyCredentials(ApiKeyId, ApiSecret);
        }

        if (string.IsNullOrWhiteSpace(JwtToken))
        {
            return null;
        }

        OndoCredentials jwt = JwtCredentials.FromToken(JwtToken);
        return jwt;
    }

    internal void Validate()
    {
        _ = ResolveRestBaseAddress();
        _ = ResolveWebSocketAddress();
        if (RequestTimeout <= TimeSpan.Zero && RequestTimeout != Timeout.InfiniteTimeSpan)
        {
            throw new InvalidOperationException($"{nameof(RequestTimeout)} must be positive.");
        }

        if (WebSocketPingInterval <= TimeSpan.Zero || WebSocketResponseTimeout <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("WebSocket intervals must be positive.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(MaxGetRetries);
        (RateLimit ?? throw new InvalidOperationException($"{nameof(RateLimit)} is required.")).Validate();
    }
}

/// <summary>Client-side token-bucket rate limiting for REST requests, partitioned per API key.</summary>
/// <remarks>
/// Ondo Perps limits API usage to 1 request per second by default; higher limits are granted on request.
/// If your limit was raised, increase <see cref="PermitsPerSecond"/> and <see cref="Burst"/>, or disable limiting.
/// </remarks>
public sealed class OndoRateLimitOptions
{
    /// <summary>Whether client-side limiting is enabled. Defaults to <see langword="true"/>.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Tokens added per second. Defaults to 1.</summary>
    public int PermitsPerSecond { get; set; } = 1;

    /// <summary>Maximum tokens that can accumulate (burst size). Defaults to 1.</summary>
    public int Burst { get; set; } = 1;

    /// <summary>Maximum requests waiting for a token per partition before new requests fail fast. Defaults to 100.</summary>
    public int QueueLimit { get; set; } = 100;

    internal void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(PermitsPerSecond, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(Burst, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(QueueLimit);
    }
}
