using System.Net;
using System.Text;

namespace OndoPerps.SpotApi.Tests.Infrastructure;

/// <summary>An in-memory transport that records every attempt and answers with queued responses.</summary>
internal sealed class FakeTransport : HttpMessageHandler
{
    private readonly Queue<Func<RecordedRequest, HttpResponseMessage>> _responses = new();
    private readonly object _gate = new();

    public List<RecordedRequest> Requests { get; } = [];

    public Func<RecordedRequest, HttpResponseMessage>? Fallback { get; set; }

    /// <summary>Per-request delays, consumed in order (requests beyond the queue are not delayed).</summary>
    public Queue<TimeSpan> Delays { get; } = new();

    public FakeTransport Enqueue(HttpStatusCode status, string body, Action<HttpResponseMessage>? configure = null)
    {
        _responses.Enqueue(_ =>
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            configure?.Invoke(response);
            return response;
        });
        return this;
    }

    public FakeTransport EnqueueJson(string body) => Enqueue(HttpStatusCode.OK, body);

    public FakeTransport EnqueueResult(string resultJson) => Enqueue(HttpStatusCode.OK, $$"""{"success":true,"result":{{resultJson}}}""");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        var recorded = new RecordedRequest(
            request.Method.Method,
            request.RequestUri!.PathAndQuery,
            request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase),
            body,
            request.Content?.Headers.ContentType?.MediaType)
        {
            ReceivedAt = DateTimeOffset.UtcNow,
        };

        Func<RecordedRequest, HttpResponseMessage>? responder;
        TimeSpan delay;
        lock (_gate)
        {
            Requests.Add(recorded);
            responder = _responses.Count > 0 ? _responses.Dequeue() : Fallback;
            delay = Delays.Count > 0 ? Delays.Dequeue() : TimeSpan.Zero;
        }

        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, cancellationToken);
        }

        return responder?.Invoke(recorded) ?? new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"success":true}""", Encoding.UTF8, "application/json"),
        };
    }
}

internal sealed record RecordedRequest(string Method, string PathAndQuery, IReadOnlyDictionary<string, string> Headers, byte[] Body, string? ContentType)
{
    public DateTimeOffset ReceivedAt { get; init; }

    public string BodyText => Encoding.UTF8.GetString(Body);

    public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;
}

/// <summary>A clock that advances one millisecond every time it is read, so every signature gets a distinct timestamp.</summary>
internal sealed class SteppingTimeProvider(DateTimeOffset start) : TimeProvider
{
    private long _ticks = start.UtcTicks;

    public override DateTimeOffset GetUtcNow() => new(Interlocked.Add(ref _ticks, TimeSpan.TicksPerMillisecond), TimeSpan.Zero);
}

internal static class TestClients
{
    public const string KeyId = "ondoKeyId_test0001";
    public const string Secret = "ondoApiSecret_0123456789abcdef";

    public static ApiKeyCredentials ApiKey => new(KeyId, Secret);

    public static OndoSpotClient Create(FakeTransport transport, OndoCredentials? credentials = null, Action<OndoSpotClientOptions>? configure = null, TimeProvider? time = null)
    {
        var options = new OndoSpotClientOptions();
        options.RateLimit.Enabled = false;
        configure?.Invoke(options);
        return OndoSpotClient.Create(options, credentials, time ?? new SteppingTimeProvider(DateTimeOffset.FromUnixTimeMilliseconds(1_764_201_600_000)), transport);
    }
}
