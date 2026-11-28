using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace OndoPerps.SpotApi.Internal;

/// <summary>HMAC-SHA256 signing as specified by the Ondo Perps API key authentication docs.</summary>
internal static class OndoSigner
{
    internal const string WebSocketLoginMessage = "ondo_perps_ws_login";

    /// <summary>
    /// <c>hex(HMAC_SHA256(UTF8(secret), UTF8(timestamp + METHOD + pathAndQuery) + body))</c>.
    /// The secret is used as-is, including its <c>ondoApiSecret_</c> prefix.
    /// </summary>
    internal static string SignRest(string secret, string timestamp, string method, string pathAndQuery, ReadOnlySpan<byte> body)
    {
        var prefix = string.Concat(timestamp, method.ToUpperInvariant(), pathAndQuery);
        var prefixLength = Encoding.UTF8.GetByteCount(prefix);
        var message = new byte[prefixLength + body.Length];
        Encoding.UTF8.GetBytes(prefix, message);
        body.CopyTo(message.AsSpan(prefixLength));
        return Sign(secret, message);
    }

    /// <summary><c>hex(HMAC_SHA256(UTF8(secret), UTF8(timestamp + "ondo_perps_ws_login")))</c>.</summary>
    internal static string SignWebSocketLogin(string secret, string timestamp) =>
        Sign(secret, Encoding.UTF8.GetBytes(timestamp + WebSocketLoginMessage));

    internal static string Timestamp(TimeProvider timeProvider, TimeSpan clockSkew) =>
        (timeProvider.GetUtcNow() + clockSkew).ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);

    private static string Sign(string secret, ReadOnlySpan<byte> message)
    {
        var key = Encoding.UTF8.GetBytes(secret);
        Span<byte> hash = stackalloc byte[HMACSHA256.HashSizeInBytes];
        HMACSHA256.HashData(key, message, hash);
        CryptographicOperations.ZeroMemory(key);
        return Convert.ToHexStringLower(hash);
    }
}
