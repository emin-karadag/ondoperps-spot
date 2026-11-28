using System.Threading.RateLimiting;

namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>
/// Process-wide REST rate limiter, partitioned per credential. It is a singleton so that its state survives
/// <c>IHttpClientFactory</c> handler rotation and is shared by every client that uses the same API key.
/// </summary>
internal sealed class OndoRateLimiter : IDisposable, IAsyncDisposable
{
    private readonly PartitionedRateLimiter<string>? _limiter;

    /// <summary>Creates a limiter from options. A disabled configuration never waits.</summary>
    public OndoRateLimiter(OndoRateLimitOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        if (!options.Enabled)
        {
            return;
        }

        var permits = options.PermitsPerSecond;
        var burst = options.Burst;
        var queue = options.QueueLimit;
        var bucket = new TokenBucketRateLimiterOptions
        {
            TokenLimit = burst,
            TokensPerPeriod = permits,
            ReplenishmentPeriod = TimeSpan.FromSeconds(1),
            QueueLimit = queue,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true,
        };
        _limiter = PartitionedRateLimiter.Create<string, string>(
            partition => RateLimitPartition.GetTokenBucketLimiter(partition, _ => bucket),
            StringComparer.Ordinal);
    }

    internal bool IsEnabled => _limiter is not null;

    internal ValueTask<RateLimitLease> AcquireAsync(string partition, CancellationToken cancellationToken) =>
        _limiter is null ? ValueTask.FromResult<RateLimitLease>(NoopLease.Instance) : _limiter.AcquireAsync(partition, 1, cancellationToken);

    /// <inheritdoc />
    public void Dispose() => _limiter?.Dispose();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _limiter?.DisposeAsync() ?? ValueTask.CompletedTask;

    private sealed class NoopLease : RateLimitLease
    {
        public static readonly NoopLease Instance = new();

        public override bool IsAcquired => true;

        public override IEnumerable<string> MetadataNames => [];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = null;
            return false;
        }
    }
}
