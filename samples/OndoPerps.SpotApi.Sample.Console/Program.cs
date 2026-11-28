// OndoPerps.SpotApi sample (read-only).
//
// Configure an API key created in the Ondo Perps web app (Account → API Keys) with user secrets:
//   dotnet user-secrets set "OndoPerps:Spot:ApiKeyId" "ondoKeyId_..."
//   dotnet user-secrets set "OndoPerps:Spot:ApiSecret" "ondoApiSecret_..."
// Without a key, only public market data is shown.

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using OndoPerps.SpotApi;
using OndoPerps.SpotApi.Models;

var builder = Host.CreateApplicationBuilder(args);

// The host loads user secrets only in the Development environment; load them in any environment for this sample.
// Environment variables (OndoPerps__Spot__ApiKeyId, OndoPerps__Spot__ApiSecret) and command-line arguments still take precedence.
if (!builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets(typeof(Program).Assembly, optional: true);
    builder.Configuration.AddEnvironmentVariables();
    builder.Configuration.AddCommandLine(args);
}

builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Services.AddOndoPerpsSpot(builder.Configuration.GetSection(OndoSpotClientOptions.DefaultSectionName));
using var host = builder.Build();

var client = host.Services.GetRequiredService<IOndoSpotClient>();
using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
var ct = cts.Token;

// 1. Public market data
var markets = await client.MarketData.GetMarketsAsync(ct);
Console.WriteLine($"{markets.TradingPairs.Count} Spot markets");
foreach (var pair in markets.TradingPairs.Take(5))
{
    Console.WriteLine($"  {pair.Market,-14} size step {pair.BaseIncrement}, price step {pair.QuoteIncrement}, taker fee {pair.TakerFee:P3}");
}

var market = markets.TradingPairs.First(p => !p.Disabled).Market;
var book = await client.MarketData.GetOrderBookAsync(market, depth: 3, ct);
Console.WriteLine($"{market} best bid {Best(book.Bids)}, best ask {Best(book.Asks)}");

// 2. Private, read-only account data (requires an API key; View permission is enough)
if (client.Credentials is null)
{
    Console.WriteLine("No API key configured: skipping balances and orders. Set OndoPerps:Spot:ApiKeyId and OndoPerps:Spot:ApiSecret (user secrets or environment variables).");
}
else
{
    foreach (var balance in await client.Balances.GetBalancesAsync(ct))
    {
        Console.WriteLine($"  {balance.Coin,-8} total {balance.Total} free {balance.Free} reserved {balance.Reserved}");
    }

    var open = await client.Trading.GetOpenOrdersAsync(cancellationToken: ct);
    Console.WriteLine($"{open.Count} open Spot orders");

    // Placing an order needs the Trade permission and spends real funds. Example:
    //
    // var pair = markets.Find(market)!;
    // var order = await client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.LimitOrder(
    //     market, OrderSide.Buy, size: pair.AlignSize(1m), price: pair.AlignPrice(book.Bids[0].Price * 0.9m),
    //     postOnly: true, clientOrderId: $"sample-{Guid.NewGuid():N}"), ct);
    // await client.Trading.CancelOrderAsync(OrderRef.Id(order.OrderId), ct);
}

// 3. WebSocket: stream top-of-book updates for 10 seconds
await using var socket = client.CreateSocketClient();
await socket.ConnectAsync(ct);
await using var topOfBook = await socket.SubscribeTopOfBookAsync([market], ct);
using var streamTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
streamTimeout.CancelAfter(TimeSpan.FromSeconds(10));
try
{
    await foreach (var snapshot in topOfBook.WithCancellation(streamTimeout.Token))
    {
        Console.WriteLine($"[ws] {snapshot.Market} bid {Best(snapshot.Bids)} ask {Best(snapshot.Asks)}");
    }
}
catch (OperationCanceledException) when (!ct.IsCancellationRequested)
{
    // Done streaming.
}

static string Best(IReadOnlyList<BookLevel> levels) => levels.Count > 0 ? levels[0].Price.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-";
