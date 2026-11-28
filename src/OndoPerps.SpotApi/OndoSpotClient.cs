using OndoPerps.SpotApi.Clients;
using OndoPerps.SpotApi.Internal;
using OndoPerps.SpotApi.Internal.Http;
using OndoPerps.SpotApi.WebSockets;

namespace OndoPerps.SpotApi;

/// <summary>Entry point to the Ondo Perps Spot REST API.</summary>
public interface IOndoSpotClient
{
    /// <summary>The credentials used by this client, if any.</summary>
    OndoCredentials? Credentials { get; }

    /// <summary>Public status and health checks.</summary>
    ISystemClient System { get; }

    /// <summary>Account information.</summary>
    IAccountClient Account { get; }

    /// <summary>SIWE challenge relay and JWT management.</summary>
    IAuthClient Auth { get; }

    /// <summary>API key management (requires JWT credentials).</summary>
    IApiKeysClient ApiKeys { get; }

    /// <summary>Spot markets and market data.</summary>
    ISpotMarketDataClient MarketData { get; }

    /// <summary>Spot order placement, amendment, cancellation and history.</summary>
    ISpotTradingClient Trading { get; }

    /// <summary>Spot balances and transfers.</summary>
    ISpotBalancesClient Balances { get; }

    /// <summary>Deposits, withdrawals and the address book.</summary>
    IWalletClient Wallet { get; }

    /// <summary>Sandbox-only demo funding.</summary>
    ISandboxClient Sandbox { get; }

    /// <summary>
    /// Returns a client that uses other credentials but shares this client's connection pool and rate limiter,
    /// for example one client per end user in a multi-user back-end.
    /// </summary>
    IOndoSpotClient WithCredentials(OndoCredentials? credentials);

    /// <summary>Creates a WebSocket client for the same environment and credentials.</summary>
    OndoSpotSocketClient CreateSocketClient();
}

/// <summary>
/// Client for the Ondo Perps Spot REST API. Create one with <see cref="Create(OndoSpotClientOptions?, OndoCredentials?, TimeProvider?)"/>,
/// or register it with <c>services.AddOndoPerpsSpot(...)</c>.
/// </summary>
/// <example>
/// <code>
/// using var client = OndoSpotClient.Create("ondoKeyId_...", "ondoApiSecret_...");
/// var balances = await client.Balances.GetBalancesAsync();
/// var order = await client.Trading.PlaceOrderAsync(
///     PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, size: 1m, price: 500m));
/// </code>
/// </example>
public sealed class OndoSpotClient : IOndoSpotClient, IDisposable
{
    private readonly HttpClient _http;
    private readonly OndoSpotClientOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly OndoClock _clock;
    private readonly IDisposable? _ownedHttp;
    private readonly IDisposable? _ownedLimiter;

    internal OndoSpotClient(HttpClient http, OndoSpotClientOptions options, OndoCredentials? credentials, TimeProvider timeProvider, OndoClock clock, IDisposable? ownedHttp, IDisposable? ownedLimiter)
    {
        _http = http;
        _options = options;
        _timeProvider = timeProvider;
        _clock = clock;
        _ownedHttp = ownedHttp;
        _ownedLimiter = ownedLimiter;
        Credentials = credentials;

        var transport = new OndoRestTransport(http, options, credentials);
        System = new SystemClient(transport);
        var account = new AccountClient(transport);
        Account = account;
        var accounts = new AccountIdResolver(account);
        Auth = new AuthClient(transport);
        ApiKeys = new ApiKeysClient(transport);
        MarketData = new SpotMarketDataClient(transport);
        Trading = new SpotTradingClient(transport);
        Balances = new SpotBalancesClient(transport);
        Wallet = new WalletClient(transport, accounts);
        Sandbox = new SandboxClient(transport, accounts);
    }

    /// <inheritdoc />
    public OndoCredentials? Credentials { get; }

    /// <inheritdoc />
    public ISystemClient System { get; }

    /// <inheritdoc />
    public IAccountClient Account { get; }

    /// <inheritdoc />
    public IAuthClient Auth { get; }

    /// <inheritdoc />
    public IApiKeysClient ApiKeys { get; }

    /// <inheritdoc />
    public ISpotMarketDataClient MarketData { get; }

    /// <inheritdoc />
    public ISpotTradingClient Trading { get; }

    /// <inheritdoc />
    public ISpotBalancesClient Balances { get; }

    /// <inheritdoc />
    public IWalletClient Wallet { get; }

    /// <inheritdoc />
    public ISandboxClient Sandbox { get; }

    /// <summary>
    /// Creates a client with its own connection pool and rate limiter. Dispose it when done.
    /// When <paramref name="credentials"/> is <see langword="null"/>, <see cref="OndoSpotClientOptions.ApiKeyId"/>/<see cref="OndoSpotClientOptions.ApiSecret"/>
    /// or <see cref="OndoSpotClientOptions.JwtToken"/> are used; without any, only public endpoints work.
    /// </summary>
    public static OndoSpotClient Create(OndoSpotClientOptions? options = null, OndoCredentials? credentials = null, TimeProvider? timeProvider = null) =>
        Create(options, credentials, timeProvider, transport: null);

    /// <summary>Creates a client whose innermost transport is replaced (tests use an in-memory handler).</summary>
    internal static OndoSpotClient Create(OndoSpotClientOptions? options, OndoCredentials? credentials, TimeProvider? timeProvider, HttpMessageHandler? transport)
    {
        options ??= new OndoSpotClientOptions();
        options.Validate();
        timeProvider ??= TimeProvider.System;
        var limiter = new OndoRateLimiter(options.RateLimit);
        var clock = new OndoClock(timeProvider, options.ClockSkew, options.AutoSyncClock);
        var http = new HttpClient(OndoHttpPipeline.CreateStandaloneHandler(options, limiter, clock, timeProvider, transport), disposeHandler: true);
        OndoHttpPipeline.ConfigureClient(http, options);
        return new OndoSpotClient(http, options, credentials ?? options.ResolveCredentials(), timeProvider, clock, http, limiter);
    }

    /// <summary>Creates a client authenticated with an API key created in the Ondo Perps web app (Account → API Keys).</summary>
    public static OndoSpotClient Create(string apiKeyId, string apiSecret, OndoEnvironment environment = OndoEnvironment.Production) =>
        Create(new OndoSpotClientOptions { Environment = environment }, new ApiKeyCredentials(apiKeyId, apiSecret));

    /// <inheritdoc cref="IOndoSpotClient.WithCredentials"/>
    /// <remarks>The returned client depends on this instance; do not use it after disposing this client.</remarks>
    public OndoSpotClient WithCredentials(OndoCredentials? credentials) =>
        new(_http, _options, credentials, _timeProvider, _clock, ownedHttp: null, ownedLimiter: null);

    IOndoSpotClient IOndoSpotClient.WithCredentials(OndoCredentials? credentials) => WithCredentials(credentials);

    /// <summary>
    /// The clock offset learned automatically from <c>timestamp_too_far</c> rejections (in addition to <see cref="OndoSpotClientOptions.ClockSkew"/>).
    /// Zero until the server first rejects a timestamp.
    /// </summary>
    public TimeSpan LearnedClockOffset => _clock.LearnedOffset;

    /// <inheritdoc />
    public OndoSpotSocketClient CreateSocketClient() => new(_options, Credentials, _timeProvider, _clock);

    /// <inheritdoc />
    public void Dispose()
    {
        _ownedHttp?.Dispose();
        _ownedLimiter?.Dispose();
    }
}
