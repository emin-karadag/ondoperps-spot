using System.Net;
using System.Net.Http.Headers;
using System.Reflection;

namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>Builds the HTTP handler chain: retry (GET only) → clock-sync resend → rate limit → attempt timeout → signing → sockets (no redirects).</summary>
internal static class OndoHttpPipeline
{
    internal const string HttpClientName = "OndoPerps.SpotApi";

    internal static readonly ProductInfoHeaderValue UserAgent = new(
        "OndoPerps.SpotApi",
        typeof(OndoHttpPipeline).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "1.0.0");

    /// <summary>The innermost handler: signs every attempt and never follows redirects (a followed redirect would reuse the signature).</summary>
    public static HttpMessageHandler CreatePrimaryHandler(OndoClock clock, HttpMessageHandler? transport = null) =>
        new OndoSigningHandler(clock) { InnerHandler = transport ?? CreateSocketsHandler() };

    public static SocketsHttpHandler CreateSocketsHandler() => new()
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    };

    /// <summary>
    /// Creates the complete chain for clients created without dependency injection:
    /// retry (GET only) → clock-sync resend → rate limit → per-attempt timeout → signing → transport.
    /// </summary>
    public static HttpMessageHandler CreateStandaloneHandler(OndoSpotClientOptions options, OndoRateLimiter limiter, OndoClock clock, TimeProvider timeProvider, HttpMessageHandler? transport = null) =>
        new IdempotentRetryHandler(options.MaxGetRetries, timeProvider)
        {
            InnerHandler = new ClockSyncRetryHandler(clock)
            {
                InnerHandler = new OndoRateLimitHandler(limiter)
                {
                    InnerHandler = new AttemptTimeoutHandler(options.RequestTimeout)
                    {
                        InnerHandler = CreatePrimaryHandler(clock, transport),
                    },
                },
            },
        };

    public static void ConfigureClient(HttpClient client, OndoSpotClientOptions options)
    {
        // RequestTimeout is enforced per attempt by AttemptTimeoutHandler. HttpClient.Timeout would also count
        // rate-limiter queueing and retry backoff, so it is disabled.
        _ = options;
        client.Timeout = Timeout.InfiniteTimeSpan;
        if (!client.DefaultRequestHeaders.UserAgent.Contains(UserAgent))
        {
            client.DefaultRequestHeaders.UserAgent.Add(UserAgent);
        }
    }
}
