using System.Globalization;
using System.Text.RegularExpressions;

namespace OndoPerps.SpotApi.Internal;

/// <summary>
/// Produces <c>ONDO-TIMESTAMP</c> values and learns the offset between the local clock and the server clock.
/// </summary>
/// <remarks>
/// The server accepts timestamps at most 10 seconds behind or 1 second ahead of its own clock, and rejects others with
/// <c>timestamp_too_far</c>, reporting its current time (<c>current time unixMilli …</c>). From that value (or, failing that,
/// the HTTP <c>Date</c> header) the offset is corrected so that timestamps land slightly behind server time, where the
/// acceptance window is widest. One instance is shared by every client of a connection pool.
/// </remarks>
internal sealed partial class OndoClock
{
    /// <summary>Corrected timestamps aim this far behind the server clock (well inside the 10 s window, away from the 1 s limit).</summary>
    internal static readonly TimeSpan SafetyMargin = TimeSpan.FromMilliseconds(250);

    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _configuredSkew;
    private long _learnedOffsetMilliseconds;

    public OndoClock(TimeProvider timeProvider, TimeSpan configuredSkew, bool autoSync)
    {
        _timeProvider = timeProvider;
        _configuredSkew = configuredSkew;
        AutoSync = autoSync;
    }

    /// <summary>Whether the offset is learned from <c>timestamp_too_far</c> rejections.</summary>
    public bool AutoSync { get; }

    /// <summary>The automatically learned offset (added to the configured <see cref="OndoSpotClientOptions.ClockSkew"/>).</summary>
    public TimeSpan LearnedOffset => TimeSpan.FromMilliseconds(Volatile.Read(ref _learnedOffsetMilliseconds));

    /// <summary>Current timestamp in Unix milliseconds, as a decimal string.</summary>
    public string Timestamp() =>
        (_timeProvider.GetUtcNow() + _configuredSkew + LearnedOffset).ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Learns the offset from a <c>timestamp_too_far</c> rejection. Returns <see langword="true"/> when the offset changed,
    /// meaning a re-signed retry is worthwhile.
    /// </summary>
    /// <param name="errorText">The rejection body or message, which normally contains <c>current time unixMilli N</c>.</param>
    /// <param name="serverDate">The response <c>Date</c> header, used when the server time cannot be parsed (second precision).</param>
    public bool TryLearn(string? errorText, DateTimeOffset? serverDate)
    {
        if (!AutoSync)
        {
            return false;
        }

        long serverMilliseconds;
        if (TryParseServerTime(errorText, out var parsed))
        {
            serverMilliseconds = parsed;
        }
        else if (serverDate is { } date)
        {
            // The Date header is truncated to whole seconds, so the real server time is up to 1 s later: still safely behind.
            serverMilliseconds = date.ToUnixTimeMilliseconds();
        }
        else
        {
            return false;
        }

        var local = (_timeProvider.GetUtcNow() + _configuredSkew).ToUnixTimeMilliseconds();
        var offset = serverMilliseconds - local - (long)SafetyMargin.TotalMilliseconds;
        var previous = Interlocked.Exchange(ref _learnedOffsetMilliseconds, offset);
        return previous != offset;
    }

    /// <summary>Whether a server error text describes a rejected timestamp.</summary>
    public static bool IsTimestampRejection(string? text) =>
        text is not null
        && (text.Contains(OndoErrorCodes.TimestampTooFar, StringComparison.OrdinalIgnoreCase)
            || text.Contains("timestamp too far", StringComparison.OrdinalIgnoreCase));

    internal static bool TryParseServerTime(string? text, out long serverMilliseconds)
    {
        serverMilliseconds = 0;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var match = ServerTimePattern().Match(text);
        return match.Success && long.TryParse(match.Groups[1].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out serverMilliseconds);
    }

    [GeneratedRegex(@"current time unixMilli\D{0,3}(\d{12,16})", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ServerTimePattern();
}
