![Ondo Perps logo](https://raw.githubusercontent.com/emin-karadag/ondoperps-spot/main/assets/logo.png)

# OndoPerps.SpotApi

**The strongly-typed .NET client for the [Ondo Perps](https://app.ondoperps.xyz) Spot API.**
Market data, trading, balances and real-time streams with a single API key.

[![NuGet](https://img.shields.io/nuget/vpre/OndoPerps.SpotApi?logo=nuget&label=NuGet&color=004880)](https://www.nuget.org/packages/OndoPerps.SpotApi)
[![Downloads](https://img.shields.io/nuget/dt/OndoPerps.SpotApi?logo=nuget&label=Downloads&color=004880)](https://www.nuget.org/packages/OndoPerps.SpotApi)
[![Build](https://github.com/emin-karadag/ondoperps-spot/actions/workflows/ci.yml/badge.svg)](https://github.com/emin-karadag/ondoperps-spot/actions/workflows/ci.yml)
[![.NET](https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet)](https://dotnet.microsoft.com/download/dotnet/11.0)
[![Native AOT](https://img.shields.io/badge/Native%20AOT-ready-2ea44f)](https://learn.microsoft.com/dotnet/core/deploying/native-aot/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://github.com/emin-karadag/ondoperps-spot/blob/main/LICENSE)

> **Note:** Unofficial community library. It is not affiliated with, endorsed by, or supported by Ondo.

---

## ✨ Why OndoPerps.SpotApi?

| | |
|---|---|
| 📈 **Spot trading** | Limit and market orders, amend, cancel, batch operations, order and fill history. |
| 🧩 **Complete** | Market data, balances, wallet transfers, deposits, withdrawals, address book and API keys. |
| 🔢 **Typed** | Prices and sizes are `decimal`, timestamps are `DateTimeOffset`, and every response is a typed model. |
| 🛡️ **Resilient** | Request signing, client-side rate limiting, safe retries, automatic clock synchronization and typed exceptions. |
| ⚡ **Real-time** | WebSocket streams for order books, trades, candles, orders, fills and balances. |
| 🔁 **Streaming** | `IAsyncEnumerable<T>` pagination fetches pages only as you read them. |
| 🧪 **Testable** | Dependency injection with `IHttpClientFactory`; every module is a mockable interface. |
| 🪶 **Lean** | Native AOT and trimming compatible, with only official Microsoft packages as dependencies. |

## 📦 Installation

```shell
dotnet add package OndoPerps.SpotApi --prerelease
```

Create an API key in the [Ondo Perps web app](https://app.ondoperps.xyz) under **Account → API Keys**. Enable **Trade** to place orders and **Transfer** to move funds between wallets. Keep the secret in user-secrets or an environment variable, never in source code.

## 🚀 Quick start

```csharp
using OndoPerps.SpotApi;
using OndoPerps.SpotApi.Models;

using var client = OndoSpotClient.Create("ondoKeyId_...", "ondoApiSecret_...");

// Spot balances
foreach (var balance in await client.Balances.GetBalancesAsync())
{
    Console.WriteLine($"{balance.Coin}: {balance.Free} available");
}

// Best bid and ask
var book = await client.MarketData.GetOrderBookAsync("SPY-USDC", depth: 5);
Console.WriteLine($"SPY-USDC  bid {book.Bids[0].Price}  ask {book.Asks[0].Price}");

// Place a limit order aligned to the market's increments
var market = (await client.MarketData.GetMarketsAsync()).Find("SPY-USDC")!;
var order = await client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.LimitOrder(
    market: "SPY-USDC",
    side: OrderSide.Buy,
    size: market.AlignSize(1.5m),
    price: market.AlignPrice(700m),
    clientOrderId: "order-1001"));
```

## 🧱 ASP.NET Core

```json
// appsettings.json — put the key and secret themselves in user-secrets
{
  "OndoPerps": { "Spot": { "Environment": "Production" } }
}
```

```csharp
builder.Services.AddOndoPerpsSpot(builder.Configuration.GetSection("OndoPerps:Spot"));

// Inject IOndoSpotClient wherever you need it.
public sealed class TradingService(IOndoSpotClient ondo)
{
    public Task<IReadOnlyList<SpotBalance>> GetBalancesAsync() => ondo.Balances.GetBalancesAsync();
}
```

Applications that trade on behalf of multiple users can create a client per user with `IOndoSpotClientFactory`. All clients share one connection pool, and rate limits are tracked per API key:

```csharp
public sealed class UserTradingService(IOndoSpotClientFactory factory)
{
    public Task<SpotOrder> PlaceOrderAsync(string apiKeyId, string apiSecret, PlaceSpotOrderRequest request) =>
        factory.CreateClient(apiKeyId, apiSecret).Trading.PlaceOrderAsync(request);
}
```

## 📚 Examples

**Market data (no API key required)**

```csharp
using var client = OndoSpotClient.Create();

var markets = await client.MarketData.GetMarketsAsync();
var tickers = await client.MarketData.GetTickersAsync();
var book = await client.MarketData.GetOrderBookAsync("SPY-USDC", depth: 10);
```

**Managing orders**

```csharp
// Change the price of a resting order
order = await client.Trading.AmendOrderAsync(
    OrderRef.Client("order-1001"),
    new AmendSpotOrderRequest { Price = market.AlignPrice(705m), Version = order.Version });

// Cancel it
await client.Trading.CancelOrderAsync(OrderRef.Id(order.OrderId));

// Market order
await client.Trading.PlaceOrderAsync(PlaceSpotOrderRequest.MarketOrder("SPY-USDC", OrderSide.Sell, 0.5m));
```

**Orders, fills and transfers**

```csharp
var openOrders = await client.Trading.GetOpenOrdersAsync("SPY-USDC");

await foreach (var fill in client.Trading.EnumerateFillsAsync(new SpotFillQuery { Market = "SPY-USDC" }))
{
    Console.WriteLine($"{fill.Side} {fill.Size} @ {fill.Price}");
}

// Spot orders are funded from the Spot wallet
await client.Balances.TransferAsync(SpotTransferRequest.Create(WalletType.Main, WalletType.Spot, "USDC", 500m));
```

**Real-time streams**

```csharp
await using var socket = client.CreateSocketClient();
await socket.ConnectAsync();
await socket.LoginAsync(); // required for private channels such as orders and fills

await using var book = await socket.SubscribeTopOfBookAsync(["SPY-USDC"]);
await using var orders = await socket.SubscribeOrdersAsync();

await foreach (var snapshot in book)
{
    Console.WriteLine($"{snapshot.Market}  bid {snapshot.Bids[0].Price}  ask {snapshot.Asks[0].Price}");
}
```

Use the `StateChanged` event to detect disconnects, then reconnect and resubscribe.

**Error handling**

```csharp
try
{
    await client.Trading.PlaceOrderAsync(request);
}
catch (OndoApiException ex) when (ex.ErrorCode == OndoErrorCodes.InsufficientFunds)
{
    // Not enough free balance in the Spot wallet
}
catch (OndoRateLimitException ex)
{
    // Rate limited; ex.RetryAfter contains the server's hint
}
```

Every exception derives from `OndoException`, and credentials never appear in exception messages. Order placements and other writes are never retried automatically: if a placement times out, look the order up by its client order ID before submitting it again.

## ⚙️ Configuration

| Option | Default | Description |
|---|---|---|
| `Environment` | `Production` | `Production` or `Sandbox` |
| `ApiKeyId` / `ApiSecret` | — | Your API key credentials |
| `RequestTimeout` | `00:00:15` | Timeout per request attempt |
| `RateLimit` | 1 request/second | Client-side rate limit; raise it if Ondo has increased your limit |
| `MaxGetRetries` | `2` | Retries for transient failures of read requests |
| `AutoSyncClock` | `true` | Corrects local clock drift automatically |

## 💖 Support the project

If OndoPerps.SpotApi saves you time, you can support its development with a crypto donation. Thank you! 🙏

| Currency | Networks | Address |
|---|---|---|
| **Bitcoin (BTC)** | Bitcoin | `bc1qv26gt7xks04z94t885rg2jp9phwmqe38rjkpze` |
| **Tether (USDT)** | Ethereum, Plasma, Polygon, Arbitrum | `0x02A0C197B35E9b38EC4DEE84Af736453bC417cd8` |
| **Tether Gold (XAUT)** | Ethereum, Plasma, Polygon, Arbitrum | `0x02A0C197B35E9b38EC4DEE84Af736453bC417cd8` |

> **Warning:** Send only the listed currencies on the listed networks. Funds sent on any other network or as any other token may be lost.

## 🔗 Links

- [Ondo Perps API documentation](https://docs.ondoperps.xyz)
- [Source code, issues and changelog](https://github.com/emin-karadag/ondoperps-spot)

## 📄 License

[MIT](https://github.com/emin-karadag/ondoperps-spot/blob/main/LICENSE) © Mehmet Emin KARADAĞ
