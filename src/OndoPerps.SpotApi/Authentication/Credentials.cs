namespace OndoPerps.SpotApi;

/// <summary>
/// API key credentials created in the Ondo Perps web app (Account → API Keys).
/// This is the primary way to authenticate trading, balance, transfer and wallet requests.
/// </summary>
/// <remarks>
/// The key ID starts with <c>ondoKeyId_</c> and the secret with <c>ondoApiSecret_</c>.
/// Both values are used exactly as shown in the web app, including their prefixes.
/// The secret never appears in <see cref="ToString"/> output.
/// </remarks>
public sealed class ApiKeyCredentials
{
    /// <summary>Creates API key credentials.</summary>
    /// <param name="keyId">The full API key ID, including the <c>ondoKeyId_</c> prefix.</param>
    /// <param name="secret">The full API secret, including the <c>ondoApiSecret_</c> prefix.</param>
    public ApiKeyCredentials(string keyId, string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        KeyId = keyId.Trim();
        Secret = secret.Trim();
    }

    /// <summary>The full API key ID (sent in the <c>ONDO-KEY-ID</c> header).</summary>
    public string KeyId { get; }

    internal string Secret { get; }

    /// <inheritdoc />
    public override string ToString() => $"ApiKeyCredentials {{ KeyId = {Mask(KeyId)} }}";

    internal static string Mask(string value) =>
        value.Length <= 14 ? "***" : string.Concat(value.AsSpan(0, 10), "…", value.AsSpan(value.Length - 4));
}

/// <summary>Supplies a JSON Web Token (JWT) for requests that require wallet (SIWE) authentication.</summary>
public interface IJwtTokenProvider
{
    /// <summary>Returns a valid JWT. Implementations may refresh or cache the token.</summary>
    ValueTask<string> GetTokenAsync(CancellationToken cancellationToken);
}

/// <summary>
/// JWT credentials obtained through the Sign-In with Ethereum (SIWE) flow.
/// Only needed for API key management, the address-book challenge, JWT invalidation and the agreement endpoint.
/// </summary>
public sealed class JwtCredentials
{
    /// <summary>Creates JWT credentials backed by a token provider (for example, one that refreshes expiring tokens).</summary>
    public JwtCredentials(IJwtTokenProvider tokenProvider)
    {
        ArgumentNullException.ThrowIfNull(tokenProvider);
        TokenProvider = tokenProvider;
    }

    /// <summary>The provider used to obtain the token for each request.</summary>
    public IJwtTokenProvider TokenProvider { get; }

    /// <summary>Creates JWT credentials from a fixed token, for example one forwarded by your front-end.</summary>
    public static JwtCredentials FromToken(string token) => new(new StaticJwtTokenProvider(token));

    /// <inheritdoc />
    public override string ToString() => "JwtCredentials { Token = *** }";

    private sealed class StaticJwtTokenProvider : IJwtTokenProvider
    {
        private readonly string _token;

        public StaticJwtTokenProvider(string token)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(token);
            _token = token.Trim();
        }

        public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken) => ValueTask.FromResult(_token);
    }
}

/// <summary>Either API key credentials (HMAC signing) or JWT credentials (Bearer token).</summary>
public union OndoCredentials(ApiKeyCredentials, JwtCredentials);
