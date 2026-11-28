using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

using OndoPerps.SpotApi.Internal.Serialization;

namespace OndoPerps.SpotApi.Models;

/// <summary>Status of a Spot order as returned by the API (<c>open</c>, <c>fullyfilled</c>, <c>canceled</c>). Unknown values are preserved.</summary>
/// <remarks>An <c>open</c> order can already be partially filled and a <c>canceled</c> order can have fills: check <see cref="SpotOrder.FilledSize"/>.</remarks>
[JsonConverter(typeof(OndoStringValueConverter<SpotOrderStatus>))]
public readonly record struct SpotOrderStatus(string Value) : IOndoStringValue<SpotOrderStatus>
{
    /// <summary>Resting on the book (possibly partially filled).</summary>
    public static SpotOrderStatus Open { get; } = new("open");

    /// <summary>Completely filled.</summary>
    public static SpotOrderStatus FullyFilled { get; } = new("fullyfilled");

    /// <summary>Canceled (possibly after partial fills).</summary>
    public static SpotOrderStatus Canceled { get; } = new("canceled");

    /// <summary>Whether the order can no longer change.</summary>
    public bool IsTerminal => this == FullyFilled || this == Canceled;

    static SpotOrderStatus IOndoStringValue<SpotOrderStatus>.Create(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>Order status filter for order queries.</summary>
public enum SpotOrderStatusFilter
{
    /// <summary><c>status=open</c>.</summary>
    Open,

    /// <summary><c>status=fullyFilled</c>.</summary>
    FullyFilled,

    /// <summary><c>status=canceled</c>.</summary>
    Canceled,
}

/// <summary>A Spot order.</summary>
public sealed record SpotOrder
{
    /// <summary>Exchange order ID.</summary>
    [JsonPropertyName("orderId")]
    public string OrderId { get; init; } = string.Empty;

    /// <summary>Your client order ID, if one was set.</summary>
    [JsonPropertyName("clientOrderId")]
    public string? ClientOrderId { get; init; }

    /// <summary>Market identifier, for example <c>SPY-USDC</c>.</summary>
    [JsonPropertyName("market")]
    public string Market { get; init; } = string.Empty;

    /// <summary>Order side.</summary>
    [JsonPropertyName("side")]
    public OrderSide Side { get; init; }

    /// <summary>Order type.</summary>
    [JsonPropertyName("type")]
    public OrderType Type { get; init; }

    /// <summary>Time in force (not returned for market orders; empty or unknown values read as <see langword="null"/>).</summary>
    [JsonPropertyName("timeInForce")]
    [JsonConverter(typeof(LenientTimeInForceConverter))]
    public TimeInForce? TimeInForce { get; init; }

    /// <summary>Limit price. <c>0</c> for market orders (a marker, not the execution price; use <see cref="AveragePrice"/>).</summary>
    [JsonPropertyName("price")]
    public decimal Price { get; init; }

    /// <summary>Total order size in base units.</summary>
    [JsonPropertyName("size")]
    public decimal Size { get; init; }

    /// <summary>Cumulative filled size in base units.</summary>
    [JsonPropertyName("filledSize")]
    public decimal FilledSize { get; init; }

    /// <summary>Size filled by the most recent trade.</summary>
    [JsonPropertyName("lastFillSize")]
    public decimal? LastFillSize { get; init; }

    /// <summary>Quote cost of the filled portion.</summary>
    [JsonPropertyName("filledCost")]
    public decimal FilledCost { get; init; }

    /// <summary>Fee in the asset received: base for buys, quote (USDC) for sells.</summary>
    [JsonPropertyName("fee")]
    public decimal Fee { get; init; }

    /// <summary>Order status.</summary>
    [JsonPropertyName("status")]
    public SpotOrderStatus Status { get; init; }

    /// <summary>Cancel reason, if canceled (extensible string, for example a self-match prevention reason).</summary>
    [JsonPropertyName("cancelReason")]
    public string? CancelReason { get; init; }

    /// <summary>Creation time.</summary>
    [JsonPropertyName("createdAt")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Time the order became fully filled.</summary>
    [JsonPropertyName("filledAt")]
    public DateTimeOffset? FilledAt { get; init; }

    /// <summary>Time the order was canceled.</summary>
    [JsonPropertyName("canceledAt")]
    public DateTimeOffset? CanceledAt { get; init; }

    /// <summary>Time of the most recent amend.</summary>
    [JsonPropertyName("amendedAt")]
    public DateTimeOffset? AmendedAt { get; init; }

    /// <summary>Number of amends so far (0 when the server omits it). Send this value when amending.</summary>
    [JsonPropertyName("version")]
    public int Version { get; init; }

    /// <summary>Unfilled size (<see cref="Size"/> − <see cref="FilledSize"/>).</summary>
    [JsonIgnore]
    public decimal RemainingSize => Size - FilledSize;

    /// <summary>Average fill price (<see cref="FilledCost"/> ÷ <see cref="FilledSize"/>), or <see langword="null"/> when nothing filled.</summary>
    [JsonIgnore]
    public decimal? AveragePrice => FilledSize == 0 ? null : FilledCost / FilledSize;
}

/// <summary>An order update from the <c>orderAmendsSpot</c> channel, carrying the values before the amend.</summary>
public sealed record SpotOrderAmend
{
    /// <summary>The order after the amend.</summary>
    [JsonIgnore]
    public SpotOrder Order { get; init; } = new();

    /// <summary>Total order size before the amend.</summary>
    [JsonPropertyName("previousSize")]
    public decimal? PreviousSize { get; init; }

    /// <summary>Limit price before the amend (equals the current price for size-only amends).</summary>
    [JsonPropertyName("previousPrice")]
    public decimal? PreviousPrice { get; init; }
}

/// <summary>A request to place a Spot order. Use <see cref="LimitOrder"/> or <see cref="MarketOrder"/> to create one.</summary>
/// <remarks>
/// Orders are fully funded from the Spot wallet: a buy reserves <c>price × size</c> quote, a sell reserves <c>size</c> base.
/// Size must be a positive multiple of the market's <c>baseIncrement</c>; a limit price must be a positive multiple of
/// <c>quoteIncrement</c> and below 10,000,000. Requires an API key with the <c>trade</c> permission.
/// </remarks>
public sealed partial record PlaceSpotOrderRequest
{
    /// <summary>Maximum client order ID length.</summary>
    public const int MaxClientOrderIdLength = 64;

    /// <summary>Market identifier, for example <c>SPY-USDC</c>.</summary>
    [JsonPropertyName("market")]
    public string Market { get; init; } = string.Empty;

    /// <summary>Order side.</summary>
    [JsonPropertyName("side")]
    public OrderSide Side { get; init; }

    /// <summary>Order type.</summary>
    [JsonPropertyName("type")]
    public OrderType Type { get; init; }

    /// <summary>Size in base units.</summary>
    [JsonPropertyName("size")]
    public decimal Size { get; init; }

    /// <summary>Limit price; must be omitted for market orders.</summary>
    [JsonPropertyName("price")]
    public decimal? Price { get; init; }

    /// <summary>Time in force for limit orders (default GTC); must be omitted for market orders.</summary>
    [JsonPropertyName("timeInForce")]
    public TimeInForce? TimeInForce { get; init; }

    /// <summary>Post-only (GTC limit orders only): rejected with <c>post_only_has_match</c> instead of taking liquidity.</summary>
    [JsonPropertyName("postOnly")]
    public bool? PostOnly { get; init; }

    /// <summary>
    /// Optional client order ID: up to 64 characters from <c>[A-Za-z0-9_-]</c>, unique per order.
    /// It is not an idempotency key: after a timeout, look the order up by this ID before resubmitting.
    /// </summary>
    [JsonPropertyName("clientOrderId")]
    public string? ClientOrderId { get; init; }

    /// <summary>Creates a limit order request.</summary>
    public static PlaceSpotOrderRequest LimitOrder(
        string market,
        OrderSide side,
        decimal size,
        decimal price,
        TimeInForce timeInForce = Models.TimeInForce.GoodTillCanceled,
        bool postOnly = false,
        string? clientOrderId = null) => new()
        {
            Market = market,
            Side = side,
            Type = OrderType.Limit,
            Size = size,
            Price = price,
            TimeInForce = timeInForce,
            PostOnly = postOnly ? true : null,
            ClientOrderId = clientOrderId,
        };

    /// <summary>Creates a market order request (base size only).</summary>
    public static PlaceSpotOrderRequest MarketOrder(string market, OrderSide side, decimal size, string? clientOrderId = null) => new()
    {
        Market = market,
        Side = side,
        Type = OrderType.Market,
        Size = size,
        ClientOrderId = clientOrderId,
    };

    /// <summary>Validates the request locally and throws <see cref="ArgumentException"/> when it would be rejected by the API.</summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Market))
        {
            throw new ArgumentException("Market is required.", nameof(Market));
        }

        if (Size <= 0)
        {
            throw new ArgumentException("Size must be positive.", nameof(Size));
        }

        if (Type == OrderType.Market)
        {
            if (Price is not null || TimeInForce is not null || PostOnly == true)
            {
                throw new ArgumentException("Market orders must not set Price, TimeInForce or PostOnly.", nameof(Type));
            }
        }
        else
        {
            if (Price is not { } price || price <= 0 || price >= 10_000_000m)
            {
                throw new ArgumentException("Limit orders need a positive price below 10,000,000.", nameof(Price));
            }

            if (PostOnly == true && TimeInForce == Models.TimeInForce.ImmediateOrCancel)
            {
                throw new ArgumentException("Post-only cannot be combined with IOC.", nameof(PostOnly));
            }
        }

        ValidateClientOrderId(ClientOrderId);
    }

    /// <summary>Throws when <paramref name="clientOrderId"/> is not 1–64 characters from <c>[A-Za-z0-9_-]</c>.</summary>
    public static void ValidateClientOrderId(string? clientOrderId)
    {
        if (clientOrderId is null)
        {
            return;
        }

        if (clientOrderId.Length is 0 or > MaxClientOrderIdLength || !ClientOrderIdPattern().IsMatch(clientOrderId))
        {
            throw new ArgumentException("Client order IDs must be 1-64 characters from [A-Za-z0-9_-].", nameof(clientOrderId));
        }
    }

    [GeneratedRegex("^[A-Za-z0-9_-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex ClientOrderIdPattern();
}

/// <summary>A request to amend a resting Spot limit order in place.</summary>
/// <remarks>
/// Send the order's current <see cref="Version"/> (0 before the first amend). A stale version fails with
/// <see cref="OndoAmendVersionMismatchException"/>. Reducing size at the same price keeps queue priority.
/// </remarks>
public sealed record AmendSpotOrderRequest
{
    /// <summary>New total size (including filled quantity); must exceed the filled size.</summary>
    [JsonPropertyName("size")]
    public decimal? Size { get; init; }

    /// <summary>New limit price.</summary>
    [JsonPropertyName("price")]
    public decimal? Price { get; init; }

    /// <summary>The order's current version.</summary>
    [JsonPropertyName("version")]
    public int Version { get; init; }

    /// <summary>Reject this amend if the new price would match immediately.</summary>
    [JsonPropertyName("postOnly")]
    public bool? PostOnly { get; init; }

    internal void Validate()
    {
        if (Size is null && Price is null)
        {
            throw new ArgumentException("An amend must change Size and/or Price.");
        }

        if (Size is <= 0)
        {
            throw new ArgumentException("Size must be positive.", nameof(Size));
        }

        if (Price is <= 0)
        {
            throw new ArgumentException("Price must be positive.", nameof(Price));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(Version);
    }
}

/// <summary>Result of a batch placement. The batch is not all-or-nothing: inspect both lists.</summary>
public sealed record SpotBatchPlaceResult
{
    /// <summary>Orders that were accepted.</summary>
    [JsonPropertyName("addedOrders")]
    public IReadOnlyList<SpotOrder> AddedOrders { get; init => field = value ?? []; } = [];

    /// <summary>Orders that were rejected, with their error codes.</summary>
    [JsonPropertyName("failedOrders")]
    public IReadOnlyList<SpotFailedOrder> FailedOrders { get; init => field = value ?? []; } = [];
}

/// <summary>An order rejected within a batch.</summary>
public sealed record SpotFailedOrder
{
    /// <summary>The submitted order.</summary>
    [JsonPropertyName("order")]
    public PlaceSpotOrderRequest? Order { get; init; }

    /// <summary>Error text.</summary>
    [JsonPropertyName("error")]
    public string? Error { get; init; }

    /// <summary>Machine-readable error code (see <see cref="OndoErrorCodes"/>).</summary>
    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; init; }
}

/// <summary>Result of a batch cancel. Inspect both lists.</summary>
public sealed record SpotBatchCancelResult
{
    /// <summary>Orders that were canceled.</summary>
    [JsonPropertyName("successfulCancels")]
    public IReadOnlyList<SpotOrder> SuccessfulCancels { get; init => field = value ?? []; } = [];

    /// <summary>Cancels that failed.</summary>
    [JsonPropertyName("failedCancels")]
    public IReadOnlyList<SpotFailedCancel> FailedCancels { get; init => field = value ?? []; } = [];
}

/// <summary>A cancel that failed within a batch.</summary>
public sealed record SpotFailedCancel
{
    /// <summary>The order ID that could not be canceled.</summary>
    [JsonPropertyName("orderId")]
    public string? OrderId { get; init; }

    /// <summary>Error text.</summary>
    [JsonPropertyName("error")]
    public string? Error { get; init; }

    /// <summary>Machine-readable error code.</summary>
    [JsonPropertyName("errorCode")]
    public string? ErrorCode { get; init; }
}

/// <summary>An execution of one of your Spot orders.</summary>
public sealed record SpotFill
{
    /// <summary>Fill ID; use it to de-duplicate fills from REST and WebSocket.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>Exchange order ID.</summary>
    [JsonPropertyName("orderId")]
    public string OrderId { get; init; } = string.Empty;

    /// <summary>Client order ID, if set on the order.</summary>
    [JsonPropertyName("clientOrderId")]
    public string? ClientOrderId { get; init; }

    /// <summary>Market identifier.</summary>
    [JsonPropertyName("market")]
    public string Market { get; init; } = string.Empty;

    /// <summary>Fill price.</summary>
    [JsonPropertyName("price")]
    public decimal Price { get; init; }

    /// <summary>Fill size in base units (gross, before fees for buys).</summary>
    [JsonPropertyName("size")]
    public decimal Size { get; init; }

    /// <summary>Order side.</summary>
    [JsonPropertyName("side")]
    public OrderSide Side { get; init; }

    /// <summary>Quote cost.</summary>
    [JsonPropertyName("filledCost")]
    public decimal FilledCost { get; init; }

    /// <summary>Fee in the asset received.</summary>
    [JsonPropertyName("fee")]
    public decimal Fee { get; init; }

    /// <summary>Execution time.</summary>
    [JsonPropertyName("time")]
    public DateTimeOffset Time { get; init; }

    /// <summary>Whether the order provided liquidity.</summary>
    [JsonPropertyName("isMaker")]
    public bool IsMaker { get; init; }
}

/// <summary>Identifies an order either by exchange order ID or by your client order ID.</summary>
public readonly record struct OrderRef
{
    private OrderRef(string value, bool isClientOrderId)
    {
        Value = value;
        IsClientOrderId = isClientOrderId;
    }

    /// <summary>The order ID or client order ID.</summary>
    public string Value { get; }

    /// <summary>Whether <see cref="Value"/> is a client order ID.</summary>
    public bool IsClientOrderId { get; }

    /// <summary>References an order by exchange order ID.</summary>
    public static OrderRef Id(string orderId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(orderId);
        return new OrderRef(orderId, false);
    }

    /// <summary>References an order by client order ID.</summary>
    public static OrderRef Client(string clientOrderId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientOrderId);
        return new OrderRef(clientOrderId, true);
    }

    /// <summary>Implicitly references an order by exchange order ID.</summary>
    public static implicit operator OrderRef(string orderId) => Id(orderId);

    /// <summary>References an order by exchange order ID.</summary>
    public static OrderRef FromString(string orderId) => Id(orderId);

    /// <summary>The path segment form: the ID, or <c>client:{id}</c> for client order IDs (unencoded).</summary>
    public override string ToString() => IsClientOrderId ? "client:" + Value : Value ?? string.Empty;

    internal string ToPathSegment() => IsClientOrderId ? "client:" + Uri.EscapeDataString(Value) : Uri.EscapeDataString(Value);
}

/// <summary>Filters for listing Spot orders.</summary>
public sealed record SpotOrderQuery
{
    /// <summary>Restrict to one market.</summary>
    public string? Market { get; init; }

    /// <summary>Restrict to a status.</summary>
    public SpotOrderStatusFilter? Status { get; init; }

    /// <summary>Restrict to order types.</summary>
    public IReadOnlyList<OrderType>? OrderTypes { get; init; }

    /// <summary>Only orders with (or without) fills.</summary>
    public bool? HasFill { get; init; }

    /// <summary>Only active orders. Prefer <see cref="Status"/> = <see cref="SpotOrderStatusFilter.Open"/>.</summary>
    public bool? ActiveOnly { get; init; }

    /// <summary>Earliest creation time.</summary>
    public DateTimeOffset? StartTime { get; init; }

    /// <summary>Latest creation time.</summary>
    public DateTimeOffset? EndTime { get; init; }

    /// <summary>Page size, 1–1000 (server default 1000).</summary>
    public int? Limit { get; init; }

    /// <summary>Opaque cursor from a previous page.</summary>
    public string? Cursor { get; init; }
}

/// <summary>Filters for listing Spot fills.</summary>
public sealed record SpotFillQuery
{
    /// <summary>Restrict to one market.</summary>
    public string? Market { get; init; }

    /// <summary>Earliest fill time.</summary>
    public DateTimeOffset? StartTime { get; init; }

    /// <summary>Latest fill time.</summary>
    public DateTimeOffset? EndTime { get; init; }

    /// <summary>Page size, 1–1000.</summary>
    public int? Limit { get; init; }

    /// <summary>Opaque cursor from a previous page.</summary>
    public string? Cursor { get; init; }
}

/// <summary>Filters for CSV exports of Spot orders or fills.</summary>
public sealed record SpotExportQuery
{
    /// <summary>Restrict to one market.</summary>
    public string? Market { get; init; }

    /// <summary>Earliest time.</summary>
    public DateTimeOffset? StartTime { get; init; }

    /// <summary>Latest time.</summary>
    public DateTimeOffset? EndTime { get; init; }

    /// <summary>Optional raw status filter.</summary>
    public string? Status { get; init; }

    /// <summary>Optional raw order type filter (orders export only).</summary>
    public string? OrderType { get; init; }
}
