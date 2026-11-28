using System.Text.Json.Serialization;

namespace OndoPerps.SpotApi.Models;

/// <summary>24-hour ticker for a Spot market.</summary>
public sealed record SpotTicker
{
    /// <summary>Market identifier.</summary>
    [JsonPropertyName("market")]
    public string Market { get; init; } = string.Empty;

    /// <summary>Whether the market is disabled (disabled markets can appear in the list).</summary>
    [JsonPropertyName("disabled")]
    public bool Disabled { get; init; }

    /// <summary>Base currency.</summary>
    [JsonPropertyName("baseCurrency")]
    public string? BaseCurrency { get; init; }

    /// <summary>Quote currency.</summary>
    [JsonPropertyName("quoteCurrency")]
    public string? QuoteCurrency { get; init; }

    /// <summary>Last trade price.</summary>
    [JsonPropertyName("lastPrice")]
    public decimal? LastPrice { get; init; }

    /// <summary>Best bid.</summary>
    [JsonPropertyName("bid")]
    public decimal? Bid { get; init; }

    /// <summary>Best ask.</summary>
    [JsonPropertyName("ask")]
    public decimal? Ask { get; init; }

    /// <summary>24h volume in base units.</summary>
    [JsonPropertyName("baseVolume")]
    public decimal? BaseVolume { get; init; }

    /// <summary>24h volume in quote units.</summary>
    [JsonPropertyName("quoteVolume")]
    public decimal? QuoteVolume { get; init; }

    /// <summary>24h high.</summary>
    [JsonPropertyName("high")]
    public decimal? High { get; init; }

    /// <summary>24h low.</summary>
    [JsonPropertyName("low")]
    public decimal? Low { get; init; }

    /// <summary>24h price change in percent.</summary>
    [JsonPropertyName("priceChangePercent")]
    public decimal? PriceChangePercent { get; init; }

    /// <summary>Base asset UCID.</summary>
    [JsonPropertyName("baseUCID")]
    public long? BaseUcid { get; init; }

    /// <summary>Quote asset UCID.</summary>
    [JsonPropertyName("quoteUCID")]
    public long? QuoteUcid { get; init; }

    /// <summary>Recent prices when requested with <c>sparkline=true</c>.</summary>
    [JsonPropertyName("sparkline")]
    public SpotSparkline? Sparkline { get; init; }
}

/// <summary>Sparkline prices for a ticker.</summary>
public sealed record SpotSparkline
{
    /// <summary>Prices, oldest first.</summary>
    [JsonPropertyName("price")]
    public IReadOnlyList<decimal> Prices { get; init => field = value ?? []; } = [];
}

/// <summary>An order-book snapshot. Replace stored state with each snapshot; sizes are absolute, not deltas.</summary>
public sealed record SpotOrderBook
{
    /// <summary>Market identifier.</summary>
    [JsonPropertyName("market")]
    public string Market { get; init; } = string.Empty;

    /// <summary>Snapshot time.</summary>
    [JsonPropertyName("time")]
    public DateTimeOffset Time { get; init; }

    /// <summary>Bids, best (highest) first. Empty when there is no liquidity.</summary>
    [JsonPropertyName("bids")]
    public IReadOnlyList<BookLevel> Bids { get; init => field = value ?? []; } = [];

    /// <summary>Asks, best (lowest) first. Empty when there is no liquidity.</summary>
    [JsonPropertyName("asks")]
    public IReadOnlyList<BookLevel> Asks { get; init => field = value ?? []; } = [];

    /// <summary>Price grouping increment, when the snapshot is grouped.</summary>
    [JsonPropertyName("depthLevels")]
    public string? DepthLevels { get; init; }
}

/// <summary>A public trade.</summary>
public sealed record SpotTrade
{
    /// <summary>Trade ID.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>Market identifier.</summary>
    [JsonPropertyName("market")]
    public string Market { get; init; } = string.Empty;

    /// <summary>Price.</summary>
    [JsonPropertyName("price")]
    public decimal Price { get; init; }

    /// <summary>Size in base units.</summary>
    [JsonPropertyName("size")]
    public decimal Size { get; init; }

    /// <summary>Cost in quote units.</summary>
    [JsonPropertyName("cost")]
    public decimal Cost { get; init; }

    /// <summary>The taker's side.</summary>
    [JsonPropertyName("aggressor_side")]
    public OrderSide AggressorSide { get; init; }

