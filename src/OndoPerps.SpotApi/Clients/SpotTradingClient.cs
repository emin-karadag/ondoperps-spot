using OndoPerps.SpotApi.Internal.Http;
using OndoPerps.SpotApi.Internal.Serialization;
using OndoPerps.SpotApi.Models;

namespace OndoPerps.SpotApi.Clients;

/// <summary>Spot order placement, amendment, cancellation and history.</summary>
/// <remarks>
/// Writes require an API key with the <c>trade</c> permission and are never retried automatically:
/// after a timeout or 5xx, look the order up (ideally by client order ID) before resubmitting.
/// </remarks>
public interface ISpotTradingClient
{
    /// <summary>Places an order (<c>POST /v1/spot/orders</c>). The returned order may already be filled or canceled.</summary>
    Task<SpotOrder> PlaceOrderAsync(PlaceSpotOrderRequest request, CancellationToken cancellationToken = default);

    /// <summary>Places an order through the delayed path (<c>POST /v1/spot/orders/delayed</c>), used when the server directs placements there.</summary>
    Task<SpotOrder> PlaceOrderDelayedAsync(PlaceSpotOrderRequest request, CancellationToken cancellationToken = default);

    /// <summary>Places 1–20 orders (<c>POST /v1/spot/orders/batch</c>). Not all-or-nothing.</summary>
    Task<SpotBatchPlaceResult> PlaceBatchAsync(IReadOnlyList<PlaceSpotOrderRequest> orders, CancellationToken cancellationToken = default);

    /// <summary>Places 1–20 orders through the delayed path (<c>POST /v1/spot/orders/batch/delayed</c>).</summary>
    Task<SpotBatchPlaceResult> PlaceBatchDelayedAsync(IReadOnlyList<PlaceSpotOrderRequest> orders, CancellationToken cancellationToken = default);

    /// <summary>Returns one order by exchange ID or client order ID (<c>GET /v1/spot/orders/{id}</c>).</summary>
    Task<SpotOrder> GetOrderAsync(OrderRef order, CancellationToken cancellationToken = default);

