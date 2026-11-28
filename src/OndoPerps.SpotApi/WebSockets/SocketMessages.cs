using System.Text.Json.Serialization;

using OndoPerps.SpotApi.Models;

namespace OndoPerps.SpotApi.WebSockets;

/// <summary>WebSocket candle resolutions (note: they differ from the REST resolutions).</summary>
public enum KlineResolution
{
    /// <summary>1 minute (<c>1</c>).</summary>
    OneMinute,

    /// <summary>5 minutes (<c>5</c>).</summary>
    FiveMinutes,

    /// <summary>15 minutes (<c>15</c>).</summary>
    FifteenMinutes,

    /// <summary>1 hour (<c>1H</c>).</summary>
    OneHour,

    /// <summary>4 hours (<c>4H</c>).</summary>
    FourHours,

    /// <summary>1 day (<c>1D</c>).</summary>
    OneDay,

    /// <summary>1 week (<c>1W</c>).</summary>
    OneWeek,
}

/// <summary>A candle update from the <c>kLineSpot</c> channel. Update the current bar by start time until <see cref="IsClosed"/>.</summary>
public sealed record SocketKline
{
    /// <summary>Market identifier.</summary>
    [JsonPropertyName("m")]
    public string Market { get; init; } = string.Empty;

    /// <summary>Event time (Unix seconds).</summary>
    [JsonPropertyName("t")]
    public long EventTimeUnixSeconds { get; init; }

    /// <summary>Bar start (Unix seconds).</summary>
    [JsonPropertyName("s")]
    public long StartUnixSeconds { get; init; }

    /// <summary>Bar end (Unix seconds).</summary>
    [JsonPropertyName("e")]
    public long EndUnixSeconds { get; init; }

    /// <summary>Open.</summary>
    [JsonPropertyName("o")]
    public decimal Open { get; init; }

    /// <summary>High.</summary>
    [JsonPropertyName("h")]
    public decimal High { get; init; }

    /// <summary>Low.</summary>
    [JsonPropertyName("l")]
    public decimal Low { get; init; }

    /// <summary>Close.</summary>
    [JsonPropertyName("c")]
    public decimal Close { get; init; }

    /// <summary>Volume in base units.</summary>
    [JsonPropertyName("v")]
    public decimal Volume { get; init; }

    /// <summary>Whether the bar is closed.</summary>
    [JsonPropertyName("x")]
    public bool IsClosed { get; init; }

    /// <summary>Bar start time.</summary>
    [JsonIgnore]
    public DateTimeOffset StartTime => DateTimeOffset.FromUnixTimeSeconds(StartUnixSeconds);
}

/// <summary>Connection state of an <see cref="OndoSpotSocketClient"/>.</summary>
public closed record SocketState;

/// <summary>The socket is connected (and logged in, if credentials were supplied and <c>LoginAsync</c> succeeded).</summary>
public sealed record SocketConnected : SocketState;

/// <summary>
/// The socket closed. Subscriptions have completed; reconnect with <c>ConnectAsync</c>, log in again and resubscribe.
/// Private channels do not replay history: reconcile orders, fills and balances through REST.
/// A dead man's switch armed with <c>ArmCancelAllAfterAsync</c> stays armed on the server after a disconnect.
/// </summary>
/// <param name="Reason">A description of why the connection closed.</param>
/// <param name="Exception">The error that closed the connection, if any.</param>
public sealed record SocketDisconnected(string Reason, Exception? Exception) : SocketState;

internal sealed record SocketPingRequest
{
    [JsonPropertyName("op")]
    public string Op { get; init; } = "ping";
}

internal sealed record SocketLoginRequest
{
    [JsonPropertyName("op")]
    public string Op { get; init; } = "login";

    [JsonPropertyName("args")]
    public SocketLoginArgs Args { get; init; } = new();
}

internal sealed record SocketLoginArgs
{
    [JsonPropertyName("token")]
    public string? Token { get; init; }

    [JsonPropertyName("key")]
    public string? Key { get; init; }

    [JsonPropertyName("time")]
    public string? Time { get; init; }

    [JsonPropertyName("sign")]
    public string? Sign { get; init; }
}

internal sealed record SocketSubscribeRequest
{
    [JsonPropertyName("op")]
    public string Op { get; init; } = "subscribe";

    [JsonPropertyName("channel")]
    public string Channel { get; init; } = string.Empty;

    [JsonPropertyName("markets")]
    public IReadOnlyList<string>? Markets { get; init; }

    [JsonPropertyName("depthLevels")]
    public string? DepthLevels { get; init; }

    [JsonPropertyName("limit")]
    public int? Limit { get; init; }

    [JsonPropertyName("numPastTrades")]
    public int? NumPastTrades { get; init; }

    [JsonPropertyName("resolution")]
    public string? Resolution { get; init; }

    [JsonPropertyName("timeout_seconds")]
    public int? TimeoutSeconds { get; init; }
}

/// <summary>Channel names of the Spot and shared WebSocket feeds.</summary>
public static class SocketChannels
{
#pragma warning disable CS1591
    public const string TopOfBook = "topOfBooksSpot";
    public const string Depth = "depthBooksSpot";
    public const string Trades = "tradesSpot";
    public const string Kline = "kLineSpot";
    public const string Orders = "ordersSpot";
    public const string OrderAmends = "orderAmendsSpot";
    public const string Fills = "fillsSpot";
    public const string CancelAllAfter = "cancelAllOrdersAfterSpot";
    public const string Balances = "balanceSpot";
    public const string Deposits = "deposits";
    public const string Withdrawals = "withdrawals";
#pragma warning restore CS1591
}

internal static class KlineResolutionExtensions
{
    public static string ToWire(this KlineResolution resolution) => resolution switch
    {
        KlineResolution.OneMinute => "1",
        KlineResolution.FiveMinutes => "5",
        KlineResolution.FifteenMinutes => "15",
        KlineResolution.OneHour => "1H",
        KlineResolution.FourHours => "4H",
        KlineResolution.OneDay => "1D",
        KlineResolution.OneWeek => "1W",
        _ => throw new ArgumentOutOfRangeException(nameof(resolution)),
    };
}

internal static class CandleResolutionExtensions
{
    public static string ToWire(this CandleResolution resolution) => resolution switch
    {
        CandleResolution.OneMinute => "1",
        CandleResolution.FiveMinutes => "5",
        CandleResolution.FifteenMinutes => "15",
        CandleResolution.OneHour => "60",
        CandleResolution.FourHours => "240",
        CandleResolution.OneDay => "1D",
        CandleResolution.OneWeek => "1W",
        _ => throw new ArgumentOutOfRangeException(nameof(resolution)),
    };
}
