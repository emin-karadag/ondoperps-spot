using System.Buffers;
using System.Buffers.Text;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

using OndoPerps.SpotApi.Models;

namespace OndoPerps.SpotApi.Internal.Serialization;

/// <summary>Reads decimals from JSON strings or numbers and writes them as invariant-culture strings (the API's wire format).</summary>
internal sealed class DecimalStringConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ReadDecimal(ref reader) ?? 0m;

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
        writer.WriteStringValue(Format(value));

    internal static string Format(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    internal static decimal? ReadDecimal(ref Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                return reader.GetDecimal();
            case JsonTokenType.String:
                var text = reader.GetString();
                if (string.IsNullOrWhiteSpace(text))
                {
                    return null;
                }

                if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                {
                    return parsed;
                }

                throw new JsonException($"'{text}' is not a valid decimal.");
            case JsonTokenType.Null:
                return null;
            default:
                throw new JsonException($"Unexpected token {reader.TokenType} for a decimal value.");
        }
    }
}

/// <summary>Nullable variant of <see cref="DecimalStringConverter"/>; empty strings and <c>null</c> become <see langword="null"/>.</summary>
internal sealed class NullableDecimalStringConverter : JsonConverter<decimal?>
{
    public override bool HandleNull => true;

    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        DecimalStringConverter.ReadDecimal(ref reader);

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value is { } v)
        {
            writer.WriteStringValue(DecimalStringConverter.Format(v));
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}

/// <summary>
/// Parses RFC 3339 timestamps with any number of fractional-second digits (the API sends up to 9, .NET keeps 7).
/// </summary>
internal sealed class FlexibleDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ReadValue(ref reader) ?? default;

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("O", CultureInfo.InvariantCulture));

    internal static DateTimeOffset? ReadValue(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var unix))
        {
            // Defensive: treat 13-digit numbers as milliseconds, shorter ones as seconds.
            return unix > 99_999_999_999 ? DateTimeOffset.FromUnixTimeMilliseconds(unix) : DateTimeOffset.FromUnixTimeSeconds(unix);
        }

        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Unexpected token {reader.TokenType} for a timestamp.");
        }

        if (reader.TryGetDateTimeOffset(out var fast))
        {
            return fast;
        }

        var text = reader.GetString();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (TryParse(text, out var parsed))
        {
            return parsed;
        }

        throw new JsonException($"'{text}' is not a valid RFC 3339 timestamp.");
    }

    internal static bool TryParse(string text, out DateTimeOffset value)
    {
        var normalized = TrimFraction(text);
        return DateTimeOffset.TryParse(normalized, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out value);
    }

    private static string TrimFraction(string text)
    {
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        if (dot < 0)
        {
            return text;
        }

        var end = dot + 1;
        while (end < text.Length && char.IsAsciiDigit(text[end]))
        {
            end++;
        }

        var digits = end - dot - 1;
        return digits <= 7 ? text : string.Concat(text.AsSpan(0, dot + 8), text.AsSpan(end));
    }
}

/// <summary>Nullable variant of <see cref="FlexibleDateTimeOffsetConverter"/>.</summary>
internal sealed class NullableFlexibleDateTimeOffsetConverter : JsonConverter<DateTimeOffset?>
{
    public override bool HandleNull => true;

    public override DateTimeOffset? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        FlexibleDateTimeOffsetConverter.ReadValue(ref reader);

    public override void Write(Utf8JsonWriter writer, DateTimeOffset? value, JsonSerializerOptions options)
    {
        if (value is { } v)
        {
            writer.WriteStringValue(v.ToString("O", CultureInfo.InvariantCulture));
        }
        else
        {
            writer.WriteNullValue();
        }
    }
}

/// <summary>Reads strings, numbers or booleans as a string (for loosely typed fields such as <c>logIndex</c>).</summary>
internal sealed class FlexibleStringConverter : JsonConverter<string>
{
    public override bool HandleNull => false;

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.String => reader.GetString(),
        JsonTokenType.Number => Number(ref reader),
        JsonTokenType.True => "true",
        JsonTokenType.False => "false",
        JsonTokenType.Null => null,
        _ => throw new JsonException($"Unexpected token {reader.TokenType} for a string value."),
    };

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);

    private static string Number(ref Utf8JsonReader reader)
    {
        var span = reader.HasValueSequence ? reader.ValueSequence.ToArray() : reader.ValueSpan.ToArray();
        return System.Text.Encoding.UTF8.GetString(span);
    }
}

/// <summary>Reads a <c>[price, size]</c> pair of decimal strings.</summary>
internal sealed class BookLevelConverter : JsonConverter<BookLevel>
{
    public override BookLevel Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("A book level must be a [price, size] array.");
        }

        // Read up to two values; tolerate short arrays and skip extra elements for forward compatibility.
        Span<decimal> values = [0m, 0m];
        var index = 0;
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (index < 2 && reader.TokenType is JsonTokenType.String or JsonTokenType.Number or JsonTokenType.Null)
            {
                values[index] = DecimalStringConverter.ReadDecimal(ref reader) ?? 0m;
            }
            else
            {
                reader.Skip();
            }

            index++;
        }

        return new BookLevel(values[0], values[1]);
    }

    public override void Write(Utf8JsonWriter writer, BookLevel value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteStringValue(DecimalStringConverter.Format(value.Price));
        writer.WriteStringValue(DecimalStringConverter.Format(value.Size));
        writer.WriteEndArray();
    }
}

/// <summary>Reads <c>timeInForce</c> leniently: empty, missing or unknown values become <see langword="null"/> instead of failing the whole response.</summary>
internal sealed class LenientTimeInForceConverter : JsonConverter<TimeInForce?>
{
    public override bool HandleNull => true;

    public override TimeInForce? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return null;
        }

        return reader.GetString()?.ToUpperInvariant() switch
        {
            "GTC" => TimeInForce.GoodTillCanceled,
            "IOC" => TimeInForce.ImmediateOrCancel,
            _ => null,
        };
    }

    public override void Write(Utf8JsonWriter writer, TimeInForce? value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case TimeInForce.GoodTillCanceled:
                writer.WriteStringValue("GTC");
                break;
            case TimeInForce.ImmediateOrCancel:
                writer.WriteStringValue("IOC");
                break;
            default:
                writer.WriteNullValue();
                break;
        }
    }
}

/// <summary>Contract for extensible string-backed value types (unknown server values are preserved, not rejected).</summary>
internal interface IOndoStringValue<TSelf>
    where TSelf : struct, IOndoStringValue<TSelf>
{
    string Value { get; }

    static abstract TSelf Create(string value);
}

/// <summary>Serializes an extensible string value type as its raw string.</summary>
internal sealed class OndoStringValueConverter<T> : JsonConverter<T>
    where T : struct, IOndoStringValue<T>
{
    public override bool HandleNull => true;

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.Null => T.Create(string.Empty),
        JsonTokenType.String => T.Create(reader.GetString() ?? string.Empty),
        JsonTokenType.Number => T.Create(Utf8Number(ref reader)),
        _ => throw new JsonException($"Unexpected token {reader.TokenType} for {typeof(T).Name}."),
    };

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Value ?? string.Empty);

    private static string Utf8Number(ref Utf8JsonReader reader)
    {
        if (reader.TryGetInt64(out var integer))
        {
            Span<byte> buffer = stackalloc byte[24];
            if (Utf8Formatter.TryFormat(integer, buffer, out var written))
            {
                return System.Text.Encoding.UTF8.GetString(buffer[..written]);
            }
        }

        return reader.GetDecimal().ToString(CultureInfo.InvariantCulture);
    }
}
