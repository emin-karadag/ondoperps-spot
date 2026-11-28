using OndoPerps.SpotApi.Internal.Http;
using OndoPerps.SpotApi.Internal.Serialization;
using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.WebSockets;

namespace OndoPerps.SpotApi.Clients;

/// <summary>Spot market configuration and market data.</summary>
/// <remarks>For continuous updates use <see cref="OndoSpotSocketClient"/> instead of polling.</remarks>
public interface ISpotMarketDataClient
{
    /// <summary>
    /// Returns Spot trading pairs (increments, fees, state) and token configuration (<c>GET /v1/markets</c>).
    /// When authenticated, fees and access reflect your account.
    /// </summary>
    Task<SpotMarkets> GetMarketsAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns 24h tickers for all Spot markets (<c>GET /v1/spot/ticker</c>).</summary>
    Task<IReadOnlyList<SpotTicker>> GetTickersAsync(bool includeSparkline = false, CancellationToken cancellationToken = default);

    /// <summary>Returns an order-book snapshot (<c>GET /v1/spot/depth</c>).</summary>
    /// <param name="market">Market identifier, for example <c>SPY-USDC</c>.</param>
    /// <param name="depth">Levels per side, 1–100 (default 10).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<SpotOrderBook> GetOrderBookAsync(string market, int depth = 10, CancellationToken cancellationToken = default);

    /// <summary>Returns one page of public trades (<c>GET /v1/spot/trades</c>).</summary>
    Task<Page<SpotTrade>> GetTradesAsync(string market, int? limit = null, string? cursor = null, CancellationToken cancellationToken = default);

    /// <summary>Enumerates public trades across pages.</summary>
    IAsyncEnumerable<SpotTrade> EnumerateTradesAsync(string market, int? pageSize = null, CancellationToken cancellationToken = default);

    /// <summary>Returns candles (<c>GET /v1/spot/candles</c>, authenticated). Supply <paramref name="startTime"/> or <paramref name="countBack"/>.</summary>
    /// <param name="market">Market identifier.</param>
    /// <param name="resolution">Bar size.</param>
    /// <param name="endTime">Inclusive end time.</param>
    /// <param name="startTime">Start time.</param>
    /// <param name="countBack">Number of bars before <paramref name="endTime"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<IReadOnlyList<SpotCandle>> GetCandlesAsync(string market, CandleResolution resolution, DateTimeOffset endTime, DateTimeOffset? startTime = null, int? countBack = null, CancellationToken cancellationToken = default);

    /// <summary>Returns bars in TradingView UDF format (<c>GET /v1/spot/history</c>, authenticated).</summary>
    Task<SpotPriceHistory> GetPriceHistoryAsync(string symbol, CandleResolution resolution, DateTimeOffset endTime, DateTimeOffset? startTime = null, int? countBack = null, CancellationToken cancellationToken = default);

    /// <summary>Returns symbol metadata in TradingView UDF format (<c>GET /v1/spot/symbol_info</c>, authenticated).</summary>
    Task<SpotSymbolInfo> GetSymbolInfoAsync(CancellationToken cancellationToken = default);
}

internal sealed class SpotMarketDataClient(OndoRestTransport transport) : ISpotMarketDataClient
{
    public async Task<SpotMarkets> GetMarketsAsync(CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(HttpMethod.Get, "v1/markets", null, null, AuthRequirement.Optional, OndoJsonContext.Default.MarketsResponse, cancellationToken).ConfigureAwait(false);
        return new SpotMarkets
        {
            TradingPairs = response?.Spot?.TradingPairs ?? [],
            Tokens = response?.TokenConfig ?? [],
        };
    }

    public async Task<IReadOnlyList<SpotTicker>> GetTickersAsync(bool includeSparkline = false, CancellationToken cancellationToken = default)
    {
        var query = new QueryString().Add("sparkline", includeSparkline ? true : null);
        return await transport.SendAsync(HttpMethod.Get, "v1/spot/ticker", query, null, AuthRequirement.Optional, OndoJsonContext.Default.ListSpotTicker, cancellationToken).ConfigureAwait(false)
            ?? [];
    }

    public async Task<SpotOrderBook> GetOrderBookAsync(string market, int depth = 10, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(market);
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(depth, 100);
        var query = new QueryString().Add("market", market).Add("depth", depth);
        return await transport.SendAsync(HttpMethod.Get, "v1/spot/depth", query, null, AuthRequirement.None, OndoJsonContext.Default.SpotOrderBook, cancellationToken).ConfigureAwait(false)
            ?? new SpotOrderBook { Market = market };
    }

    public Task<Page<SpotTrade>> GetTradesAsync(string market, int? limit = null, string? cursor = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(market);
        Pagination.ValidateLimit(limit);
        var query = new QueryString().Add("market", market).Add("cursor", cursor).Add("limit", limit);
        return transport.GetPageAsync("v1/spot/trades", query, AuthRequirement.None, OndoJsonContext.Default.ListSpotTrade, cancellationToken);
    }

    public IAsyncEnumerable<SpotTrade> EnumerateTradesAsync(string market, int? pageSize = null, CancellationToken cancellationToken = default) =>
        Pagination.EnumerateAsync((cursor, ct) => GetTradesAsync(market, pageSize, cursor, ct), null, cancellationToken);

    public async Task<IReadOnlyList<SpotCandle>> GetCandlesAsync(string market, CandleResolution resolution, DateTimeOffset endTime, DateTimeOffset? startTime = null, int? countBack = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(market);
        var query = BarsQuery("market", market, resolution, endTime, startTime, countBack);
        return await transport.SendAsync(HttpMethod.Get, "v1/spot/candles", query, null, AuthRequirement.Required, OndoJsonContext.Default.ListSpotCandle, cancellationToken).ConfigureAwait(false)
            ?? [];
    }

    public Task<SpotPriceHistory> GetPriceHistoryAsync(string symbol, CandleResolution resolution, DateTimeOffset endTime, DateTimeOffset? startTime = null, int? countBack = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        var query = BarsQuery("symbol", symbol, resolution, endTime, startTime, countBack);
        return transport.SendRawAsync(HttpMethod.Get, "v1/spot/history", query, AuthRequirement.Required, OndoJsonContext.Default.SpotPriceHistory, cancellationToken);
    }

    public Task<SpotSymbolInfo> GetSymbolInfoAsync(CancellationToken cancellationToken = default) =>
        transport.SendRawAsync(HttpMethod.Get, "v1/spot/symbol_info", null, AuthRequirement.Required, OndoJsonContext.Default.SpotSymbolInfo, cancellationToken);

    private static QueryString BarsQuery(string marketParameter, string market, CandleResolution resolution, DateTimeOffset endTime, DateTimeOffset? startTime, int? countBack)
    {
        if (startTime is null && countBack is null)
        {
            throw new ArgumentException("Supply either startTime or countBack.", nameof(startTime));
        }

        if (countBack is < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(countBack), "countBack must be at least 1.");
        }

        return new QueryString()
            .Add(marketParameter, market)
            .Add("resolution", resolution.ToWire())
            .AddUnixSeconds("from", startTime)
            .AddUnixSeconds("to", endTime)
            .Add("countback", countBack);
    }
}
