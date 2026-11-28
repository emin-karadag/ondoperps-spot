using System.Globalization;
using System.Text;

namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>Builds a percent-encoded query string, preserving parameter order (the order is part of the signature).</summary>
internal sealed class QueryString
{
    private readonly StringBuilder _builder = new();

    public bool IsEmpty => _builder.Length == 0;

    public QueryString Add(string name, string? value)
    {
        if (value is null)
        {
            return this;
        }

        _builder.Append(_builder.Length == 0 ? '?' : '&')
            .Append(Uri.EscapeDataString(name))
            .Append('=')
            .Append(Uri.EscapeDataString(value));
        return this;
    }

    /// <summary>Adds a comma-separated list; each item is encoded individually and joined with a literal comma.</summary>
    public QueryString AddList(string name, IEnumerable<string>? values)
    {
        if (values is null)
        {
            return this;
        }

        var encoded = string.Join(',', values.Select(Uri.EscapeDataString));
        if (encoded.Length == 0)
        {
            return this;
        }

        _builder.Append(_builder.Length == 0 ? '?' : '&')
            .Append(Uri.EscapeDataString(name))
            .Append('=')
            .Append(encoded);
        return this;
    }

    public QueryString Add(string name, int? value) =>
        value is null ? this : Add(name, value.Value.ToString(CultureInfo.InvariantCulture));

    public QueryString Add(string name, long? value) =>
        value is null ? this : Add(name, value.Value.ToString(CultureInfo.InvariantCulture));

    public QueryString Add(string name, bool? value) =>
        value is null ? this : Add(name, value.Value ? "true" : "false");

    /// <summary>Adds a timestamp as Unix milliseconds.</summary>
    public QueryString AddUnixMilliseconds(string name, DateTimeOffset? value) =>
        value is null ? this : Add(name, value.Value.ToUnixTimeMilliseconds());

    /// <summary>Adds a timestamp as Unix seconds.</summary>
    public QueryString AddUnixSeconds(string name, DateTimeOffset? value) =>
        value is null ? this : Add(name, value.Value.ToUnixTimeSeconds());

    public override string ToString() => _builder.ToString();
}
