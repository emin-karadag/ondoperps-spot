using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using OndoPerps.SpotApi;
using OndoPerps.SpotApi.Internal;
using OndoPerps.SpotApi.Internal.Http;
using OndoPerps.SpotApi.WebSockets;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Creates Spot clients that share one connection pool and rate limiter, for example one client per end user.</summary>
public interface IOndoSpotClientFactory
{
    /// <summary>Creates a client for the given credentials (or the configured ones when <see langword="null"/>).</summary>
    IOndoSpotClient CreateClient(OndoCredentials? credentials = null);

    /// <summary>Creates a client for an API key created in the Ondo Perps web app.</summary>
    IOndoSpotClient CreateClient(string apiKeyId, string apiSecret);

    /// <summary>Creates a WebSocket client for the given credentials (or the configured ones when <see langword="null"/>).</summary>
    OndoSpotSocketClient CreateSocketClient(OndoCredentials? credentials = null);
}

/// <summary>Dependency injection registration for OndoPerps.SpotApi.</summary>
public static class OndoSpotServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IOndoSpotClient"/> (using the configured credentials) and <see cref="IOndoSpotClientFactory"/>.
    /// </summary>
    /// <returns>The underlying <see cref="IHttpClientBuilder"/>, to add handlers such as a resilience pipeline. Request signing always stays innermost, so every attempt is re-signed.</returns>
    public static IHttpClientBuilder AddOndoPerpsSpot(this IServiceCollection services, Action<OndoSpotClientOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var optionsBuilder = services.AddOptions<OndoSpotClientOptions>();
        if (configure is not null)
        {
            optionsBuilder.Configure(configure);
        }

        optionsBuilder.Validate(
            static o =>
            {
                o.Validate();
                return true;
            },
            "Invalid OndoSpotClientOptions.");
        return AddCore(services);
    }

    /// <summary>Registers the clients with options bound from a configuration section (for example <c>OndoPerps:Spot</c>).</summary>
    public static IHttpClientBuilder AddOndoPerpsSpot(this IServiceCollection services, IConfiguration configuration, Action<OndoSpotClientOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.Configure<OndoSpotClientOptions>(configuration);
        return services.AddOndoPerpsSpot(configure);
    }

    private static IHttpClientBuilder AddCore(IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(sp => new OndoRateLimiter(sp.GetRequiredService<IOptions<OndoSpotClientOptions>>().Value.RateLimit));
        services.TryAddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<OndoSpotClientOptions>>().Value;
            return new OndoClock(sp.GetRequiredService<TimeProvider>(), options.ClockSkew, options.AutoSyncClock);
        });
        services.TryAddSingleton<IOndoSpotClientFactory, OndoSpotClientFactory>();
        services.TryAddTransient(sp => sp.GetRequiredService<IOndoSpotClientFactory>().CreateClient());

        return services.AddHttpClient(OndoHttpPipeline.HttpClientName)
            .ConfigureHttpClient((sp, client) => OndoHttpPipeline.ConfigureClient(client, sp.GetRequiredService<IOptions<OndoSpotClientOptions>>().Value))
            .ConfigurePrimaryHttpMessageHandler(sp => OndoHttpPipeline.CreatePrimaryHandler(sp.GetRequiredService<OndoClock>()))
            .AddHttpMessageHandler(sp => new IdempotentRetryHandler(
                sp.GetRequiredService<IOptions<OndoSpotClientOptions>>().Value.MaxGetRetries,
                sp.GetRequiredService<TimeProvider>()))
            .AddHttpMessageHandler(sp => new ClockSyncRetryHandler(sp.GetRequiredService<OndoClock>()))
            .AddHttpMessageHandler(sp => new OndoRateLimitHandler(sp.GetRequiredService<OndoRateLimiter>()))
            .AddHttpMessageHandler(sp => new AttemptTimeoutHandler(sp.GetRequiredService<IOptions<OndoSpotClientOptions>>().Value.RequestTimeout));
    }

    private sealed class OndoSpotClientFactory(IHttpClientFactory httpClientFactory, IOptions<OndoSpotClientOptions> options, TimeProvider timeProvider, OndoClock clock) : IOndoSpotClientFactory
    {
        public IOndoSpotClient CreateClient(OndoCredentials? credentials = null)
        {
            var value = options.Value;
            var http = httpClientFactory.CreateClient(OndoHttpPipeline.HttpClientName);
            return new OndoSpotClient(http, value, credentials ?? value.ResolveCredentials(), timeProvider, clock, ownedHttp: null, ownedLimiter: null);
        }

        public IOndoSpotClient CreateClient(string apiKeyId, string apiSecret) => CreateClient(new ApiKeyCredentials(apiKeyId, apiSecret));

        public OndoSpotSocketClient CreateSocketClient(OndoCredentials? credentials = null) =>
            new(options.Value, credentials, timeProvider, clock);
    }
}
