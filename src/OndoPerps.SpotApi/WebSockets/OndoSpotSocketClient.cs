using System.Buffers;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading.RateLimiting;

using OndoPerps.SpotApi.Internal;
using OndoPerps.SpotApi.Internal.Serialization;
using OndoPerps.SpotApi.Models;

namespace OndoPerps.SpotApi.WebSockets;

/// <summary>
/// Minimal WebSocket client for the Ondo Perps Spot feeds: connect, log in, subscribe, unsubscribe and automatic heartbeats.
/// </summary>
/// <remarks>
/// <para>
/// There is no automatic reconnect. When <see cref="StateChanged"/> reports <see cref="SocketDisconnected"/>, all
/// subscriptions have completed: call <see cref="ConnectAsync"/>, <see cref="LoginAsync"/> and subscribe again, then
/// reconcile orders, fills and balances through REST (private channels do not replay history).
/// </para>
/// <para>One subscription per channel is supported at a time; pass several markets to a single subscription instead.</para>
/// </remarks>
public sealed class OndoSpotSocketClient : IAsyncDisposable
{
    private const int ReceiveBufferSize = 16 * 1024;
    private const int MaxMessageBytes = 32 * 1024;

    private static readonly byte[] PingMessage = JsonSerializer.SerializeToUtf8Bytes(new SocketPingRequest(), OndoJsonContext.Default.SocketPingRequest);

    private readonly OndoSpotClientOptions _options;
    private readonly Uri _uri;
    private readonly OndoCredentials? _credentials;
    private readonly TimeProvider _timeProvider;
    private readonly OndoClock _clock;
    private readonly SemaphoreSlim _controlLock = new(1, 1);
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly SemaphoreSlim _connectLock = new(1, 1);
    private readonly ConcurrentDictionary<string, SubscriptionHandle> _subscriptions = new(StringComparer.Ordinal);
    private readonly TokenBucketRateLimiter _sendLimiter = new(new TokenBucketRateLimiterOptions
    {
        TokenLimit = 50,
        TokensPerPeriod = 25,
        ReplenishmentPeriod = TimeSpan.FromSeconds(1),
        QueueLimit = 1000,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
        AutoReplenishment = true,
    });

    private ClientWebSocket? _socket;
    private CancellationTokenSource? _lifetime;
    private Task? _receiveTask;
    private Task? _pingTask;
    private TaskCompletionSource<ControlReply>? _pendingReply;
    private string? _pendingControlChannel;
    private volatile bool _clientClosing;
    private volatile bool _isLoggedIn;
    private bool _disposed;
    private SocketState _state = new SocketDisconnected("Not connected.", null);

    /// <summary>Creates a socket client. Most applications use <see cref="IOndoSpotClient.CreateSocketClient"/> instead.</summary>
    /// <param name="options">Environment and WebSocket settings.</param>
    /// <param name="credentials">Credentials for <see cref="LoginAsync"/>; when <see langword="null"/>, credentials from <paramref name="options"/> are used.</param>
    /// <param name="timeProvider">Clock used for heartbeats and login timestamps.</param>
    public OndoSpotSocketClient(OndoSpotClientOptions options, OndoCredentials? credentials = null, TimeProvider? timeProvider = null)
        : this(options, credentials, timeProvider ?? TimeProvider.System, clock: null)
    {
    }

    internal OndoSpotSocketClient(OndoSpotClientOptions options, OndoCredentials? credentials, TimeProvider timeProvider, OndoClock? clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _options = options;
        _uri = options.ResolveWebSocketAddress();
        _credentials = credentials ?? options.ResolveCredentials();
        _timeProvider = timeProvider;
        _clock = clock ?? new OndoClock(timeProvider, options.ClockSkew, options.AutoSyncClock);
    }

    /// <summary>Raised when the connection state changes.</summary>
    public event EventHandler<SocketState>? StateChanged;

    /// <summary>Raised for server errors that are not the reply to a pending operation (for example <c>Rate limit exceeded</c>) and for unparsable updates.</summary>
    public event EventHandler<OndoSocketException>? ServerError;

    /// <summary>The current connection state.</summary>
    public SocketState State => Volatile.Read(ref _state);

