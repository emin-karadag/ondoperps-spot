using System.Text.Json.Serialization;

using OndoPerps.SpotApi.Internal.Serialization;

namespace OndoPerps.SpotApi.Models;

/// <summary>A Sign-In with Ethereum (ERC-4361) challenge. Have the user's wallet sign <see cref="Message"/> with <c>personal_sign</c>.</summary>
public sealed record SiweChallenge
{
    /// <summary>Challenge ID; send it back with the signature.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>The ERC-4361 message to sign.</summary>
    [JsonPropertyName("message")]
    public string Message { get; init; } = string.Empty;
}

/// <summary>A JWT issued after a completed SIWE login.</summary>
public sealed record AuthToken
{
    /// <summary>Login identifier (wallet address).</summary>
    [JsonPropertyName("identifier")]
    public string? Identifier { get; init; }

    /// <summary>Authentication type.</summary>
    [JsonPropertyName("authType")]
    public string? AuthType { get; init; }

    /// <summary>Account ID.</summary>
    [JsonPropertyName("accountId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? AccountId { get; init; }

    /// <summary>Issue time (Unix seconds).</summary>
    [JsonPropertyName("issuedAtSecs")]
    public long IssuedAtUnixSeconds { get; init; }

    /// <summary>Expiry time (Unix seconds).</summary>
    [JsonPropertyName("expirationSecs")]
    public long ExpirationUnixSeconds { get; init; }

    /// <summary>The JWT. Treat it as a secret.</summary>
    [JsonPropertyName("token")]
    public string Token { get; init; } = string.Empty;

    /// <summary>Whether this login created a new account (accept the agreement before trading).</summary>
    [JsonPropertyName("newAccount")]
    public bool NewAccount { get; init; }

    /// <summary>Expiry time.</summary>
    [JsonIgnore]
    public DateTimeOffset ExpiresAt => DateTimeOffset.FromUnixTimeSeconds(ExpirationUnixSeconds);

    /// <summary>Creates <see cref="JwtCredentials"/> from this token.</summary>
    public JwtCredentials ToCredentials() => JwtCredentials.FromToken(Token);

    /// <inheritdoc />
    public override string ToString() => $"AuthToken {{ AccountId = {AccountId}, ExpiresAt = {ExpiresAt:O}, Token = *** }}";
}

internal sealed record LoginChallengeRequest
{
    [JsonPropertyName("walletAddress")]
    public string WalletAddress { get; init; } = string.Empty;

    [JsonPropertyName("chainId")]
    public string ChainId { get; init; } = "1";
}

internal sealed record CompleteChallengeRequest
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("signature")]
    public string Signature { get; init; } = string.Empty;

    [JsonPropertyName("source")]
    public string? Source { get; init; }
}

internal sealed record AddressBookChallengeRequest
{
    [JsonPropertyName("walletAddress")]
    public string WalletAddress { get; init; } = string.Empty;

    [JsonPropertyName("chainId")]
    public string ChainId { get; init; } = "1";

    [JsonPropertyName("withdrawalAddress")]
    public string WithdrawalAddress { get; init; } = string.Empty;
}

internal sealed record AddressBookCompleteRequest
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("signature")]
    public string Signature { get; init; } = string.Empty;

    [JsonPropertyName("addressLabel")]
    public string? AddressLabel { get; init; }
}

internal sealed record AgreementRequest
{
    [JsonPropertyName("termsVersion")]
    public int TermsVersion { get; init; }

    [JsonPropertyName("privacyVersion")]
    public int PrivacyVersion { get; init; }
}

/// <summary>An API key permission. Read access (<c>view</c>) is granted to every key.</summary>
[JsonConverter(typeof(OndoStringValueConverter<ApiKeyScope>))]
public readonly record struct ApiKeyScope(string Value) : IOndoStringValue<ApiKeyScope>
{
    /// <summary>Read access (implicit on every key).</summary>
    public static ApiKeyScope View { get; } = new("view");

    /// <summary>Place, amend and cancel orders.</summary>
    public static ApiKeyScope Trade { get; } = new("trade");

    /// <summary>Move funds between wallets.</summary>
    public static ApiKeyScope Transfer { get; } = new("transfer");

    static ApiKeyScope IOndoStringValue<ApiKeyScope>.Create(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>An API key (the secret is never returned after creation).</summary>
public sealed record ApiKeyInfo
{
    /// <summary>Key ID (<c>ondoKeyId_…</c>).</summary>
    [JsonPropertyName("keyId")]
    public string KeyId { get; init; } = string.Empty;

    /// <summary>Key name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>Creation time.</summary>
    [JsonPropertyName("createdAt")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Permissions.</summary>
    [JsonPropertyName("scopes")]
    public IReadOnlyList<ApiKeyScope> Scopes { get; init => field = value ?? []; } = [];

    /// <summary>Allowed IPv4 addresses (empty means any).</summary>
    [JsonPropertyName("whitelistedIPs")]
    public IReadOnlyList<string> WhitelistedIps { get; init => field = value ?? []; } = [];
}

/// <summary>A newly created API key, including its secret (returned only once).</summary>
public sealed record ApiKeyCreated
{
    /// <summary>Key ID (<c>ondoKeyId_…</c>).</summary>
    [JsonPropertyName("keyId")]
    public string KeyId { get; init; } = string.Empty;

    /// <summary>Key name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>Creation time.</summary>
    [JsonPropertyName("createdAt")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Permissions.</summary>
    [JsonPropertyName("scopes")]
    public IReadOnlyList<ApiKeyScope> Scopes { get; init => field = value ?? []; } = [];

    /// <summary>The secret (<c>ondoApiSecret_…</c>). Store it securely; it cannot be retrieved again.</summary>
    [JsonPropertyName("secretKey")]
    public string SecretKey { get; init; } = string.Empty;

    /// <summary>Creates <see cref="ApiKeyCredentials"/> for this key.</summary>
    public ApiKeyCredentials ToCredentials() => new(KeyId, SecretKey);

    /// <inheritdoc />
    public override string ToString() => $"ApiKeyCreated {{ KeyId = {KeyId}, Name = {Name}, SecretKey = *** }}";
}

internal sealed record CreateApiKeyRequest
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("scopes")]
    public IReadOnlyList<ApiKeyScope> Scopes { get; init => field = value ?? []; } = [];
}

internal sealed record IpAddressRequest
{
    [JsonPropertyName("ip")]
    public string Ip { get; init; } = string.Empty;
}
