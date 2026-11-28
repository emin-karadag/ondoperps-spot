using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.Tests.Infrastructure;

namespace OndoPerps.SpotApi.Tests;

public sealed class ValidationAndRateLimitTests
{
    [Theory]
    [InlineData("valid-ID_123", true)]
    [InlineData("has space", false)]
    [InlineData("has:colon", false)]
    [InlineData("", false)]
    public void Client_order_id_rules(string clientOrderId, bool valid)
    {
        var request = PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 1m, clientOrderId: clientOrderId);
        if (valid)
        {
            request.Validate();
        }
        else
        {
            Assert.Throws<ArgumentException>(request.Validate);
        }
    }

    [Fact]
    public void Client_order_id_longer_than_64_is_rejected() =>
        Assert.Throws<ArgumentException>(() => PlaceSpotOrderRequest.ValidateClientOrderId(new string('a', 65)));

    [Fact]
    public void Post_only_ioc_is_rejected() =>
        Assert.Throws<ArgumentException>(PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 1m, TimeInForce.ImmediateOrCancel, postOnly: true).Validate);

    [Fact]
    public void Market_order_with_price_is_rejected() =>
        Assert.Throws<ArgumentException>((PlaceSpotOrderRequest.MarketOrder("SPY-USDC", OrderSide.Buy, 1m) with { Price = 1m }).Validate);

    [Fact]
    public void Limit_price_must_be_below_ten_million() =>
        Assert.Throws<ArgumentException>(PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 10_000_000m).Validate);

    [Fact]
    public async Task Batch_sizes_are_validated_before_sending()
    {
        var transport = new FakeTransport();
        using var client = TestClients.Create(transport, TestClients.ApiKey);
        var orders = Enumerable.Range(0, 21).Select(_ => PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 1m)).ToList();

        await Assert.ThrowsAsync<ArgumentException>(() => client.Trading.PlaceBatchAsync(orders));
        await Assert.ThrowsAsync<ArgumentException>(() => client.Trading.CancelBatchAsync([]));
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task Amend_requires_a_change()
    {
        using var client = TestClients.Create(new FakeTransport(), TestClients.ApiKey);
        await Assert.ThrowsAsync<ArgumentException>(() => client.Trading.AmendOrderAsync("o1", new AmendSpotOrderRequest { Version = 0 }));
    }

    [Fact]
    public async Task Transfers_must_involve_the_spot_wallet()
    {
        using var client = TestClients.Create(new FakeTransport(), TestClients.ApiKey);
        await Assert.ThrowsAsync<ArgumentException>(() => client.Balances.TransferAsync(SpotTransferRequest.Create(WalletType.Main, WalletType.Margin, "USDC", 1m)));
    }

    [Fact]
    public async Task Rate_limiter_is_partitioned_per_api_key()
    {
        var transport = new FakeTransport();
        var options = new OndoSpotClientOptions();
        options.RateLimit.PermitsPerSecond = 1;
        options.RateLimit.Burst = 1;
        options.RateLimit.QueueLimit = 0;
        using var client = OndoSpotClient.Create(options, TestClients.ApiKey, TimeProvider.System, transport);
        var other = client.WithCredentials(new ApiKeyCredentials("ondoKeyId_other", "ondoApiSecret_other"));

        await client.Balances.GetBalancesAsync();
        var rejected = await Assert.ThrowsAsync<OndoRateLimitException>(() => client.Balances.GetBalancesAsync());
        await other.Balances.GetBalancesAsync();

        Assert.True(rejected.IsClientSide);
        Assert.Equal(2, transport.Requests.Count);
    }

    [Fact]
    public void Options_reject_non_https_addresses()
    {
        var options = new OndoSpotClientOptions { RestBaseAddress = new Uri("http://example.com/") };
        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    [Fact]
    public void Options_require_both_key_parts()
    {
        var options = new OndoSpotClientOptions { ApiKeyId = "ondoKeyId_x" };
        Assert.Throws<InvalidOperationException>(() => options.ResolveCredentials());
    }

    [Fact]
    public void Sandbox_environment_selects_sandbox_endpoints()
    {
        var options = new OndoSpotClientOptions { Environment = OndoEnvironment.Sandbox };
        Assert.Equal("https://api.ondoperps-sandbox.xyz/", options.ResolveRestBaseAddress().AbsoluteUri);
        Assert.Equal("wss://api.ondoperps-sandbox.xyz/ws", options.ResolveWebSocketAddress().AbsoluteUri);
    }
}
