namespace OndoPerps.SpotApi;

/// <summary>One page of a cursor-paginated result.</summary>
/// <typeparam name="T">Item type.</typeparam>
/// <remarks>
/// A short page does not mean the end of the data: continue while <see cref="HasMore"/> is <see langword="true"/>,
/// passing <see cref="NextCursor"/> with unchanged filters.
/// </remarks>
public sealed record Page<T>
{
    /// <summary>Creates a page.</summary>
    public Page(IReadOnlyList<T> items, string? nextCursor, string? previousCursor)
    {
        Items = items;
        NextCursor = string.IsNullOrEmpty(nextCursor) ? null : nextCursor;
        PreviousCursor = string.IsNullOrEmpty(previousCursor) ? null : previousCursor;
    }

    /// <summary>The items on this page (never <see langword="null"/>).</summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>Opaque cursor for the next page, or <see langword="null"/> at the end.</summary>
    public string? NextCursor { get; }

    /// <summary>Opaque cursor for the previous page, if provided.</summary>
    public string? PreviousCursor { get; }

    /// <summary>Whether another page is available.</summary>
    public bool HasMore => NextCursor is not null;
}
