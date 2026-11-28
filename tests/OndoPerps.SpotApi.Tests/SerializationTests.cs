using System.Text.Json;

using OndoPerps.SpotApi.Internal.Serialization;
using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.Tests.Infrastructure;

namespace OndoPerps.SpotApi.Tests;

public sealed class SerializationTests
{
    [Fact]
    public void Spot_order_tolerates_nanosecond_timestamps_missing_fields_and_unknown_status()
    {
        const string json = """
            {"orderId":"197ec08e","side":"sell","price":"0","size":"10.00","market":"SPY-USDC","filledSize":"4.00",
             "filledCost":"2400.40","fee":"0.12","status":"partiallyCanceledSomething","createdAt":"2025-03-05T14:30:00Z",
             "amendedAt":"2026-10-20T08:25:52.581560822Z","type":"market","cancelReason":"selfMatchPrevention","futureField":{"x":1}}
            """;

        var order = JsonSerializer.Deserialize(json, OndoJsonContext.Default.SpotOrder)!;

        Assert.Equal(OrderSide.Sell, order.Side);
        Assert.Equal(OrderType.Market, order.Type);
        Assert.Null(order.TimeInForce);
        Assert.Null(order.LastFillSize);
        Assert.Equal(0, order.Version);
        Assert.Equal("partiallyCanceledSomething", order.Status.Value);
        Assert.False(order.Status.IsTerminal);
        Assert.Equal(new DateTimeOffset(2026, 10, 20, 8, 25, 52, TimeSpan.Zero).AddTicks(5815608), order.AmendedAt);
        Assert.Equal(600.1m, order.AveragePrice);
        Assert.Equal(6m, order.RemainingSize);
    }

    [Fact]
    public void Spot_order_status_known_values_round_trip()
    {
        var order = JsonSerializer.Deserialize("""{"status":"fullyfilled","side":"buy","type":"limit","version":3}""", OndoJsonContext.Default.SpotOrder)!;
        Assert.Equal(SpotOrderStatus.FullyFilled, order.Status);
        Assert.True(order.Status.IsTerminal);
        Assert.Equal(3, order.Version);
    }

    [Fact]
    public void Decimals_are_written_as_invariant_strings_and_nulls_are_omitted()
    {
        var request = new AmendSpotOrderRequest { Price = 0.0001m, Version = 2 };
        var json = JsonSerializer.Serialize(request, OndoJsonContext.Default.AmendSpotOrderRequest);
        Assert.Equal("""{"price":"0.0001","version":2}""", json);
    }

    [Fact]
    public void Ticker_accepts_empty_decimal_strings_as_null()
    {
        var tickers = JsonSerializer.Deserialize("""[{"market":"SPY-USDC","lastPrice":"","bid":"600.5","disabled":true,"sparkline":{"price":["1","2"]}}]""", OndoJsonContext.Default.ListSpotTicker)!;
        var ticker = Assert.Single(tickers);
        Assert.Null(ticker.LastPrice);
        Assert.Equal(600.5m, ticker.Bid);
        Assert.True(ticker.Disabled);
        Assert.Equal([1m, 2m], ticker.Sparkline!.Prices);
    }

    [Fact]
    public void Markets_map_only_spot_pairs_and_accept_both_network_shapes()
    {
        const string json = """
            {"perps":{"tradingPairs":[{"market":"AAPL-USD.P"}]},
             "spot":{"tradingPairs":[{"market":"SPY-USDC","pair":{"base":"SPY","quote":"USDC"},"baseIncrement":"0.001","quoteIncrement":"0.01","makerFee":"0.0002","takerFee":"0.0006"}]},
             "tokenConfig":[
               {"id":"USDC","decimals":6,"networks":{"ethereum":{"contractAddress":"0xa0b8","contractDecimals":6}}},
               {"id":"SPY","decimals":9,"ledgerUnit":"shares","custodiedAs":"SPYon","sharesMultiplier":"1.02","networks":[{"network":"ethereum","contractAddress":"0xspy","contractDecimals":18}]}
             ]}
            """;

        var markets = JsonSerializer.Deserialize(json, OndoJsonContext.Default.MarketsResponse)!;

        var pair = Assert.Single(markets.Spot!.TradingPairs!);
        Assert.Equal("SPY-USDC", pair.Market);
        Assert.Equal(0.0006m, pair.TakerFee);
        Assert.Equal("0xa0b8", markets.TokenConfig![0].Networks["ethereum"].ContractAddress);
        Assert.Equal("ethereum", markets.TokenConfig[0].Networks["ethereum"].Network);
        Assert.Equal(18, markets.TokenConfig[1].Networks["ethereum"].ContractDecimals);
        Assert.Equal(1.02m, markets.TokenConfig[1].SharesMultiplier);
    }

