using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.WebSockets;

namespace OndoPerps.SpotApi.IntegrationTests;

public sealed class PublicLiveTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Status_and_hello_respond()
    {
        using var client = Live.PublicClient();
        _ = await client.System.GetStatusAsync(Ct);
        Assert.True(await client.System.PingAsync(Ct));
    }

    [Fact]
    public async Task Markets_list_spot_pairs_with_increments()
    {
        using var client = Live.PublicClient();
        var markets = await client.MarketData.GetMarketsAsync(Ct);

        Assert.NotEmpty(markets.TradingPairs);
        Assert.All(markets.TradingPairs, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Market));
            Assert.True(p.BaseIncrement > 0, p.Market);
            Assert.True(p.QuoteIncrement > 0, p.Market);
        });
        Assert.NotEmpty(markets.Tokens);
        TestContext.Current.SendDiagnosticMessage($"Spot markets: {string.Join(", ", markets.TradingPairs.Select(p => p.Market))}");
    }

    [Fact]
    public async Task Tickers_order_book_and_trades_parse()
    {
        using var client = Live.PublicClient();
        var tickers = await client.MarketData.GetTickersAsync(includeSparkline: true, Ct);
        Assert.NotEmpty(tickers);

        var market = (await client.MarketData.GetMarketsAsync(Ct)).TradingPairs.First(p => !p.Disabled).Market;
        var book = await client.MarketData.GetOrderBookAsync(market, 5, Ct);
        Assert.Equal(market, book.Market);
        Assert.True(book.Bids.Count <= 5 && book.Asks.Count <= 5);
        Assert.All(book.Bids.Zip(book.Bids.Skip(1)), pair => Assert.True(pair.First.Price >= pair.Second.Price));

        var trades = await client.MarketData.GetTradesAsync(market, limit: 10, cancellationToken: Ct);
        Assert.True(trades.Items.Count <= 10);
    }

    [Fact]
    public async Task Public_websocket_subscription_is_acknowledged()
    {
        using var client = Live.PublicClient();
        var market = (await client.MarketData.GetMarketsAsync(Ct)).TradingPairs.First(p => !p.Disabled).Market;
        await using var socket = client.CreateSocketClient();
        await socket.ConnectAsync(Ct);

        await using var trades = await socket.SubscribeTradesAsync([market], numPastTrades: 5, Ct);
        await using var book = await socket.SubscribeTopOfBookAsync([market], Ct);

        Assert.IsType<SocketConnected>(socket.State);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var snapshot = await book.Reader.ReadAsync(timeout.Token);
            Assert.Equal(market, snapshot.Market);
        }
        catch (OperationCanceledException) when (!Ct.IsCancellationRequested)
        {
            TestContext.Current.SendDiagnosticMessage("No top-of-book update within 15 seconds (quiet market).");
        }
    }
}
