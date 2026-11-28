using System.Runtime.CompilerServices;

namespace OndoPerps.SpotApi.Clients;

internal static class Pagination
{
    /// <summary>Walks every page until <c>nextCursor</c> is empty (a short page does not end the walk).</summary>
    public static async IAsyncEnumerable<T> EnumerateAsync<T>(
        Func<string?, CancellationToken, Task<Page<T>>> fetchPage,
        string? startCursor,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var cursor = startCursor;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var page = await fetchPage(cursor, cancellationToken).ConfigureAwait(false);
            foreach (var item in page.Items)
            {
                yield return item;
            }

            if (page.NextCursor is null || !seen.Add(page.NextCursor))
            {
                yield break;
            }

            cursor = page.NextCursor;
        }
    }

    public static void ValidateLimit(int? limit)
    {
        if (limit is { } value)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, nameof(limit));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1000, nameof(limit));
        }
    }
}
