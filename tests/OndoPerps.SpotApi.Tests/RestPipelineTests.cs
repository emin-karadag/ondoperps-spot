using System.Net;
using System.Text.Json;

using OndoPerps.SpotApi.Internal;
using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.Tests.Infrastructure;

namespace OndoPerps.SpotApi.Tests;

public sealed class RestPipelineTests
{
    private const string OrderJson = """{"orderId":"o1","side":"buy","price":"500.25","size":"1.5","market":"SPY-USDC","filledSize":"0","lastFillSize":"0","filledCost":"0","fee":"0","status":"open","createdAt":"2026-11-26T10:00:00Z","type":"limit","timeInForce":"GTC"}""";

    [Fact]
    public async Task Place_order_signs_exact_body_bytes_and_path()
    {
        var transport = new FakeTransport().EnqueueResult(OrderJson);
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var order = await client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1.5m, 500.25m, clientOrderId: "cid-1"));

        var request = Assert.Single(transport.Requests);
        Assert.Equal("POST", request.Method);
        Assert.Equal("/v1/spot/orders", request.PathAndQuery);
        Assert.Equal("application/json", request.ContentType);
        Assert.Equal(TestClients.KeyId, request.Header("ONDO-KEY-ID"));
        var timestamp = request.Header("ONDO-TIMESTAMP")!;
        Assert.Equal(OndoSigner.SignRest(TestClients.Secret, timestamp, "POST", request.PathAndQuery, request.Body), request.Header("ONDO-SIGN"));

        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("1.5", body.RootElement.GetProperty("size").GetString());
        Assert.Equal("500.25", body.RootElement.GetProperty("price").GetString());
        Assert.Equal("buy", body.RootElement.GetProperty("side").GetString());
        Assert.Equal("limit", body.RootElement.GetProperty("type").GetString());
        Assert.Equal("GTC", body.RootElement.GetProperty("timeInForce").GetString());
        Assert.False(body.RootElement.TryGetProperty("postOnly", out _));
        Assert.Equal("o1", order.OrderId);
        Assert.Equal(1.5m, order.Size);
    }

    [Fact]
    public async Task Market_order_omits_price_and_time_in_force()
    {
        var transport = new FakeTransport().EnqueueResult(OrderJson);
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.MarketOrder("SPY-USDC", OrderSide.Sell, 2m));

        using var body = JsonDocument.Parse(transport.Requests[0].Body);
        Assert.False(body.RootElement.TryGetProperty("price", out _));
        Assert.False(body.RootElement.TryGetProperty("timeInForce", out _));
        Assert.Equal("market", body.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Client_order_id_lookup_uses_client_prefix_and_is_signed_as_sent()
    {
        var transport = new FakeTransport().EnqueueResult(OrderJson);
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await client.Trading.GetOrderAsync(OrderRef.Client("my-order_1"));

        var request = transport.Requests[0];
        Assert.Equal("/v1/spot/orders/client:my-order_1", request.PathAndQuery);
        Assert.Equal(OndoSigner.SignRest(TestClients.Secret, request.Header("ONDO-TIMESTAMP")!, "GET", request.PathAndQuery, []), request.Header("ONDO-SIGN"));
    }

    [Fact]
    public async Task Batch_cancel_encodes_each_id_and_joins_with_commas()
    {
        var transport = new FakeTransport().EnqueueResult("""{"successfulCancels":[],"failedCancels":[{"orderId":"abc","error":"not found","errorCode":"order_not_found"}]}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var result = await client.Trading.CancelBatchAsync([OrderRef.Id("abc"), OrderRef.Client("my-order_1")]);

        var request = transport.Requests[0];
        Assert.Equal("DELETE", request.Method);
        Assert.Equal("/v1/spot/orders/batch?orderIDs=abc,client%3Amy-order_1", request.PathAndQuery);
        Assert.Empty(request.Body);
        Assert.Equal(OndoSigner.SignRest(TestClients.Secret, request.Header("ONDO-TIMESTAMP")!, "DELETE", request.PathAndQuery, []), request.Header("ONDO-SIGN"));
        Assert.Equal("order_not_found", Assert.Single(result.FailedCancels).ErrorCode);
    }

    [Fact]
    public async Task Order_query_uses_documented_parameter_names_and_units()
    {
        var transport = new FakeTransport().Enqueue(HttpStatusCode.OK, """{"success":true,"result":null,"pageInfo":{"prevCursor":"","nextCursor":""}}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var page = await client.Trading.GetOrdersAsync(new SpotOrderQuery
        {
            Market = "SPY-USDC",
            Status = SpotOrderStatusFilter.FullyFilled,
            OrderTypes = [OrderType.Limit, OrderType.Market],
            StartTime = DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_123),
            Limit = 50,
        });

        Assert.Equal("/v1/spot/orders?limit=50&market=SPY-USDC&status=fullyFilled&orderType=limit,market&startTime=1700000000123", transport.Requests[0].PathAndQuery);
        Assert.Empty(page.Items);
        Assert.False(page.HasMore);
    }

    [Fact]
    public async Task Enumerate_follows_next_cursor_until_empty_even_after_short_pages()
    {
        var transport = new FakeTransport()
            .Enqueue(HttpStatusCode.OK, """{"success":true,"result":[{"id":"f1","orderId":"o1","market":"SPY-USDC","price":"1","size":"1","side":"buy","filledCost":"1","fee":"0","time":"2026-11-26T10:00:00Z","isMaker":true}],"pageInfo":{"nextCursor":"c 2"}}""")
            .Enqueue(HttpStatusCode.OK, """{"success":true,"result":[{"id":"f2","orderId":"o1","market":"SPY-USDC","price":"1","size":"1","side":"buy","filledCost":"1","fee":"0","time":"2026-11-26T10:00:01Z","isMaker":false}],"pageInfo":{"nextCursor":""}}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var fills = new List<SpotFill>();
        await foreach (var fill in client.Trading.EnumerateFillsAsync(new SpotFillQuery { Market = "SPY-USDC" }))
        {
            fills.Add(fill);
        }

        Assert.Equal(["f1", "f2"], fills.Select(f => f.Id));
        Assert.Equal("/v1/spot/fills?cursor=c%202&market=SPY-USDC", transport.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task Get_requests_are_retried_with_a_fresh_signature()
    {
        var transport = new FakeTransport()
            .Enqueue(HttpStatusCode.ServiceUnavailable, "{}", r => r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.Zero))
            .Enqueue(HttpStatusCode.OK, """{"success":true,"result":[]}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var balances = await client.Balances.GetBalancesAsync();

        Assert.Empty(balances);
        Assert.Equal(2, transport.Requests.Count);
        Assert.NotEqual(transport.Requests[0].Header("ONDO-TIMESTAMP"), transport.Requests[1].Header("ONDO-TIMESTAMP"));
        Assert.NotEqual(transport.Requests[0].Header("ONDO-SIGN"), transport.Requests[1].Header("ONDO-SIGN"));
        Assert.Single(transport.Requests[1].Headers, h => h.Key.Equals("ONDO-SIGN", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Writes_are_never_retried()
    {
        var transport = new FakeTransport()
            .Enqueue(HttpStatusCode.ServiceUnavailable, """{"success":false,"error":"busy","error_code":"server_is_busy"}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var ex = await Assert.ThrowsAsync<OndoApiException>(() => client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 1m)));

        Assert.Single(transport.Requests);
        Assert.Equal("server_is_busy", ex.ErrorCode);
    }

    [Fact]
    public async Task Redirects_are_not_followed()
    {
        var transport = new FakeTransport().Enqueue(HttpStatusCode.TemporaryRedirect, "", r => r.Headers.Location = new Uri("https://api.ondoperps.xyz/v1/spot/orders/delayed"));
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var ex = await Assert.ThrowsAsync<OndoApiException>(() => client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 1m)));

        Assert.Single(transport.Requests);
        Assert.Equal(HttpStatusCode.TemporaryRedirect, ex.StatusCode);
    }

    [Fact]
    public async Task Auto_follow_delayed_path_resends_once_with_new_signature()
    {
        var transport = new FakeTransport()
            .Enqueue(HttpStatusCode.BadRequest, """{"success":false,"error":"use the delayed path","error_code":"must_use_delayed_path"}""")
            .EnqueueResult(OrderJson);
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.AutoFollowDelayedPath = true);

        await client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 1m));

        Assert.Equal(["/v1/spot/orders", "/v1/spot/orders/delayed"], transport.Requests.Select(r => r.PathAndQuery));
        Assert.Equal(transport.Requests[0].BodyText, transport.Requests[1].BodyText);
        Assert.NotEqual(transport.Requests[0].Header("ONDO-SIGN"), transport.Requests[1].Header("ONDO-SIGN"));
    }

    [Fact]
    public async Task Public_endpoints_are_not_signed()
    {
        var transport = new FakeTransport().EnqueueResult("""{"market":"SPY-USDC","time":"2026-11-26T10:00:00Z","bids":[["600.1","2"]],"asks":null}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var book = await client.MarketData.GetOrderBookAsync("SPY-USDC", depth: 5);

        Assert.Null(transport.Requests[0].Header("ONDO-SIGN"));
        Assert.Equal("/v1/spot/depth?market=SPY-USDC&depth=5", transport.Requests[0].PathAndQuery);
        Assert.Equal(new BookLevel(600.1m, 2m), Assert.Single(book.Bids));
        Assert.Empty(book.Asks);
    }

    [Fact]
    public async Task Jwt_credentials_send_a_bearer_token()
    {
        var transport = new FakeTransport().EnqueueResult("[]");
        using var client = TestClients.Create(transport, JwtCredentials.FromToken("jwt-123"));

        await client.ApiKeys.ListAsync();

        Assert.Equal("Bearer jwt-123", transport.Requests[0].Header("Authorization"));
        Assert.Null(transport.Requests[0].Header("ONDO-SIGN"));
    }

    [Fact]
    public async Task Api_key_management_with_an_api_key_fails_before_sending()
    {
        var transport = new FakeTransport();
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await Assert.ThrowsAsync<OndoCredentialModeException>(() => client.ApiKeys.ListAsync());
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task Private_endpoint_without_credentials_fails_before_sending()
    {
        var transport = new FakeTransport();
        using var client = TestClients.Create(transport);

        await Assert.ThrowsAsync<OndoCredentialModeException>(() => client.Balances.GetBalancesAsync());
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task With_credentials_signs_with_the_other_key()
    {
        var transport = new FakeTransport();
        using var client = TestClients.Create(transport, TestClients.ApiKey);
        var other = client.WithCredentials(new ApiKeyCredentials("ondoKeyId_other", "ondoApiSecret_other"));

        await client.Balances.GetBalancesAsync();
        await other.Balances.GetBalancesAsync();

        Assert.Equal(TestClients.KeyId, transport.Requests[0].Header("ONDO-KEY-ID"));
        Assert.Equal("ondoKeyId_other", transport.Requests[1].Header("ONDO-KEY-ID"));
        var second = transport.Requests[1];
        Assert.Equal(OndoSigner.SignRest("ondoApiSecret_other", second.Header("ONDO-TIMESTAMP")!, "GET", second.PathAndQuery, []), second.Header("ONDO-SIGN"));
    }

    [Fact]
    public async Task Delete_with_json_body_signs_the_body()
    {
        var transport = new FakeTransport();
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await client.Wallet.DeleteAddressBookEntryAsync("0xabc");

        var request = transport.Requests[0];
        Assert.Equal("DELETE", request.Method);
        Assert.Equal("""{"withdrawalAddress":"0xabc"}""", request.BodyText);
        Assert.Equal(OndoSigner.SignRest(TestClients.Secret, request.Header("ONDO-TIMESTAMP")!, "DELETE", request.PathAndQuery, request.Body), request.Header("ONDO-SIGN"));
    }

    [Fact]
    public async Task Candles_use_unix_seconds_and_rest_resolutions()
    {
        var transport = new FakeTransport().EnqueueResult("""[{"startTime":"2026-11-26T10:00:00Z","open":"1","high":"2","low":"0.5","close":"1.5","volume":"10"}]""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var candles = await client.MarketData.GetCandlesAsync("SPY-USDC", CandleResolution.OneHour, DateTimeOffset.FromUnixTimeSeconds(1_764_201_600), countBack: 2);

        Assert.Equal("/v1/spot/candles?market=SPY-USDC&resolution=60&to=1764201600&countback=2", transport.Requests[0].PathAndQuery);
        Assert.Equal(1.5m, Assert.Single(candles).Close);
    }

    [Fact]
    public async Task Sandbox_calls_fail_against_production()
    {
        var transport = new FakeTransport();
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Sandbox.DepositAsync("USDC", 100m, new WalletKey(WalletType.Spot, "1"), ChainId.EthereumSepolia));
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task Sandbox_deposit_resolves_the_account_id()
    {
        var transport = new FakeTransport()
            .EnqueueResult("""{"accountID":"10458932786832481","identifier":"0xabc","authType":"web3","accountState":"open","withdrawalFeeUSD":"0","termsVersion":1,"termsUnixSecs":1,"privacyVersion":1,"privacyUnixSecs":1,"marketingConsent":""}""")
            .EnqueueResult("""{"deposit_address":"0xdef","txn_hash":"0x1"}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.Environment = OndoEnvironment.Sandbox);

        await client.Sandbox.DepositAsync("USDC", 100m, new WalletKey(WalletType.Main), ChainId.EthereumSepolia);

        Assert.Equal("/v1/account", transport.Requests[0].PathAndQuery);
        using var body = JsonDocument.Parse(transport.Requests[1].Body);
        Assert.Equal("10458932786832481", body.RootElement.GetProperty("deposit_destination").GetProperty("id").GetString());
        Assert.Equal("main", body.RootElement.GetProperty("deposit_destination").GetProperty("wallet").GetString());
        Assert.Equal("eth-sepolia", body.RootElement.GetProperty("chain_id").GetString());
        Assert.Equal("100", body.RootElement.GetProperty("amount").GetString());
    }
}
