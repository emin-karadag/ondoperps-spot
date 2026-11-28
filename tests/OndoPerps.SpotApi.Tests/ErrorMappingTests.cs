using System.Net;
using System.Net.Http.Headers;

using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.Tests.Infrastructure;

namespace OndoPerps.SpotApi.Tests;

public sealed class ErrorMappingTests
{
    [Fact]
    public async Task Bad_request_maps_error_code_and_message()
    {
        var transport = new FakeTransport().Enqueue(HttpStatusCode.BadRequest, """{"success":false,"error":"Insufficient funds","error_code":"insufficient_funds"}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var ex = await Assert.ThrowsAsync<OndoApiException>(() => client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.LimitOrder("SPY-USDC", OrderSide.Buy, 1m, 1m)));

        Assert.Equal(OndoErrorCodes.InsufficientFunds, ex.ErrorCode);
        Assert.Equal("Insufficient funds", ex.ErrorMessage);
        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
        Assert.Equal("POST", ex.RequestMethod);
        Assert.Equal("/v1/spot/orders", ex.RequestPath);
    }

    [Fact]
    public async Task Unauthorized_maps_to_authentication_exception_with_hint()
    {
        var transport = new FakeTransport().Enqueue(HttpStatusCode.Forbidden, """{"success":false,"error":"scope","error_code":"key_doesnt_have_scope"}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var ex = await Assert.ThrowsAsync<OndoAuthenticationException>(() => client.Balances.TransferAsync(SpotTransferRequest.Create(WalletType.Main, WalletType.Spot, "USDC", 10m)));

        Assert.Equal(OndoErrorCodes.KeyDoesntHaveScope, ex.ErrorCode);
        Assert.Contains("transfer", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Too_many_requests_exposes_retry_after()
    {
        var transport = new FakeTransport();
        transport.Fallback = _ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Content = new StringContent("""{"success":false,"error":"slow down","error_code":"too_many_requests"}"""),
            };
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(0));
            return response;
        };
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.MaxGetRetries = 0);

        var ex = await Assert.ThrowsAsync<OndoRateLimitException>(() => client.Balances.GetBalancesAsync());

        Assert.False(ex.IsClientSide);
        Assert.Equal(TimeSpan.Zero, ex.RetryAfter);
    }

    [Fact]
    public async Task Stale_amend_version_maps_to_dedicated_exception()
    {
        var transport = new FakeTransport().Enqueue(HttpStatusCode.Conflict, """{"success":false,"error":"version mismatch","error_code":"amend_version_mismatch"}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await Assert.ThrowsAsync<OndoAmendVersionMismatchException>(() =>
            client.Trading.AmendOrderAsync("o1", new AmendSpotOrderRequest { Price = 10m, Version = 0 }));
    }

    [Fact]
    public async Task Non_json_gateway_error_maps_to_transport_exception()
    {
        var transport = new FakeTransport();
        transport.Fallback = _ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>Bad gateway</html>") };
        using var client = TestClients.Create(transport, TestClients.ApiKey, o => o.MaxGetRetries = 0);

        var ex = await Assert.ThrowsAsync<OndoTransportException>(() => client.Balances.GetBalancesAsync());

        Assert.Equal(HttpStatusCode.BadGateway, ex.StatusCode);
        Assert.Contains("Bad gateway", ex.ResponseBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Success_false_with_ok_status_is_an_error()
    {
        var transport = new FakeTransport().Enqueue(HttpStatusCode.OK, """{"success":false,"error":"Market disabled","error_code":"trading_disabled"}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        var ex = await Assert.ThrowsAsync<OndoApiException>(() => client.Trading.CancelAllAsync("SPY-USDC"));

        Assert.Equal(OndoErrorCodes.TradingDisabled, ex.ErrorCode);
        Assert.Equal("/v1/spot/orders?market=SPY-USDC", ex.RequestPath);
    }

    [Fact]
    public async Task Cancel_with_omitted_result_succeeds()
    {
        var transport = new FakeTransport().Enqueue(HttpStatusCode.OK, """{"success":true}""");
        using var client = TestClients.Create(transport, TestClients.ApiKey);

        await client.Trading.CancelOrderAsync(OrderRef.Id("o1"));

        Assert.Equal("/v1/spot/orders/o1", transport.Requests[0].PathAndQuery);
    }
}