    /// <summary>Whether <see cref="LoginAsync"/> succeeded on the current connection.</summary>
    public bool IsLoggedIn => _isLoggedIn;

    /// <summary>When the last <c>pong</c> was received.</summary>
    public DateTimeOffset? LastPongAt { get; private set; }

    /// <summary>Opens the connection and starts the heartbeat.</summary>
    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _connectLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State is SocketConnected)
            {
                throw new InvalidOperationException("The socket is already connected.");
            }

            await StopBackgroundAsync().ConfigureAwait(false);
            var socket = new ClientWebSocket();
            try
            {
                await socket.ConnectAsync(_uri, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                socket.Dispose();
                throw;
            }

            _socket = socket;
            _clientClosing = false;
            _isLoggedIn = false;
            var lifetime = new CancellationTokenSource();
            _lifetime = lifetime;
            SetState(new SocketConnected());
            _receiveTask = Task.Run(() => ReceiveLoopAsync(socket, lifetime.Token), CancellationToken.None);
            _pingTask = Task.Run(() => PingLoopAsync(lifetime.Token), CancellationToken.None);
        }
        finally
        {
            _connectLock.Release();
        }
    }

    /// <summary>Authenticates the connection with the configured API key (HMAC) or JWT. Required for private channels.</summary>
    public async Task LoginAsync(CancellationToken cancellationToken = default)
    {
        var credentials = _credentials ?? throw new OndoCredentialModeException("LoginAsync requires API key or JWT credentials.");
        EnsureConnected();
        string? token = null;
        if (credentials.Value is JwtCredentials jwt)
        {
            token = await jwt.TokenProvider.GetTokenAsync(cancellationToken).ConfigureAwait(false);
        }

        byte[] CreateLogin()
        {
            var args = credentials switch
            {
                ApiKeyCredentials key => CreateKeyLogin(key),
                JwtCredentials => new SocketLoginArgs { Token = token },
            };
            return JsonSerializer.SerializeToUtf8Bytes(new SocketLoginRequest { Args = args }, OndoJsonContext.Default.SocketLoginRequest);
        }

        try
        {
            await SendControlAsync(CreateLogin, cancellationToken).ConfigureAwait(false);
        }
        catch (OndoSocketException ex) when (credentials.Value is ApiKeyCredentials
            && OndoClock.IsTimestampRejection(ex.ServerMessage)
            && _clock.TryLearn(ex.ServerMessage, serverDate: null))
        {
            // The login timestamp was outside the server's window: retry once with the corrected clock.
            await SendControlAsync(CreateLogin, cancellationToken).ConfigureAwait(false);
        }

        _isLoggedIn = true;
    }

    /// <summary>Subscribes to best bid/ask snapshots (<c>topOfBooksSpot</c>). Omit <paramref name="markets"/> for all markets.</summary>
    public Task<SocketSubscription<SpotOrderBook>> SubscribeTopOfBookAsync(IEnumerable<string>? markets = null, CancellationToken cancellationToken = default) =>
        SubscribeAsync(new SocketSubscribeRequest { Channel = SocketChannels.TopOfBook, Markets = Markets(markets) }, false, d => Items(d, OndoJsonContext.Default.SpotOrderBook), cancellationToken);

    /// <summary>Subscribes to depth snapshots (<c>depthBooksSpot</c>). Each update replaces the stored book; sizes are absolute.</summary>
    /// <param name="markets">Markets; omit for the default set.</param>
    /// <param name="depthLevels">Price grouping increment as a decimal string (for example <c>"0.01"</c>); omit for ungrouped prices.</param>
    /// <param name="limit">Maximum levels per side; 0 for unlimited.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public Task<SocketSubscription<SpotOrderBook>> SubscribeDepthAsync(IEnumerable<string>? markets = null, string? depthLevels = null, int? limit = null, CancellationToken cancellationToken = default)
    {
        if (limit is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "limit must be 0 (unlimited) or positive.");
        }

        return SubscribeAsync(
            new SocketSubscribeRequest { Channel = SocketChannels.Depth, Markets = Markets(markets), DepthLevels = depthLevels, Limit = limit },
            false,
            d => Items(d, OndoJsonContext.Default.SpotOrderBook),
            cancellationToken);
    }

    /// <summary>Subscribes to public trades (<c>tradesSpot</c>), optionally receiving recent history first.</summary>
    public Task<SocketSubscription<SpotTrade>> SubscribeTradesAsync(IEnumerable<string>? markets = null, int? numPastTrades = null, CancellationToken cancellationToken = default) =>
        SubscribeAsync(new SocketSubscribeRequest { Channel = SocketChannels.Trades, Markets = Markets(markets), NumPastTrades = numPastTrades }, false, d => Items(d, OndoJsonContext.Default.SpotTrade), cancellationToken);

    /// <summary>Subscribes to candles for exactly one market (<c>kLineSpot</c>).</summary>
    public Task<SocketSubscription<SocketKline>> SubscribeKlineAsync(string market, KlineResolution resolution, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(market);
        return SubscribeAsync(
            new SocketSubscribeRequest { Channel = SocketChannels.Kline, Markets = [market], Resolution = resolution.ToWire() },
            false,
            d => Items(d, OndoJsonContext.Default.SocketKline),
            cancellationToken);
    }

    /// <summary>Subscribes to your order updates (<c>ordersSpot</c>, login required). Amended orders are published here too.</summary>
    public Task<SocketSubscription<SpotOrder>> SubscribeOrdersAsync(IEnumerable<string>? markets = null, CancellationToken cancellationToken = default) =>
        SubscribeAsync(new SocketSubscribeRequest { Channel = SocketChannels.Orders, Markets = Markets(markets) }, true, d => Items(d, OndoJsonContext.Default.SpotOrder), cancellationToken);

    /// <summary>Subscribes to amends of your orders with their previous size and price (<c>orderAmendsSpot</c>, login required).</summary>
    public Task<SocketSubscription<SpotOrderAmend>> SubscribeOrderAmendsAsync(IEnumerable<string>? markets = null, CancellationToken cancellationToken = default) =>
        SubscribeAsync(new SocketSubscribeRequest { Channel = SocketChannels.OrderAmends, Markets = Markets(markets) }, true, ParseAmends, cancellationToken);

    /// <summary>Subscribes to your fills (<c>fillsSpot</c>, login required). De-duplicate by <see cref="SpotFill.Id"/>.</summary>
    public Task<SocketSubscription<SpotFill>> SubscribeFillsAsync(IEnumerable<string>? markets = null, CancellationToken cancellationToken = default) =>
        SubscribeAsync(new SocketSubscribeRequest { Channel = SocketChannels.Fills, Markets = Markets(markets) }, true, d => Items(d, OndoJsonContext.Default.SpotFill), cancellationToken);

    /// <summary>
    /// Subscribes to complete Spot balance snapshots (<c>balanceSpot</c>, login required, where enabled).
    /// Replace your local balance map with each snapshot. If the server answers <c>channel unsupported</c>,
    /// an <see cref="OndoSocketException"/> with <see cref="OndoSocketException.IsChannelUnsupported"/> is thrown: poll REST balances instead.
    /// </summary>
    public Task<SocketSubscription<IReadOnlyList<SpotBalance>>> SubscribeBalancesAsync(CancellationToken cancellationToken = default) =>
        SubscribeAsync(new SocketSubscribeRequest { Channel = SocketChannels.Balances }, true, ParseBalances, cancellationToken);

    /// <summary>Subscribes to deposit updates (<c>deposits</c>, login required).</summary>
    public Task<SocketSubscription<WalletDeposit>> SubscribeDepositsAsync(CancellationToken cancellationToken = default) =>
        SubscribeAsync(new SocketSubscribeRequest { Channel = SocketChannels.Deposits }, true, d => Items(d, OndoJsonContext.Default.WalletDeposit), cancellationToken);

    /// <summary>Subscribes to withdrawal updates (<c>withdrawals</c>, login required).</summary>
    public Task<SocketSubscription<WalletWithdrawal>> SubscribeWithdrawalsAsync(CancellationToken cancellationToken = default) =>
        SubscribeAsync(new SocketSubscribeRequest { Channel = SocketChannels.Withdrawals }, true, d => Items(d, OndoJsonContext.Default.WalletWithdrawal), cancellationToken);

    /// <summary>
    /// Arms the Spot dead man's switch (<c>cancelAllOrdersAfterSpot</c>, login required): all open Spot orders of the account are
    /// canceled if no client activity (ping) is received within <paramref name="timeout"/>. The timer is account-wide, stays armed
    /// after a disconnect, and must be re-armed after reconnecting.
    /// </summary>
    public Task ArmCancelAllAfterAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var seconds = (int)Math.Ceiling(timeout.TotalSeconds);
        ArgumentOutOfRangeException.ThrowIfLessThan(seconds, 1, nameof(timeout));
        if (timeout <= _options.WebSocketPingInterval)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "The timeout must be longer than WebSocketPingInterval, or the switch would fire between heartbeats.");
        }

        return SendCancelAllAfterAsync(seconds, cancellationToken);
    }

    /// <summary>Disarms the dead man's switch without canceling existing orders.</summary>
    public Task DisarmCancelAllAfterAsync(CancellationToken cancellationToken = default) => SendCancelAllAfterAsync(0, cancellationToken);

    /// <summary>Closes the connection. Subscriptions complete normally.</summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        var socket = _socket;
        if (socket is null)
        {
            return;
        }

        _clientClosing = true;
        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Client disconnect", timeout.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            socket.Abort();
        }

        await StopBackgroundAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await DisconnectAsync().ConfigureAwait(false);
        }
        finally
        {
            _disposed = true;
            _socket?.Dispose();
            _socket = null;
            _lifetime?.Dispose();
            _controlLock.Dispose();
            _sendLock.Dispose();
            _connectLock.Dispose();
            _sendLimiter.Dispose();
        }
    }

    internal async Task UnsubscribeAsync(SubscriptionHandle handle, CancellationToken cancellationToken)
    {
        var channel = handle.Request.Channel;
        if (!_subscriptions.TryGetValue(channel, out var current) || !ReferenceEquals(current, handle))
        {
            handle.Complete(null);
            return;
        }

        try
        {
            if (State is SocketConnected)
            {
                var request = handle.Request with { Op = "unsubscribe" };
                await SendControlAsync(() => JsonSerializer.SerializeToUtf8Bytes(request, OndoJsonContext.Default.SocketSubscribeRequest), cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _subscriptions.TryRemove(new KeyValuePair<string, SubscriptionHandle>(channel, handle));
            handle.Complete(null);
        }
    }

    private SocketLoginArgs CreateKeyLogin(ApiKeyCredentials key)
    {
        var time = _clock.Timestamp();
        return new SocketLoginArgs { Key = key.KeyId, Time = time, Sign = OndoSigner.SignWebSocketLogin(key.Secret, time) };
    }

    private async Task SendCancelAllAfterAsync(int seconds, CancellationToken cancellationToken)
    {
        EnsureConnected();
        EnsureLoggedIn();
        var request = new SocketSubscribeRequest { Channel = SocketChannels.CancelAllAfter, TimeoutSeconds = seconds };
        await SendControlAsync(() => JsonSerializer.SerializeToUtf8Bytes(request, OndoJsonContext.Default.SocketSubscribeRequest), cancellationToken, SocketChannels.CancelAllAfter).ConfigureAwait(false);
    }

    private async Task<SocketSubscription<T>> SubscribeAsync<T>(SocketSubscribeRequest request, bool requiresLogin, Func<JsonElement, IEnumerable<T>> parse, CancellationToken cancellationToken)
    {
        EnsureConnected();
        if (requiresLogin)
        {
            EnsureLoggedIn();
        }

        var subscription = new SocketSubscription<T>(this, request, parse);
        if (!_subscriptions.TryAdd(request.Channel, subscription.Handle))
        {
            throw new InvalidOperationException($"Already subscribed to '{request.Channel}'. Unsubscribe first, or include all markets in one subscription.");
        }

        try
        {
            await SendControlAsync(() => JsonSerializer.SerializeToUtf8Bytes(request, OndoJsonContext.Default.SocketSubscribeRequest), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            _subscriptions.TryRemove(new KeyValuePair<string, SubscriptionHandle>(request.Channel, subscription.Handle));
            subscription.Handle.Complete(null);
            throw;
        }

        return subscription;
    }

    /// <summary>
    /// Replies carry no correlation ID, so control operations (login/subscribe/unsubscribe) run one at a time
    /// and the next <c>loggedIn</c>/<c>subscribed</c>/<c>unsubscribed</c>/<c>error</c> message is their reply.
    /// </summary>
    private async Task<ControlReply> SendControlAsync(Func<byte[]> payload, CancellationToken cancellationToken, string? channel = null)
    {
        await _controlLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var reply = new TaskCompletionSource<ControlReply>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            Volatile.Write(ref _pendingControlChannel, channel);
            Volatile.Write(ref _pendingReply, reply);
            await SendAsync(payload(), cancellationToken).ConfigureAwait(false);
            ControlReply result;
            try
            {
                result = await reply.Task.WaitAsync(_options.WebSocketResponseTimeout, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException ex)
            {
                throw new OndoSocketException("The server did not reply in time.", ex);
            }

            if (result.Type == "error")
            {
                throw new OndoSocketException($"The server rejected the request: {result.Message}", result.Message, result.Code);
            }

            return result;
        }
        finally
        {
            Interlocked.CompareExchange(ref _pendingReply, null, reply);
            Volatile.Write(ref _pendingControlChannel, null);
            _controlLock.Release();
        }
    }

    private async Task SendAsync(byte[] message, CancellationToken cancellationToken)
    {
        if (message.Length > MaxMessageBytes)
        {
            throw new ArgumentException("WebSocket messages are limited to 32 KB.", nameof(message));
        }

        using var lease = await _sendLimiter.AcquireAsync(1, cancellationToken).ConfigureAwait(false);
        if (!lease.IsAcquired)
        {
            throw new OndoSocketException("The WebSocket send queue is full (25 messages per second).");
        }

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var socket = _socket;
            if (socket is null || socket.State != WebSocketState.Open)
            {
                throw new OndoSocketException("The socket is not connected.");
            }

            await socket.SendAsync(message, WebSocketMessageType.Text, endOfMessage: true, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task PingLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_options.WebSocketPingInterval, _timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await SendAsync(PingMessage, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopped.
        }
        catch (Exception ex) when (ex is OndoSocketException or WebSocketException or ObjectDisposedException)
        {
            _socket?.Abort();
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(ReceiveBufferSize);
        var message = new ArrayBufferWriter<byte>(ReceiveBufferSize);
        var reason = "The connection closed.";
        Exception? error = null;
        try
        {
            receive: while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                message.ResetWrittenCount();
                ValueWebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        reason = $"Closed by server: {socket.CloseStatus} {socket.CloseStatusDescription}".TrimEnd();
                        if (socket.State == WebSocketState.CloseReceived)
                        {
                            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None).ConfigureAwait(false);
                        }

                        break receive;
                    }

                    message.Write(buffer.AsSpan(0, result.Count));
                }
                while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    HandleMessage(message.WrittenMemory);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            reason = "Disconnected by the client.";
        }
        catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException or InvalidOperationException)
        {
            error = ex;
            reason = _clientClosing ? "Disconnected by the client." : "The connection failed: " + ex.Message;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            OnClosed(reason, _clientClosing ? null : error, unexpected: !_clientClosing);
        }
    }

    private void HandleMessage(ReadOnlyMemory<byte> utf8)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(utf8);
        }
        catch (JsonException ex)
        {
            RaiseServerError(new OndoSocketException("Received a message that is not valid JSON.", ex));
            return;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            var type = GetString(root, "type");
            switch (type)
            {
                case "pong":
                    LastPongAt = _timeProvider.GetUtcNow();
                    break;

                case "update":
                    var channel = GetString(root, "channel");
                    if (channel == SocketChannels.CancelAllAfter
                        && Volatile.Read(ref _pendingControlChannel) == SocketChannels.CancelAllAfter
                        && Volatile.Read(ref _pendingReply) is { } armReply)
                    {
                        // The dead man's switch may acknowledge with an update instead of "subscribed".
                        armReply.TrySetResult(new ControlReply("subscribed", GetString(root, "msg"), null));
                        break;
                    }

                    if (channel is not null && _subscriptions.TryGetValue(channel, out var handle) && root.TryGetProperty("data", out var data))
                    {
                        try
                        {
                            handle.Dispatch(data);
                        }
                        catch (JsonException ex)
                        {
                            RaiseServerError(new OndoSocketException($"Could not parse an update on '{channel}': {ex.Message}", ex));
                        }
                    }

                    break;

                case "loggedIn" or "subscribed" or "unsubscribed" or "error":
                    int? code = root.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.Number && c.TryGetInt32(out var parsed) ? parsed : null;
                    var reply = new ControlReply(type, GetString(root, "msg"), code);
                    var pending = Volatile.Read(ref _pendingReply);
                    if (pending is null || !pending.TrySetResult(reply))
                    {
                        if (type == "error")
                        {
                            RaiseServerError(new OndoSocketException($"Server error: {reply.Message}", reply.Message, code));
                        }
                    }

                    break;
            }
        }
    }

    private void OnClosed(string reason, Exception? error, bool unexpected)
    {
        _isLoggedIn = false;
        var closeError = unexpected ? new OndoSocketException(reason, error ?? new WebSocketException(reason)) : null;
        Volatile.Read(ref _pendingReply)?.TrySetException(closeError ?? new OndoSocketException(reason));
        foreach (var (channel, handle) in _subscriptions)
        {
            _subscriptions.TryRemove(new KeyValuePair<string, SubscriptionHandle>(channel, handle));
            handle.Complete(closeError);
        }

        try
        {
            _lifetime?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed.
        }

        SetState(new SocketDisconnected(reason, error));
    }

    private async Task StopBackgroundAsync()
    {
        try
        {
            _lifetime?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed.
        }

        foreach (var task in new[] { _receiveTask, _pingTask })
        {
            if (task is null)
            {
                continue;
            }

            try
            {
                await task.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                _socket?.Abort();
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A faulted background task already reported its outcome through OnClosed; never rethrow it here.
            }
        }

        _receiveTask = null;
        _pingTask = null;
        _lifetime?.Dispose();
        _lifetime = null;
        _socket?.Dispose();
        _socket = null;
    }

    private void SetState(SocketState state)
    {
        Volatile.Write(ref _state, state);
        try
        {
            StateChanged?.Invoke(this, state);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A throwing subscriber must not break the connection's receive loop.
        }
    }

    private void RaiseServerError(OndoSocketException error)
    {
        try
        {
            ServerError?.Invoke(this, error);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A throwing subscriber must not break the connection's receive loop.
        }
    }

    private void EnsureConnected()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (State is not SocketConnected)
        {
            throw new InvalidOperationException("The socket is not connected. Call ConnectAsync first.");
        }
    }

    private void EnsureLoggedIn()
    {
        if (!_isLoggedIn)
        {
            throw new InvalidOperationException("This channel requires login. Call LoginAsync first.");
        }
    }

    private static List<string>? Markets(IEnumerable<string>? markets)
    {
        if (markets is null)
        {
            return null;
        }

        var list = markets.Where(m => !string.IsNullOrWhiteSpace(m)).ToList();
        return list.Count == 0 ? null : list;
    }

    private static IEnumerable<T> Items<T>(JsonElement data, JsonTypeInfo<T> type)
    {
        if (data.ValueKind == JsonValueKind.Array)
        {
            foreach (var element in data.EnumerateArray())
            {
                if (element.Deserialize(type) is { } item)
                {
                    yield return item;
                }
            }
        }
        else if (data.ValueKind == JsonValueKind.Object && data.Deserialize(type) is { } single)
        {
            yield return single;
        }
    }

    private static IEnumerable<SpotOrderAmend> ParseAmends(JsonElement data)
    {
        foreach (var element in data.ValueKind == JsonValueKind.Array ? data.EnumerateArray().ToArray() : [data])
        {
            if (element.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var order = element.Deserialize(OndoJsonContext.Default.SpotOrder) ?? new SpotOrder();
            var extras = element.Deserialize(OndoJsonContext.Default.SpotOrderAmendExtras);
            yield return new SpotOrderAmend { Order = order, PreviousSize = extras?.PreviousSize, PreviousPrice = extras?.PreviousPrice };
        }
    }

    private static IEnumerable<IReadOnlyList<SpotBalance>> ParseBalances(JsonElement data)
    {
        yield return data.ValueKind == JsonValueKind.Array
            ? data.Deserialize(OndoJsonContext.Default.ListSpotBalance) ?? []
            : [];
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private sealed record ControlReply(string Type, string? Message, int? Code);
}