    /// <summary>Trade time.</summary>
    [JsonPropertyName("time")]
    public DateTimeOffset Time { get; init; }
}

/// <summary>REST candle resolutions.</summary>
public enum CandleResolution
{
    /// <summary>1 minute (<c>1</c>).</summary>
    OneMinute,

    /// <summary>5 minutes (<c>5</c>).</summary>
    FiveMinutes,

    /// <summary>15 minutes (<c>15</c>).</summary>
    FifteenMinutes,

    /// <summary>1 hour (<c>60</c>).</summary>
    OneHour,

    /// <summary>4 hours (<c>240</c>).</summary>
    FourHours,

    /// <summary>1 day (<c>1D</c>).</summary>
    OneDay,

    /// <summary>1 week (<c>1W</c>).</summary>
    OneWeek,
}

/// <summary>An OHLCV candle.</summary>
public sealed record SpotCandle
{
    /// <summary>Bar start time.</summary>
    [JsonPropertyName("startTime")]
    public DateTimeOffset StartTime { get; init; }

    /// <summary>Open.</summary>
    [JsonPropertyName("open")]
    public decimal Open { get; init; }

    /// <summary>High.</summary>
    [JsonPropertyName("high")]
    public decimal High { get; init; }

    /// <summary>Low.</summary>
    [JsonPropertyName("low")]
    public decimal Low { get; init; }

    /// <summary>Close.</summary>
    [JsonPropertyName("close")]
    public decimal Close { get; init; }

    /// <summary>Volume in base units.</summary>
    [JsonPropertyName("volume")]
    public decimal Volume { get; init; }
}

/// <summary>Price history in TradingView UDF format (parallel arrays).</summary>
public sealed record SpotPriceHistory
{
    /// <summary>Status: <c>ok</c> or <c>no_data</c>.</summary>
    [JsonPropertyName("s")]
    public string Status { get; init; } = string.Empty;

    /// <summary>Bar times (Unix seconds).</summary>
    [JsonPropertyName("t")]
    public IReadOnlyList<long> Times { get; init => field = value ?? []; } = [];

    /// <summary>Open prices.</summary>
    [JsonPropertyName("o")]
    public IReadOnlyList<decimal> Open { get; init => field = value ?? []; } = [];

    /// <summary>High prices.</summary>
    [JsonPropertyName("h")]
    public IReadOnlyList<decimal> High { get; init => field = value ?? []; } = [];

    /// <summary>Low prices.</summary>
    [JsonPropertyName("l")]
    public IReadOnlyList<decimal> Low { get; init => field = value ?? []; } = [];

    /// <summary>Close prices.</summary>
    [JsonPropertyName("c")]
    public IReadOnlyList<decimal> Close { get; init => field = value ?? []; } = [];

    /// <summary>Volumes.</summary>
    [JsonPropertyName("v")]
    public IReadOnlyList<decimal> Volume { get; init => field = value ?? []; } = [];

    /// <summary>Error message, if any.</summary>
    [JsonPropertyName("errmsg")]
    public string? ErrorMessage { get; init; }

    /// <summary>Next available bar time when <see cref="Status"/> is <c>no_data</c>.</summary>
    [JsonPropertyName("nextTime")]
    public long? NextTime { get; init; }
}

/// <summary>Symbol metadata in TradingView UDF format.</summary>
public sealed record SpotSymbolInfo
{
    /// <summary>Status.</summary>
    [JsonPropertyName("s")]
    public string? Status { get; init; }

#pragma warning disable CS1591 // UDF fields mirror the TradingView specification.
    [JsonPropertyName("symbol")]
    public IReadOnlyList<string> Symbol { get; init => field = value ?? []; } = [];

    [JsonPropertyName("description")]
    public IReadOnlyList<string> Description { get; init => field = value ?? []; } = [];

    [JsonPropertyName("ticker")]
    public IReadOnlyList<string> Ticker { get; init => field = value ?? []; } = [];

    [JsonPropertyName("currency")]
    public IReadOnlyList<string> Currency { get; init => field = value ?? []; } = [];

    [JsonPropertyName("base-currency")]
    public IReadOnlyList<string> BaseCurrency { get; init => field = value ?? []; } = [];

    [JsonPropertyName("type")]
    public IReadOnlyList<string> Type { get; init => field = value ?? []; } = [];

    [JsonPropertyName("session-regular")]
    public IReadOnlyList<string> SessionRegular { get; init => field = value ?? []; } = [];

