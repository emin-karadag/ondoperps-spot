using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.WebSockets;

namespace OndoPerps.SpotApi.IntegrationTests;

/// <summary>Read-only private calls. Nothing here places orders, moves funds or withdraws.</summary>
public sealed class PrivateLiveTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Account_balances_and_counts()
    {
        using var client = Live.PrivateClient();
        var account = await client.Account.GetAccountAsync(Ct);
        Assert.False(string.IsNullOrWhiteSpace(account.AccountId));
        _ = await client.Account.GetOpenSpotOrderCountAsync(Ct);
        var balances = await client.Balances.GetBalancesAsync(Ct);
        Assert.All(balances, b => Assert.Equal(b.Total - b.Reserved, b.Free));
    }

    [Fact]
    public async Task Order_fill_and_transfer_history_pages()
    {
        using var client = Live.PrivateClient();
        _ = await client.Trading.GetOrdersAsync(new SpotOrderQuery { Status = SpotOrderStatusFilter.Open, Limit = 10 }, Ct);
        _ = await client.Trading.GetOrdersAsync(new SpotOrderQuery { OrderTypes = [OrderType.Limit, OrderType.Market], Limit = 10 }, Ct);
        _ = await client.Trading.GetFillsAsync(new SpotFillQuery { Limit = 10 }, Ct);
        _ = await client.Balances.GetTransfersAsync(new SpotTransferQuery { Limit = 10 }, Ct);
    }

    [Fact]
    public async Task Unknown_client_order_id_is_not_found_rather_than_a_signature_error()
    {
        using var client = Live.PrivateClient();
        var ex = await Assert.ThrowsAnyAsync<OndoApiException>(() => client.Trading.GetOrderAsync(OrderRef.Client("sdk-live-test-" + Guid.NewGuid().ToString("N")), Ct));
        Assert.IsNotType<OndoAuthenticationException>(ex);
        TestContext.Current.SendDiagnosticMessage($"Lookup of an unknown client order ID returned {(int?)ex.StatusCode} {ex.ErrorCode}.");
    }

    [Fact]
    public async Task Wallet_reads_and_signed_post_body()
    {
        using var client = Live.PrivateClient();
        _ = await client.Wallet.ListDepositsAsync(Ct);
        _ = await client.Wallet.ListWithdrawalsAsync(Ct);
        _ = await client.Wallet.GetWithdrawalLimitsAsync(Ct);
        _ = await client.Wallet.GetAddressBookAsync(Ct);

        // A signed POST body whose shape is certain to be valid, returned as a CSV stream.
        await using (var csv = await client.Wallet.ExportDepositsCsvAsync(DateTimeOffset.UtcNow.AddDays(-30), DateTimeOffset.UtcNow, Ct))
        using (var reader = new StreamReader(csv))
        {
            var header = await reader.ReadLineAsync(Ct);
            TestContext.Current.SendDiagnosticMessage($"Deposits CSV header: {header}");
        }

        // The body shape of this endpoint is less certain: only require that signing was accepted.
        try
        {
            _ = await client.Wallet.ListDepositAddressesAsync(["USDC"], cancellationToken: Ct);
        }
        catch (OndoApiException ex) when (ex is not OndoAuthenticationException)
        {
            TestContext.Current.SendDiagnosticMessage($"deposit_address/list returned {(int?)ex.StatusCode} {ex.ErrorCode}: {ex.ErrorMessage}");
        }
    }

    [Fact]
    public async Task Authenticated_market_data()
    {
        using var client = Live.PrivateClient();
        var market = (await client.MarketData.GetMarketsAsync(Ct)).TradingPairs.First(p => !p.Disabled).Market;
        var candles = await client.MarketData.GetCandlesAsync(market, CandleResolution.OneHour, DateTimeOffset.UtcNow, countBack: 5, cancellationToken: Ct);
        Assert.True(candles.Count <= 5);
        var history = await client.MarketData.GetPriceHistoryAsync(market, CandleResolution.OneDay, DateTimeOffset.UtcNow, countBack: 3, cancellationToken: Ct);
        Assert.Contains(history.Status, (string[])["ok", "no_data"]);
        _ = await client.MarketData.GetSymbolInfoAsync(Ct);
    }

    [Fact]
    public async Task Clock_running_ahead_is_corrected_automatically()
    {
        using var reference = Live.PrivateClient();
        var options = Live.Options();
        options.ClockSkew = TimeSpan.FromSeconds(3); // Pretend the local clock is 3 s ahead of the server.

        using var client = OndoSpotClient.Create(options);
        _ = await client.Balances.GetBalancesAsync(Ct);
        TestContext.Current.SendDiagnosticMessage($"REST learned clock offset: {client.LearnedClockOffset.TotalMilliseconds:0} ms");
        Assert.InRange(client.LearnedClockOffset.TotalSeconds, -5, -2);

        await using var socket = new OndoPerps.SpotApi.WebSockets.OndoSpotSocketClient(options);
        await socket.ConnectAsync(Ct);
        await socket.LoginAsync(Ct);
        Assert.True(socket.IsLoggedIn);
    }

    [Fact]
    public async Task Websocket_login_and_private_subscriptions()
    {
        using var client = Live.PrivateClient();
        await using var socket = client.CreateSocketClient();
        await socket.ConnectAsync(Ct);
        await socket.LoginAsync(Ct);
        Assert.True(socket.IsLoggedIn);

        await using var orders = await socket.SubscribeOrdersAsync(cancellationToken: Ct);
        await using var fills = await socket.SubscribeFillsAsync(cancellationToken: Ct);
        try
        {
            await using var balances = await socket.SubscribeBalancesAsync(Ct);
        }
        catch (OndoSocketException ex) when (ex.IsChannelUnsupported)
        {
            TestContext.Current.SendDiagnosticMessage("balanceSpot is not enabled for this account.");
        }
    }
}
