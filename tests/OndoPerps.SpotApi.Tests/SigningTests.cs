using System.Text;

using OndoPerps.SpotApi.Internal;
using OndoPerps.SpotApi.Tests.Infrastructure;

namespace OndoPerps.SpotApi.Tests;

/// <summary>
/// Expected values were computed independently with the Python reference implementation from the
/// Ondo Perps Spot API guide (<c>hmac.new(secret, (ts + method + path).encode() + body, sha256).hexdigest()</c>).
/// </summary>
public sealed class SigningTests
{
    private const string Secret = "ondoApiSecret_0123456789abcdef";
    private const string Timestamp = "1764201600000";

    [Fact]
    public void Get_with_query_matches_reference_vector() =>
        Assert.Equal(
            "4f636d115e21bc8f01ff83267ad709626d512304f166bb82da545c7e6f88c48b",
            OndoSigner.SignRest(Secret, Timestamp, "GET", "/v1/spot/orders?market=SPY-USDC&limit=100", []));

    [Fact]
    public void Post_with_body_matches_reference_vector()
    {
        var body = Encoding.UTF8.GetBytes("""{"market":"SPY-USDC","side":"buy","type":"limit","size":"1.5","price":"500.25","timeInForce":"GTC"}""");
        Assert.Equal(
            "2429641ad2d6c44c3a46aad2461cbd6c7d1a0d41770344454acc26b204cfa0da",
            OndoSigner.SignRest(Secret, Timestamp, "POST", "/v1/spot/orders", body));
    }

    [Fact]
    public void Bodyless_delete_with_client_order_path_matches_reference_vector() =>
        Assert.Equal(
            "2114de8dd047efabc00a837b6a30d0b6cfd10f4fffd4d85ad66462ae83ce0970",
            OndoSigner.SignRest(Secret, Timestamp, "DELETE", "/v1/spot/orders/client:my-order_1", []));

    [Fact]
    public void Batch_cancel_with_encoded_query_matches_reference_vector() =>
        Assert.Equal(
            "5d620b0bdab8407e9b11856480c6082e119346238f5dc48bdeba48900a30b65a",
            OndoSigner.SignRest(Secret, Timestamp, "DELETE", "/v1/spot/orders/batch?orderIDs=abc,client%3Amy-order_1", []));

    [Fact]
    public void WebSocket_login_matches_reference_vector() =>
        Assert.Equal(
            "e5d8a4f001b25eeb6cfcdc188da19d5d51bab69d3fbff33a322229108cdabe18",
            OndoSigner.SignWebSocketLogin(Secret, Timestamp));

    [Fact]
    public void Method_is_uppercased_before_signing() =>
        Assert.Equal(
            OndoSigner.SignRest(Secret, Timestamp, "GET", "/v1/spot/balances", []),
            OndoSigner.SignRest(Secret, Timestamp, "get", "/v1/spot/balances", []));

    [Fact]
    public void Timestamp_is_unix_milliseconds_with_clock_skew()
    {
        var time = new SteppingTimeProvider(DateTimeOffset.FromUnixTimeMilliseconds(1_764_201_600_000));
        Assert.Equal("1764201602001", OndoSigner.Timestamp(time, TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void Credentials_never_print_the_secret()
    {
        var credentials = new ApiKeyCredentials("ondoKeyId_a12b56c7d8e9f0", Secret);
        Assert.DoesNotContain(Secret, credentials.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("abcdef", credentials.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("token-value", JwtCredentials.FromToken("token-value").ToString(), StringComparison.Ordinal);
    }
}