    [JsonPropertyName("timezone")]
    public IReadOnlyList<string> Timezone { get; init => field = value ?? []; } = [];

    [JsonPropertyName("minmovement")]
    public IReadOnlyList<long> MinMovement { get; init => field = value ?? []; } = [];

    [JsonPropertyName("pricescale")]
    public IReadOnlyList<long> PriceScale { get; init => field = value ?? []; } = [];

    [JsonPropertyName("has-intraday")]
    public IReadOnlyList<bool> HasIntraday { get; init => field = value ?? []; } = [];

    [JsonPropertyName("has-no-volume")]
    public IReadOnlyList<bool> HasNoVolume { get; init => field = value ?? []; } = [];

    [JsonPropertyName("supported-resolutions")]
    public IReadOnlyList<IReadOnlyList<string>> SupportedResolutions { get; init => field = value ?? []; } = [];
#pragma warning restore CS1591
}

/// <summary>A Spot wallet balance row.</summary>
public sealed record SpotBalance
{
    /// <summary>Coin, for example <c>USDC</c> or <c>SPY</c>.</summary>
    [JsonPropertyName("coin")]
    public string Coin { get; init; } = string.Empty;

    /// <summary>Total balance.</summary>
    [JsonPropertyName("total")]
    public decimal Total { get; init; }

    /// <summary>Amount held by open Spot orders.</summary>
    [JsonPropertyName("reserved")]
    public decimal Reserved { get; init; }

    /// <summary>Amount available for new orders (does not establish withdrawal eligibility).</summary>
    [JsonPropertyName("free")]
    public decimal Free { get; init; }

    /// <summary>Optional estimated USD value (may be zero).</summary>
    [JsonPropertyName("usdValue")]
    public decimal? UsdValue { get; init; }
}

/// <summary>A request to move funds between the Spot wallet and the main or margin wallet of the same account.</summary>
/// <remarks>Requires an API key with the <c>transfer</c> permission. There is no idempotency key: after a timeout, check balances and transfer history before retrying.</remarks>
public sealed record SpotTransferRequest
{
    /// <summary>Source wallet.</summary>
    [JsonPropertyName("from")]
    public WalletKey From { get; init; } = new();

    /// <summary>Destination wallet.</summary>
    [JsonPropertyName("to")]
    public WalletKey To { get; init; } = new();

    /// <summary>Coin symbol, for example <c>USDC</c>.</summary>
    [JsonPropertyName("symbol")]
    public string Symbol { get; init; } = string.Empty;

    /// <summary>Positive amount, within the asset's decimals.</summary>
    [JsonPropertyName("amount")]
    public decimal Amount { get; init; }

    /// <summary>Creates a transfer request between two wallets of the authenticated account.</summary>
    public static SpotTransferRequest Create(WalletType from, WalletType to, string symbol, decimal amount) => new()
    {
        From = new WalletKey(from),
        To = new WalletKey(to),
        Symbol = symbol,
        Amount = amount,
    };
}

/// <summary>A Spot transfer record (transfers, subaccount transfers and share adjustments).</summary>
public sealed record SpotTransfer
{
    /// <summary>Transfer ID.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>Source wallet.</summary>
    [JsonPropertyName("from")]
    public WalletKey? From { get; init; }

    /// <summary>Destination wallet.</summary>
    [JsonPropertyName("to")]
    public WalletKey? To { get; init; }

    /// <summary>Coin symbol.</summary>
    [JsonPropertyName("symbol")]
    public string Symbol { get; init; } = string.Empty;

    /// <summary>Amount.</summary>
    [JsonPropertyName("amount")]
    public decimal Amount { get; init; }

    /// <summary>Time.</summary>
    [JsonPropertyName("time")]
    public DateTimeOffset Time { get; init; }

    /// <summary>Numeric transfer type (values are not documented).</summary>
    [JsonPropertyName("type")]
    public int Type { get; init; }
}

/// <summary>Filters for listing Spot transfers.</summary>
public sealed record SpotTransferQuery
{
    /// <summary>Earliest time.</summary>
    public DateTimeOffset? StartTime { get; init; }

    /// <summary>Latest time.</summary>
    public DateTimeOffset? EndTime { get; init; }

    /// <summary>Page size, 1–1000.</summary>
    public int? Limit { get; init; }

    /// <summary>Opaque cursor from a previous page.</summary>
    public string? Cursor { get; init; }
}
