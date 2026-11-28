using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using OndoPerps.SpotApi.Internal;
using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.Tests.Infrastructure;
using OndoPerps.SpotApi.WebSockets;

namespace OndoPerps.SpotApi.Tests;

public sealed class WebSocketTests : IAsyncLifetime
{
    private const string OrderUpdate = """{"type":"update","channel":"ordersSpot","data":[{"orderId":"o1","side":"buy","price":"227.50","size":"10.00","market":"SPY-USDC","filledSize":"0.00","filledCost":"0.00","fee":"0.00","status":"open","createdAt":"2025-03-05T14:30:00Z","type":"limit","timeInForce":"GTC"}]}""";
    private const string AmendUpdate = """{"type":"update","channel":"orderAmendsSpot","data":[{"orderId":"o1","side":"buy","price":"227.50","size":"12.00","market":"SPY-USDC","filledSize":"0.00","filledCost":"0.00","fee":"0.00","status":"open","createdAt":"2025-03-05T14:30:00Z","amendedAt":"2025-03-05T14:32:00Z","version":1,"type":"limit","timeInForce":"GTC","previousSize":"10.00","previousPrice":"227.50"}]}""";
    private const string KlineUpdate = """{"type":"update","channel":"kLineSpot","data":{"m":"SPY-USDC","t":1709648400,"s":1709648340,"e":1709648400,"o":226.8,"h":228.1,"l":226.5,"c":227.5,"v":12345.67,"x":false}}""";