    [Fact]
    public void Trading_pair_helpers_align_to_increments()
    {
        var pair = new SpotTradingPair { Market = "SPY-USDC", BaseIncrement = 0.001m, QuoteIncrement = 0.01m };

        Assert.Equal(1.234m, pair.AlignSize(1.2349m));
        Assert.Equal(600.12m, pair.AlignPrice(600.129m));
        Assert.Equal(600.13m, pair.AlignPrice(600.121m, MidpointRounding.ToPositiveInfinity));
        Assert.True(pair.IsValidSize(0.001m));
        Assert.False(pair.IsValidSize(0.0015m));
        Assert.True(pair.IsValidPrice(600.12m));
        Assert.False(pair.IsValidPrice(600.125m));
        Assert.False(pair.IsValidPrice(10_000_000m));
    }

    [Fact]
    public void Udf_history_reads_number_arrays()
    {
        var history = JsonSerializer.Deserialize("""{"s":"ok","t":[1709648400],"o":[226.8],"h":[228.1],"l":[226.5],"c":[227.5],"v":[12345.67]}""", OndoJsonContext.Default.SpotPriceHistory)!;
        Assert.Equal("ok", history.Status);
        Assert.Equal(227.5m, Assert.Single(history.Close));
        Assert.Equal(1709648400L, Assert.Single(history.Times));
    }

    [Fact]
    public void Batch_place_result_reads_partial_success()
    {
        const string json = """
            {"addedOrders":[{"orderId":"o1","side":"buy","type":"limit","status":"open"}],
             "failedOrders":[{"order":{"market":"SPY-USDC","side":"buy","type":"limit","size":"1","price":"9999999"},"error":"price out of bounds","errorCode":"order_price_outside_safe_bounds"}]}
            """;
        var result = JsonSerializer.Deserialize(json, OndoJsonContext.Default.SpotBatchPlaceResult)!;
        Assert.Single(result.AddedOrders);
        var failed = Assert.Single(result.FailedOrders);
        Assert.Equal(OndoErrorCodes.OrderPriceOutsideSafeBounds, failed.ErrorCode);
        Assert.Equal(9_999_999m, failed.Order!.Price);
    }

    [Fact]
    public void Wallet_records_tolerate_loose_types()
    {
        var deposit = JsonSerializer.Deserialize("""{"coin":"USDC","size":"1000.00","status":"confirmed","txid":"0x1","fromAddress":"0x2","time":"2026-11-26T10:00:00.123456Z","accountId":10458932786832481,"chainId":"1","usdValue":"1000","logIndex":7}""", OndoJsonContext.Default.WalletDeposit)!;
        Assert.Equal(DepositStatus.Confirmed, deposit.Status);
        Assert.Equal("10458932786832481", deposit.AccountId);
        Assert.Equal("1", deposit.ChainId!.Value.Value);
        Assert.Equal("7", deposit.LogIndex);

        var withdrawal = JsonSerializer.Deserialize("""{"coin":"USDC","size":"5","status":"pending","withdrawal_id":"w1","customer_withdrawal_id":"c1","time":"2026-11-26T10:00:00Z","from":{"id":"1","wallet":"spot"}}""", OndoJsonContext.Default.WalletWithdrawal)!;
        Assert.Equal(WalletType.Spot, withdrawal.From!.Wallet);
        Assert.Equal(WithdrawalStatus.Pending, withdrawal.Status);
    }

    [Fact]
    public void Transfer_request_serializes_wallets_without_account_id()
    {
        var json = JsonSerializer.Serialize(SpotTransferRequest.Create(WalletType.Margin, WalletType.Spot, "USDC", 1000m), OndoJsonContext.Default.SpotTransferRequest);
        Assert.Equal("""{"from":{"wallet":"margin"},"to":{"wallet":"spot"},"symbol":"USDC","amount":"1000"}""", json);
    }

    [Fact]
    public async Task Markets_client_exposes_spot_markets()
    {
        var transport = new FakeTransport().EnqueueResult("""{"spot":{"tradingPairs":[{"market":"QQQ-USDC","pair":{"base":"QQQ","quote":"USDC"}}]},"tokenConfig":[{"id":"QQQ"}]}""");
        using var client = TestClients.Create(transport);

        var markets = await client.MarketData.GetMarketsAsync();

        Assert.NotNull(markets.Find("QQQ-USDC"));
        Assert.NotNull(markets.FindToken("qqq"));
        Assert.Null(transport.Requests[0].Header("ONDO-SIGN"));
    }
}
