using System.Text.Json;

using OndoPerps.SpotApi.Internal.Serialization;
using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.Tests.Infrastructure;

namespace OndoPerps.SpotApi.Tests;

public sealed class TimeoutTests
{
    [Fact]
    public async Task Rate_limiter_queueing_does_not_count_against_the_request_timeout()
    {
        var transport = new FakeTransport();
        var options = new OndoSpotClientOptions { RequestTimeout = TimeSpan.FromSeconds(1) };
        options.RateLimit.PermitsPerSecond = 1;
        options.RateLimit.Burst = 1;
        using var client = OndoSpotClient.Create(options, TestClients.ApiKey, TimeProvider.System, transport);

        var calls = Enumerable.Range(0, 4).Select(_ => client.Balances.GetBalancesAsync()).ToArray();
        await Task.WhenAll(calls);

        Assert.Equal(4, transport.Requests.Count);
    }

    [Fact]
    public async Task Slow_attempt_throws_request_timeout()
    {
        var transport = new FakeTransport();
        transport.Delays.Enqueue(TimeSpan.FromSeconds(5));
        using var client = TestClients.Create(transport, TestClients.ApiKey, o =>
        {
            o.RequestTimeout = TimeSpan.FromMilliseconds(300);
            o.MaxGetRetries = 0;
        });

        var ex = await Assert.ThrowsAsync<OndoRequestTimeoutException>(() => client.Balances.GetBalancesAsync());

        Assert.Equal(TimeSpan.FromMilliseconds(300), ex.Timeout);
        Assert.Equal("/v1/spot/balances", ex.TimedOutPath);
    }

    [Fact]
    public async Task Timed_out_get_is_retried_with_a_new_signature()
    {
        var transport = new FakeTransport();
        transport.Delays.Enqueue(TimeSpan.FromSeconds(5));
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.RequestTimeout = TimeSpan.FromMilliseconds(300));

        await client.Balances.GetBalancesAsync();

        Assert.Equal(2, transport.Requests.Count);
        Assert.NotEqual(transport.Requests[0].Header("ONDO-SIGN"), transport.Requests[1].Header("ONDO-SIGN"));
    }

    [Fact]
    public async Task Timed_out_write_is_not_retried()
    {
        var transport = new FakeTransport();
        transport.Delays.Enqueue(TimeSpan.FromSeconds(5));
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.RequestTimeout = TimeSpan.FromMilliseconds(300));

        await Assert.ThrowsAsync<OndoRequestTimeoutException>(() => client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 1m)));

        Assert.Single(transport.Requests);
    }

    [Fact]
    public async Task Caller_cancellation_is_not_reported_as_timeout()
    {
        var transport = new FakeTransport();
        transport.Delays.Enqueue(TimeSpan.FromSeconds(5));
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.MaxGetRetries = 0);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.Balances.GetBalancesAsync(cts.Token));
    }

    [Fact]
    public void Empty_or_unknown_time_in_force_reads_as_null()
    {
        var empty = JsonSerializer.Deserialize("""{"orderId":"o1","side":"buy","type":"market","timeInForce":""}""", OndoJsonContext.Default.SpotOrder)!;
        var unknown = JsonSerializer.Deserialize("""{"orderId":"o2","side":"buy","type":"limit","timeInForce":"FOK"}""", OndoJsonContext.Default.SpotOrder)!;
        var ioc = JsonSerializer.Deserialize("""{"orderId":"o3","side":"buy","type":"limit","timeInForce":"IOC"}""", OndoJsonContext.Default.SpotOrder)!;

        Assert.Null(empty.TimeInForce);
        Assert.Null(unknown.TimeInForce);
        Assert.Equal(TimeInForce.ImmediateOrCancel, ioc.TimeInForce);
    }
}