    private readonly ConcurrentQueue<JsonElement> _received = new();
    private readonly TaskCompletionSource _closeRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private WebApplication? _app;
    private int _loginRejectionsRemaining;
    private volatile bool _armWithUpdate;
    private volatile bool _errorOnPing;
    private Uri? _uri;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(o => o.Listen(IPAddress.Loopback, 0));
        _app = builder.Build();
        _app.UseWebSockets();
        _app.Map("/ws", HandleAsync);
        await _app.StartAsync();
        var address = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _uri = new Uri(address.Replace("http://", "ws://", StringComparison.Ordinal) + "/ws");
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    [Fact]
    public async Task Login_subscribe_receive_and_unsubscribe()
    {
        await using var socket = CreateClient();
        await socket.ConnectAsync();
        await socket.LoginAsync();
        var subscription = await socket.SubscribeOrdersAsync(["SPY-USDC"]);

        var order = await FirstAsync(subscription);
        await subscription.UnsubscribeAsync();

        Assert.Equal("o1", order.OrderId);
        Assert.Equal(227.50m, order.Price);
        Assert.True(socket.IsLoggedIn);
        var login = _received.First(m => m.GetProperty("op").GetString() == "login");
        var args = login.GetProperty("args");
        Assert.Equal(TestClients.KeyId, args.GetProperty("key").GetString());
        Assert.Equal(OndoSigner.SignWebSocketLogin(TestClients.Secret, args.GetProperty("time").GetString()!), args.GetProperty("sign").GetString());
        var unsubscribe = _received.First(m => m.GetProperty("op").GetString() == "unsubscribe");
        Assert.Equal("ordersSpot", unsubscribe.GetProperty("channel").GetString());
        Assert.Equal("SPY-USDC", unsubscribe.GetProperty("markets")[0].GetString());
        await Assert.ThrowsAnyAsync<Exception>(async () => await subscription.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Login_rejected_for_its_timestamp_is_retried_with_a_corrected_clock()
    {
        _loginRejectionsRemaining = 1;
        await using var socket = CreateClient();
        await socket.ConnectAsync();

        await socket.LoginAsync();

        Assert.True(socket.IsLoggedIn);
        var logins = _received.Where(m => m.GetProperty("op").GetString() == "login").ToList();
        Assert.Equal(2, logins.Count);
        var first = long.Parse(logins[0].GetProperty("args").GetProperty("time").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        var second = long.Parse(logins[1].GetProperty("args").GetProperty("time").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(first - second, 3_000, 4_000);
    }

    [Fact]
    public async Task Dead_man_switch_accepts_an_update_as_acknowledgement()
    {
        _armWithUpdate = true;
        await using var socket = CreateClient();
        await socket.ConnectAsync();
        await socket.LoginAsync();

        await socket.ArmCancelAllAfterAsync(TimeSpan.FromSeconds(60));

        Assert.IsType<SocketConnected>(socket.State);
    }

    [Fact]
    public async Task Throwing_event_handler_does_not_break_the_connection()
    {
        _errorOnPing = true;
        await using var socket = CreateClient(o => o.WebSocketPingInterval = TimeSpan.FromMilliseconds(100));
        var invoked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        socket.ServerError += (_, _) =>
        {
            invoked.TrySetResult();
            throw new InvalidOperationException("consumer bug");
        };
        socket.StateChanged += (_, _) => throw new InvalidOperationException("consumer bug");
        await socket.ConnectAsync();
        await invoked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Stop the unsolicited errors (and let any in flight arrive) so they cannot be taken as the login reply.
        _errorOnPing = false;
        await Task.Delay(300, TestContext.Current.CancellationToken);
        await socket.LoginAsync();
        var order = await FirstAsync(await socket.SubscribeOrdersAsync());

        Assert.Equal("o1", order.OrderId);
        Assert.IsType<SocketConnected>(socket.State);
    }

    [Fact]
    public async Task Order_amends_carry_previous_values()
    {
        await using var socket = CreateClient();
        await socket.ConnectAsync();
        await socket.LoginAsync();

        var amend = await FirstAsync(await socket.SubscribeOrderAmendsAsync());

        Assert.Equal(12m, amend.Order.Size);
        Assert.Equal(1, amend.Order.Version);
        Assert.Equal(10m, amend.PreviousSize);
        Assert.Equal(227.50m, amend.PreviousPrice);
    }

    [Fact]
    public async Task Kline_updates_are_single_objects_with_numeric_values()
    {
        await using var socket = CreateClient();
        await socket.ConnectAsync();

        var kline = await FirstAsync(await socket.SubscribeKlineAsync("SPY-USDC", KlineResolution.OneHour));

        Assert.Equal(227.5m, kline.Close);
        Assert.Equal(12345.67m, kline.Volume);
        var subscribe = _received.First(m => m.GetProperty("op").GetString() == "subscribe");
        Assert.Equal("1H", subscribe.GetProperty("resolution").GetString());
    }

    [Fact]
    public async Task Private_channel_requires_login()
    {
        await using var socket = CreateClient();
        await socket.ConnectAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => socket.SubscribeFillsAsync());
    }

    [Fact]
    public async Task Unsupported_balance_channel_reports_channel_unsupported()
    {
        await using var socket = CreateClient();
        await socket.ConnectAsync();
        await socket.LoginAsync();

        var ex = await Assert.ThrowsAsync<OndoSocketException>(() => socket.SubscribeBalancesAsync());

        Assert.True(ex.IsChannelUnsupported);
    }

    [Fact]
    public async Task Heartbeat_sends_ping_and_records_pong()
    {
        await using var socket = CreateClient(o => o.WebSocketPingInterval = TimeSpan.FromMilliseconds(100));
        await socket.ConnectAsync();

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (socket.LastPongAt is null && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.NotNull(socket.LastPongAt);
        Assert.Contains(_received, m => m.GetProperty("op").GetString() == "ping");
    }

    [Fact]
    public async Task Server_close_reports_disconnect_and_fails_subscriptions()
    {
        await using var socket = CreateClient();
        var disconnected = new TaskCompletionSource<SocketDisconnected>(TaskCreationOptions.RunContinuationsAsynchronously);
        socket.StateChanged += (_, state) =>
        {
            if (state is SocketDisconnected d)
            {
                disconnected.TrySetResult(d);
            }
        };
        await socket.ConnectAsync();
        await socket.LoginAsync();
        var subscription = await socket.SubscribeOrdersAsync();
        _ = await FirstAsync(subscription);

        _closeRequested.TrySetResult();
        var state = await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.False(socket.IsLoggedIn);
        Assert.IsType<SocketDisconnected>(socket.State);
        Assert.Contains("server", state.Reason, StringComparison.OrdinalIgnoreCase);
        await Assert.ThrowsAsync<OndoSocketException>(async () =>
        {
            await foreach (var _ in subscription.WithCancellation(TestContext.Current.CancellationToken))
            {
            }
        });
    }

    [Fact]
    public async Task Dead_man_switch_sends_timeout_seconds()
    {
        await using var socket = CreateClient();
        await socket.ConnectAsync();
        await socket.LoginAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => socket.ArmCancelAllAfterAsync(TimeSpan.FromSeconds(10)));
        await socket.ArmCancelAllAfterAsync(TimeSpan.FromSeconds(60));
        await socket.DisarmCancelAllAfterAsync();

        var requests = _received.Where(m => m.TryGetProperty("channel", out var c) && c.GetString() == "cancelAllOrdersAfterSpot").ToList();
        Assert.Equal([60, 0], requests.Select(r => r.GetProperty("timeout_seconds").GetInt32()));
    }

    private OndoSpotSocketClient CreateClient(Action<OndoSpotClientOptions>? configure = null)
    {
        var options = new OndoSpotClientOptions { WebSocketAddress = _uri };
        configure?.Invoke(options);
        return new OndoSpotSocketClient(options, TestClients.ApiKey);
    }

    private static async Task<T> FirstAsync<T>(SocketSubscription<T> subscription)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        return await subscription.Reader.ReadAsync(timeout.Token);
    }

    private async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = 400;
            return;
        }

        using var ws = await context.WebSockets.AcceptWebSocketAsync();
        var buffer = new byte[64 * 1024];
        var closeTask = _closeRequested.Task;
        while (ws.State == WebSocketState.Open)
        {
            var receiveTask = ws.ReceiveAsync(buffer, CancellationToken.None);
            var completed = await Task.WhenAny(receiveTask, closeTask);
            if (completed == closeTask)
            {
                await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "maintenance", CancellationToken.None);
                return;
            }

            var result = await receiveTask;
            if (result.MessageType == WebSocketMessageType.Close)
            {
                await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                return;
            }

            using var document = JsonDocument.Parse(buffer.AsMemory(0, result.Count));
            var message = document.RootElement.Clone();
            _received.Enqueue(message);
            foreach (var reply in Reply(message))
            {
                await ws.SendAsync(Encoding.UTF8.GetBytes(reply), WebSocketMessageType.Text, true, CancellationToken.None);
            }
        }
    }

    private IEnumerable<string> Reply(JsonElement message)
    {
        var op = message.GetProperty("op").GetString();
        var channel = message.TryGetProperty("channel", out var c) ? c.GetString() : null;
        switch (op)
        {
            case "ping":
                if (_errorOnPing)
                {
                    yield return """{"type":"error","msg":"Rate limit exceeded"}""";
                }

                yield return """{"type":"pong"}""";
                break;
            case "subscribe" when channel == "cancelAllOrdersAfterSpot" && _armWithUpdate:
                yield return """{"type":"update","channel":"cancelAllOrdersAfterSpot","data":{}}""";
                break;
            case "login" when Interlocked.Decrement(ref _loginRejectionsRemaining) >= 0:
                var tooFar = long.Parse(message.GetProperty("args").GetProperty("time").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
                yield return $$"""{"type":"error","msg":"timestamp too far in the future. current time unixMilli {{tooFar - 3000}}, timestamp {{tooFar}}"}""";
                break;
            case "login":
                var args = message.GetProperty("args");
                var valid = args.GetProperty("key").GetString() == TestClients.KeyId
                    && args.GetProperty("sign").GetString() == OndoSigner.SignWebSocketLogin(TestClients.Secret, args.GetProperty("time").GetString()!);
                yield return valid ? """{"type":"loggedIn","msg":"Login successful"}""" : """{"type":"error","msg":"invalid signature"}""";
                break;
            case "subscribe" when channel == "balanceSpot":
                yield return """{"type":"error","msg":"channel unsupported"}""";
                break;
            case "subscribe":
                yield return $$"""{"type":"subscribed","channel":"{{channel}}"}""";
                var update = channel switch
                {
                    "ordersSpot" => OrderUpdate,
                    "orderAmendsSpot" => AmendUpdate,
                    "kLineSpot" => KlineUpdate,
                    _ => null,
                };
                if (update is not null)
                {
                    yield return update;
                }

                break;
            case "unsubscribe":
                yield return $$"""{"type":"unsubscribed","channel":"{{channel}}"}""";
                break;
        }
    }
}
