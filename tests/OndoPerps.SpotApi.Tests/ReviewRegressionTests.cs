using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using OndoPerps.SpotApi.Internal.Serialization;
using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.Tests.Infrastructure;

namespace OndoPerps.SpotApi.Tests;

/// <summary>Regression tests for issues found in code review.</summary>
public sealed class ReviewRegressionTests
{
    [Fact]
    public async Task Clock_sync_resend_waits_for_a_rate_limit_token()
    {
        var transport = new FakeTransport()
            .Enqueue(HttpStatusCode.Unauthorized, """{"success":false,"error":"timestamp too far in the future. current time unixMilli 1764201598000, timestamp 1764201600001","error_code":"timestamp_too_far"}""")
            .Enqueue(HttpStatusCode.OK, """{"success":true,"result":[]}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey, o =>
        {
            o.RateLimit.Enabled = true;
            o.RateLimit.PermitsPerSecond = 1;
            o.RateLimit.Burst = 1;
        });

        await client.Balances.GetBalancesAsync();

        Assert.Equal(2, transport.Requests.Count);
        Assert.True(transport.Requests[1].ReceivedAt - transport.Requests[0].ReceivedAt >= TimeSpan.FromMilliseconds(800), "The resend must wait for the rate limiter.");
    }

    [Fact]
    public void Null_extensible_values_do_not_fail_the_response()
    {
        var order = JsonSerializer.Deserialize("""{"orderId":"o1","side":"buy","type":"limit","status":null}""", OndoJsonContext.Default.SpotOrder)!;
        var transfer = JsonSerializer.Deserialize("""{"id":"t1","from":{"wallet":null},"symbol":"USDC","amount":"1","time":"2026-11-26T10:00:00Z","type":1}""", OndoJsonContext.Default.SpotTransfer)!;
        var deposit = JsonSerializer.Deserialize("""{"coin":"USDC","size":"1","status":"confirmed","time":"2026-11-26T10:00:00Z","chainId":null}""", OndoJsonContext.Default.WalletDeposit)!;

        Assert.Equal(string.Empty, order.Status.Value);
        Assert.Equal(string.Empty, transfer.From!.Wallet.Value);
        Assert.Null(deposit.ChainId);
    }

    [Fact]
    public void Short_book_levels_do_not_fail_the_snapshot()
    {
        var book = JsonSerializer.Deserialize("""{"market":"SPY-USDC","time":"2026-11-26T10:00:00Z","bids":[[],["600.5"],["600.4","2","extra"]],"asks":[]}""", OndoJsonContext.Default.SpotOrderBook)!;

        Assert.Equal([new BookLevel(0m, 0m), new BookLevel(600.5m, 0m), new BookLevel(600.4m, 2m)], book.Bids);
    }

    [Fact]
    public void Non_object_token_networks_are_skipped()
    {
        var markets = JsonSerializer.Deserialize("""{"tokenConfig":[{"id":"USDC","networks":{"ethereum":"0xabc","arbitrum":{"contractAddress":"0xdef"}}},{"id":"SPY","networks":["bad",{"network":"ethereum"}]}]}""", OndoJsonContext.Default.MarketsResponse)!;

        Assert.Equal(["arbitrum"], markets.TokenConfig![0].Networks.Keys);
        Assert.Equal(["ethereum"], markets.TokenConfig[1].Networks.Keys);
    }

    [Fact]
    public async Task Batch_cancel_rejects_empty_order_references()
    {
        var transport = new FakeTransport();
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await Assert.ThrowsAsync<ArgumentException>(() => client.Trading.CancelBatchAsync([OrderRef.Id("abc"), default]));
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task Transfer_between_the_same_wallet_is_rejected()
    {
        var transport = new FakeTransport();
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await Assert.ThrowsAsync<ArgumentException>(() => client.Balances.TransferAsync(SpotTransferRequest.Create(WalletType.Spot, WalletType.Spot, "USDC", 1m)));
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task Long_retry_after_is_surfaced_instead_of_retried()
    {
        var transport = new FakeTransport().Enqueue(
            HttpStatusCode.TooManyRequests,
            """{"success":false,"error":"slow down","error_code":"too_many_requests"}""",
            r => r.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(120)));
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var ex = await Assert.ThrowsAsync<OndoRateLimitException>(() => client.Balances.GetBalancesAsync());

        Assert.Single(transport.Requests);
        Assert.Equal(TimeSpan.FromSeconds(120), ex.RetryAfter);
    }
}
