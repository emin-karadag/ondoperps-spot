using System.Text.Json;
using System.Threading.Channels;

namespace OndoPerps.SpotApi.WebSockets;

/// <summary>
/// An active channel subscription. Enumerate it with <c>await foreach</c>; enumeration ends when the subscription
/// is unsubscribed or the socket disconnects. Messages are buffered without limit and never dropped.
/// </summary>
/// <typeparam name="T">Update type.</typeparam>
public sealed class SocketSubscription<T> : IAsyncEnumerable<T>, IAsyncDisposable
{
    private readonly Channel<T> _channel = System.Threading.Channels.Channel.CreateUnbounded<T>(new UnboundedChannelOptions { SingleWriter = true });
    private readonly OndoSpotSocketClient _owner;
    private readonly Func<JsonElement, IEnumerable<T>> _parse;

    internal SocketSubscription(OndoSpotSocketClient owner, SocketSubscribeRequest request, Func<JsonElement, IEnumerable<T>> parse)
    {
        _owner = owner;
        _parse = parse;
        Request = request;
        Handle = new SubscriptionHandle(request, Dispatch, Complete);
    }

    /// <summary>The channel name, for example <c>ordersSpot</c>.</summary>
    public string Channel => Request.Channel;

    /// <summary>The underlying reader, for consumers that prefer <see cref="ChannelReader{T}"/>.</summary>
    public ChannelReader<T> Reader => _channel.Reader;

    internal SocketSubscribeRequest Request { get; }

    internal SubscriptionHandle Handle { get; }

    /// <inheritdoc />
    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
        _channel.Reader.ReadAllAsync(cancellationToken).GetAsyncEnumerator(cancellationToken);

    /// <summary>Unsubscribes with the same parameters used to subscribe and completes the enumeration.</summary>
    public Task UnsubscribeAsync(CancellationToken cancellationToken = default) => _owner.UnsubscribeAsync(Handle, cancellationToken);

    /// <summary>Unsubscribes when still connected; otherwise just completes.</summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await UnsubscribeAsync().ConfigureAwait(false);
        }
        catch (OndoException)
        {
            Complete(null);
        }
        catch (InvalidOperationException)
        {
            Complete(null);
        }
    }

    private void Dispatch(JsonElement data)
    {
        foreach (var item in _parse(data))
        {
            _channel.Writer.TryWrite(item);
        }
    }

    private void Complete(Exception? error) => _channel.Writer.TryComplete(error);
}

/// <summary>Type-erased view of a subscription used by the socket's receive loop.</summary>
internal sealed class SubscriptionHandle(SocketSubscribeRequest request, Action<JsonElement> dispatch, Action<Exception?> complete)
{
    public SocketSubscribeRequest Request { get; } = request;

    public void Dispatch(JsonElement data) => dispatch(data);

    public void Complete(Exception? error) => complete(error);
}
