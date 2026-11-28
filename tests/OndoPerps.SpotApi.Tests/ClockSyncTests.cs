using System.Globalization;
using System.Net;

using OndoPerps.SpotApi.Internal;
using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.Tests.Infrastructure;

namespace OndoPerps.SpotApi.Tests;

public sealed class ClockSyncTests
{
    // TestClients uses a clock starting at this instant; the simulated server is 2 seconds behind it.
    private const long LocalStart = 1_764_201_600_000;
    private const long ServerNow = LocalStart - 2_000;

    private static string TooFarBody(long serverNow) =>
        $$"""{"success":false,"error":"timestamp too far in the future. current time unixMilli {{serverNow}}, timestamp {{serverNow + 2000}}","error_code":"timestamp_too_far"}""";

    [Fact]
    public async Task Rejected_timestamp_is_corrected_and_the_request_is_resent_once()
    {
        var transport = new FakeTransport()
            .Enqueue(HttpStatusCode.Unauthorized, TooFarBody(ServerNow))
            .Enqueue(HttpStatusCode.OK, """{"success":true,"result":[]}""")
            .Enqueue(HttpStatusCode.OK, """{"success":true,"result":[]}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.MaxGetRetries = 0);

        await client.Balances.GetBalancesAsync();
        await client.Balances.GetBalancesAsync();

        Assert.Equal(3, transport.Requests.Count);
        var corrected = long.Parse(transport.Requests[1].Header("ONDO-TIMESTAMP")!, CultureInfo.InvariantCulture);
        var later = long.Parse(transport.Requests[2].Header("ONDO-TIMESTAMP")!, CultureInfo.InvariantCulture);
        Assert.InRange(corrected, ServerNow - 300, ServerNow);
        Assert.InRange(later, ServerNow - 300, ServerNow);
        Assert.InRange(client.LearnedClockOffset.TotalMilliseconds, -2_300, -2_200);
        Assert.Equal(
            OndoSigner.SignRest(TestClients.Secret, transport.Requests[1].Header("ONDO-TIMESTAMP")!, "GET", "/v1/spot/balances", []),
            transport.Requests[1].Header("ONDO-SIGN"));
    }

    [Fact]
    public async Task Writes_rejected_for_their_timestamp_are_resent_once()
    {
        var transport = new FakeTransport()
            .Enqueue(HttpStatusCode.Unauthorized, TooFarBody(ServerNow))
            .EnqueueResult("""{"orderId":"o1","side":"buy","type":"limit","status":"open"}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var order = await client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 1m));

        Assert.Equal("o1", order.OrderId);
        Assert.Equal(2, transport.Requests.Count);
        Assert.Equal(transport.Requests[0].BodyText, transport.Requests[1].BodyText);
        Assert.NotEqual(transport.Requests[0].Header("ONDO-SIGN"), transport.Requests[1].Header("ONDO-SIGN"));
    }

    [Fact]
    public async Task Only_one_correction_attempt_is_made()
    {
        var transport = new FakeTransport()
            .Enqueue(HttpStatusCode.Unauthorized, TooFarBody(ServerNow))
            .Enqueue(HttpStatusCode.Unauthorized, TooFarBody(ServerNow - 60_000));
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.MaxGetRetries = 0);

        var ex = await Assert.ThrowsAsync<OndoAuthenticationException>(() => client.Balances.GetBalancesAsync());

        Assert.Equal(OndoErrorCodes.TimestampTooFar, ex.ErrorCode);
        Assert.Equal(2, transport.Requests.Count);
    }

    [Fact]
    public async Task Disabled_auto_sync_surfaces_the_error()
    {
        var transport = new FakeTransport().Enqueue(HttpStatusCode.Unauthorized, TooFarBody(ServerNow));
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.AutoSyncClock = false);

        await Assert.ThrowsAsync<OndoAuthenticationException>(() => client.Balances.GetBalancesAsync());

        Assert.Single(transport.Requests);
        Assert.Equal(TimeSpan.Zero, client.LearnedClockOffset);
    }

    [Fact]
    public async Task Date_header_is_used_when_the_server_time_is_not_in_the_message()
    {
        var serverDate = DateTimeOffset.FromUnixTimeMilliseconds(ServerNow - 500);
        var transport = new FakeTransport()
            .Enqueue(HttpStatusCode.Unauthorized, """{"success":false,"error":"timestamp rejected","error_code":"timestamp_too_far"}""", r => r.Headers.Date = serverDate)
            .Enqueue(HttpStatusCode.OK, """{"success":true,"result":[]}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await client.Balances.GetBalancesAsync();

        var corrected = long.Parse(transport.Requests[1].Header("ONDO-TIMESTAMP")!, CultureInfo.InvariantCulture);
        Assert.InRange(corrected, serverDate.ToUnixTimeMilliseconds() - 1_300, serverDate.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task Other_authentication_errors_are_not_retried()
    {
        var transport = new FakeTransport().Enqueue(HttpStatusCode.Unauthorized, """{"success":false,"error":"bad signature","error_code":"signature_mismatch"}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await Assert.ThrowsAsync<OndoAuthenticationException>(() => client.Balances.GetBalancesAsync());

        Assert.Single(transport.Requests);
    }

    [Theory]
    [InlineData("timestamp too far in the future. current time unixMilli 1795812508536, timestamp 1795812509570", 1795812508536)]
    [InlineData("timestamp too far in the past. current time unixMilli: 1795812508536", 1795812508536)]
    public void Server_time_is_parsed_from_the_error_message(string message, long expected)
    {
        Assert.True(OndoClock.TryParseServerTime(message, out var parsed));
        Assert.Equal(expected, parsed);
    }
}