    /// <summary>Returns one page of orders (<c>GET /v1/spot/orders</c>).</summary>
    Task<Page<SpotOrder>> GetOrdersAsync(SpotOrderQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>Enumerates orders across pages with unchanged filters.</summary>
    IAsyncEnumerable<SpotOrder> EnumerateOrdersAsync(SpotOrderQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>Returns all open orders, optionally for one market.</summary>
    Task<IReadOnlyList<SpotOrder>> GetOpenOrdersAsync(string? market = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Amends a resting limit order in place (<c>PATCH /v1/spot/orders/{id}</c>).
    /// Throws <see cref="OndoAmendVersionMismatchException"/> when <see cref="AmendSpotOrderRequest.Version"/> is stale.
    /// </summary>
    Task<SpotOrder> AmendOrderAsync(OrderRef order, AmendSpotOrderRequest request, CancellationToken cancellationToken = default);

    /// <summary>Amends through the delayed path (<c>PATCH /v1/spot/orders/{id}/delayed</c>), used for price amends the server directs there.</summary>
    Task<SpotOrder> AmendOrderDelayedAsync(OrderRef order, AmendSpotOrderRequest request, CancellationToken cancellationToken = default);

    /// <summary>Cancels one order (<c>DELETE /v1/spot/orders/{id}</c>).</summary>
    Task CancelOrderAsync(OrderRef order, CancellationToken cancellationToken = default);

    /// <summary>Cancels 1–20 orders (<c>DELETE /v1/spot/orders/batch</c>).</summary>
    Task<SpotBatchCancelResult> CancelBatchAsync(IReadOnlyList<OrderRef> orders, CancellationToken cancellationToken = default);

    /// <summary>Cancels all open Spot orders, optionally in one market (<c>DELETE /v1/spot/orders</c>). Never touches Perps orders.</summary>
    Task CancelAllAsync(string? market = null, CancellationToken cancellationToken = default);

    /// <summary>Returns one page of your fills (<c>GET /v1/spot/fills</c>).</summary>
    Task<Page<SpotFill>> GetFillsAsync(SpotFillQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>Enumerates fills across pages.</summary>
    IAsyncEnumerable<SpotFill> EnumerateFillsAsync(SpotFillQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>Returns all fills of one order (<c>GET /v1/spot/orders/{id}/fills</c>).</summary>
    Task<IReadOnlyList<SpotFill>> GetOrderFillsAsync(OrderRef order, CancellationToken cancellationToken = default);

    /// <summary>Exports orders that have fills as CSV (<c>GET /v1/spot/orders/csv</c>). Dispose the returned stream.</summary>
    Task<Stream> ExportOrdersCsvAsync(SpotExportQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>Exports fills as CSV (<c>GET /v1/spot/fills/csv</c>). Dispose the returned stream.</summary>
    Task<Stream> ExportFillsCsvAsync(SpotExportQuery? query = null, CancellationToken cancellationToken = default);
}

/// <summary>Spot wallet balances and transfers between the Spot wallet and other wallets of the account.</summary>
public interface ISpotBalancesClient
{
    /// <summary>Returns Spot balances (<c>GET /v1/spot/balances</c>). Zero rows can appear.</summary>
    Task<IReadOnlyList<SpotBalance>> GetBalancesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves funds between the Spot wallet and the main or margin wallet (<c>POST /v1/spot/transfers</c>).
    /// Requires the <c>transfer</c> permission. Not idempotent and not retried.
    /// </summary>
    Task<SpotTransfer> TransferAsync(SpotTransferRequest request, CancellationToken cancellationToken = default);

    /// <summary>Returns one page of Spot transfers, subaccount transfers and share adjustments (<c>GET /v1/spot/transfers</c>).</summary>
    Task<Page<SpotTransfer>> GetTransfersAsync(SpotTransferQuery? query = null, CancellationToken cancellationToken = default);

    /// <summary>Enumerates Spot transfers across pages.</summary>
    IAsyncEnumerable<SpotTransfer> EnumerateTransfersAsync(SpotTransferQuery? query = null, CancellationToken cancellationToken = default);
}

internal sealed class SpotTradingClient(OndoRestTransport transport) : ISpotTradingClient
{
    private const string OrdersPath = "v1/spot/orders";
    private const int MaxBatchSize = 20;

    public async Task<SpotOrder> PlaceOrderAsync(PlaceSpotOrderRequest request, CancellationToken cancellationToken = default)
    {
        var body = SerializeOrder(request);
        return Required(await transport.SendWithDelayedFallbackAsync(HttpMethod.Post, OrdersPath, OrdersPath + "/delayed", body, OndoJsonContext.Default.SpotOrder, cancellationToken).ConfigureAwait(false));
    }

    public async Task<SpotOrder> PlaceOrderDelayedAsync(PlaceSpotOrderRequest request, CancellationToken cancellationToken = default)
    {
        var body = SerializeOrder(request);
        return Required(await transport.SendAsync(HttpMethod.Post, OrdersPath + "/delayed", null, body, AuthRequirement.Required, OndoJsonContext.Default.SpotOrder, cancellationToken).ConfigureAwait(false));
    }

    public async Task<SpotBatchPlaceResult> PlaceBatchAsync(IReadOnlyList<PlaceSpotOrderRequest> orders, CancellationToken cancellationToken = default)
    {
        var body = SerializeBatch(orders);
        return await transport.SendWithDelayedFallbackAsync(HttpMethod.Post, OrdersPath + "/batch", OrdersPath + "/batch/delayed", body, OndoJsonContext.Default.SpotBatchPlaceResult, cancellationToken).ConfigureAwait(false)
            ?? new SpotBatchPlaceResult();
    }

    public async Task<SpotBatchPlaceResult> PlaceBatchDelayedAsync(IReadOnlyList<PlaceSpotOrderRequest> orders, CancellationToken cancellationToken = default)
    {
        var body = SerializeBatch(orders);
        return await transport.SendAsync(HttpMethod.Post, OrdersPath + "/batch/delayed", null, body, AuthRequirement.Required, OndoJsonContext.Default.SpotBatchPlaceResult, cancellationToken).ConfigureAwait(false)
            ?? new SpotBatchPlaceResult();
    }

    public async Task<SpotOrder> GetOrderAsync(OrderRef order, CancellationToken cancellationToken = default) =>
        Required(await transport.SendAsync(HttpMethod.Get, OrderPath(order), null, null, AuthRequirement.Required, OndoJsonContext.Default.SpotOrder, cancellationToken).ConfigureAwait(false));

    public Task<Page<SpotOrder>> GetOrdersAsync(SpotOrderQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new SpotOrderQuery();
        Pagination.ValidateLimit(query.Limit);
        var qs = new QueryString()
            .Add("cursor", query.Cursor)
            .Add("limit", query.Limit)
            .Add("market", query.Market)
            .Add("status", query.Status switch
            {
                null => null,
                SpotOrderStatusFilter.Open => "open",
                SpotOrderStatusFilter.FullyFilled => "fullyFilled",
                SpotOrderStatusFilter.Canceled => "canceled",
                _ => throw new ArgumentOutOfRangeException(nameof(query), "Unknown status filter."),
            })
            .AddList("orderType", query.OrderTypes?.Select(t => t == OrderType.Market ? "market" : "limit"))
            .Add("hasFill", query.HasFill)
            .Add("activeOnly", query.ActiveOnly)
            .AddUnixMilliseconds("startTime", query.StartTime)
            .AddUnixMilliseconds("endTime", query.EndTime);
        return transport.GetPageAsync(OrdersPath, qs, AuthRequirement.Required, OndoJsonContext.Default.ListSpotOrder, cancellationToken);
    }

    public IAsyncEnumerable<SpotOrder> EnumerateOrdersAsync(SpotOrderQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new SpotOrderQuery();
        return Pagination.EnumerateAsync((cursor, ct) => GetOrdersAsync(query with { Cursor = cursor }, ct), query.Cursor, cancellationToken);
    }

    public async Task<IReadOnlyList<SpotOrder>> GetOpenOrdersAsync(string? market = null, CancellationToken cancellationToken = default)
    {
        var result = new List<SpotOrder>();
        await foreach (var order in EnumerateOrdersAsync(new SpotOrderQuery { Market = market, Status = SpotOrderStatusFilter.Open }, cancellationToken).ConfigureAwait(false))
        {
            result.Add(order);
        }

        return result;
    }

    public async Task<SpotOrder> AmendOrderAsync(OrderRef order, AmendSpotOrderRequest request, CancellationToken cancellationToken = default)
    {
        var body = SerializeAmend(request);
        var path = OrderPath(order);
        return Required(await transport.SendWithDelayedFallbackAsync(HttpMethod.Patch, path, path + "/delayed", body, OndoJsonContext.Default.SpotOrder, cancellationToken).ConfigureAwait(false));
    }

    public async Task<SpotOrder> AmendOrderDelayedAsync(OrderRef order, AmendSpotOrderRequest request, CancellationToken cancellationToken = default)
    {
        var body = SerializeAmend(request);
        return Required(await transport.SendAsync(HttpMethod.Patch, OrderPath(order) + "/delayed", null, body, AuthRequirement.Required, OndoJsonContext.Default.SpotOrder, cancellationToken).ConfigureAwait(false));
    }

    public Task CancelOrderAsync(OrderRef order, CancellationToken cancellationToken = default) =>
        transport.SendAsync(HttpMethod.Delete, OrderPath(order), null, null, AuthRequirement.Required, cancellationToken);

    public async Task<SpotBatchCancelResult> CancelBatchAsync(IReadOnlyList<OrderRef> orders, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(orders);
        if (orders.Count is 0 or > MaxBatchSize)
        {
            throw new ArgumentException($"A batch cancel takes 1-{MaxBatchSize} orders.", nameof(orders));
        }

        if (orders.Any(o => string.IsNullOrWhiteSpace(o.Value)))
        {
            throw new ArgumentException("Every order reference needs an order ID or client order ID.", nameof(orders));
        }

        var query = new QueryString().AddList("orderIDs", orders.Select(o => o.ToString()));
        return await transport.SendAsync(HttpMethod.Delete, OrdersPath + "/batch", query, null, AuthRequirement.Required, OndoJsonContext.Default.SpotBatchCancelResult, cancellationToken).ConfigureAwait(false)
            ?? new SpotBatchCancelResult();
    }

    public Task CancelAllAsync(string? market = null, CancellationToken cancellationToken = default) =>
        transport.SendAsync(HttpMethod.Delete, OrdersPath, new QueryString().Add("market", market), null, AuthRequirement.Required, cancellationToken);

    public Task<Page<SpotFill>> GetFillsAsync(SpotFillQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new SpotFillQuery();
        Pagination.ValidateLimit(query.Limit);
        var qs = new QueryString()
            .Add("cursor", query.Cursor)
            .Add("limit", query.Limit)
            .Add("market", query.Market)
            .AddUnixMilliseconds("startTime", query.StartTime)
            .AddUnixMilliseconds("endTime", query.EndTime);
        return transport.GetPageAsync("v1/spot/fills", qs, AuthRequirement.Required, OndoJsonContext.Default.ListSpotFill, cancellationToken);
    }

    public IAsyncEnumerable<SpotFill> EnumerateFillsAsync(SpotFillQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new SpotFillQuery();
        return Pagination.EnumerateAsync((cursor, ct) => GetFillsAsync(query with { Cursor = cursor }, ct), query.Cursor, cancellationToken);
    }

    public async Task<IReadOnlyList<SpotFill>> GetOrderFillsAsync(OrderRef order, CancellationToken cancellationToken = default) =>
        await transport.SendAsync(HttpMethod.Get, OrderPath(order) + "/fills", null, null, AuthRequirement.Required, OndoJsonContext.Default.ListSpotFill, cancellationToken).ConfigureAwait(false)
        ?? [];

    public Task<Stream> ExportOrdersCsvAsync(SpotExportQuery? query = null, CancellationToken cancellationToken = default) =>
        transport.SendForStreamAsync(HttpMethod.Get, OrdersPath + "/csv", ExportQuery(query, includeOrderType: true), null, AuthRequirement.Required, cancellationToken);

    public Task<Stream> ExportFillsCsvAsync(SpotExportQuery? query = null, CancellationToken cancellationToken = default) =>
        transport.SendForStreamAsync(HttpMethod.Get, "v1/spot/fills/csv", ExportQuery(query, includeOrderType: false), null, AuthRequirement.Required, cancellationToken);

    private static QueryString ExportQuery(SpotExportQuery? query, bool includeOrderType)
    {
        query ??= new SpotExportQuery();
        var qs = new QueryString()
            .Add("market", query.Market)
            .AddUnixMilliseconds("startTime", query.StartTime)
            .AddUnixMilliseconds("endTime", query.EndTime)
            .Add("status", query.Status);
        return includeOrderType ? qs.Add("orderType", query.OrderType) : qs;
    }

    private static string OrderPath(OrderRef order)
    {
        if (string.IsNullOrWhiteSpace(order.Value))
        {
            throw new ArgumentException("An order ID or client order ID is required.", nameof(order));
        }

        return OrdersPath + "/" + order.ToPathSegment();
    }

    private static byte[] SerializeOrder(PlaceSpotOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Validate();
        return OndoRestTransport.Serialize(request, OndoJsonContext.Default.PlaceSpotOrderRequest);
    }

    private static byte[] SerializeBatch(IReadOnlyList<PlaceSpotOrderRequest> orders)
    {
        ArgumentNullException.ThrowIfNull(orders);
        if (orders.Count is 0 or > MaxBatchSize)
        {
            throw new ArgumentException($"A batch takes 1-{MaxBatchSize} orders.", nameof(orders));
        }

        foreach (var order in orders)
        {
            ArgumentNullException.ThrowIfNull(order, nameof(orders));
            order.Validate();
        }

        return OndoRestTransport.Serialize(new SpotBatchPlaceRequest { Orders = orders }, OndoJsonContext.Default.SpotBatchPlaceRequest);
    }

    private static byte[] SerializeAmend(AmendSpotOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Validate();
        return OndoRestTransport.Serialize(request, OndoJsonContext.Default.AmendSpotOrderRequest);
    }

    private static SpotOrder Required(SpotOrder? order) =>
        order ?? throw new OndoTransportException("The order response was empty. Reconcile by looking the order up before retrying.");
}

internal sealed class SpotBalancesClient(OndoRestTransport transport) : ISpotBalancesClient
{
    public async Task<IReadOnlyList<SpotBalance>> GetBalancesAsync(CancellationToken cancellationToken = default) =>
        await transport.SendAsync(HttpMethod.Get, "v1/spot/balances", null, null, AuthRequirement.Required, OndoJsonContext.Default.ListSpotBalance, cancellationToken).ConfigureAwait(false)
        ?? [];

    public async Task<SpotTransfer> TransferAsync(SpotTransferRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Symbol, nameof(request));
        if (request.Amount <= 0)
        {
            throw new ArgumentException("Amount must be positive.", nameof(request));
        }

        if (request.From.Wallet != WalletType.Spot && request.To.Wallet != WalletType.Spot)
        {
            throw new ArgumentException("Spot transfers must move funds into or out of the spot wallet.", nameof(request));
        }

        if (request.From.Wallet == request.To.Wallet)
        {
            throw new ArgumentException("The source and destination wallets must differ.", nameof(request));
        }

        var body = OndoRestTransport.Serialize(request, OndoJsonContext.Default.SpotTransferRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/spot/transfers", null, body, AuthRequirement.Required, OndoJsonContext.Default.SpotTransfer, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The transfer response was empty. Check balances and transfer history before retrying.");
    }

    public Task<Page<SpotTransfer>> GetTransfersAsync(SpotTransferQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new SpotTransferQuery();
        Pagination.ValidateLimit(query.Limit);
        var qs = new QueryString()
            .Add("cursor", query.Cursor)
            .Add("limit", query.Limit)
            .AddUnixMilliseconds("startTime", query.StartTime)
            .AddUnixMilliseconds("endTime", query.EndTime);
        return transport.GetPageAsync("v1/spot/transfers", qs, AuthRequirement.Required, OndoJsonContext.Default.ListSpotTransfer, cancellationToken);
    }

    public IAsyncEnumerable<SpotTransfer> EnumerateTransfersAsync(SpotTransferQuery? query = null, CancellationToken cancellationToken = default)
    {
        query ??= new SpotTransferQuery();
        return Pagination.EnumerateAsync((cursor, ct) => GetTransfersAsync(query with { Cursor = cursor }, ct), query.Cursor, cancellationToken);
    }
}
