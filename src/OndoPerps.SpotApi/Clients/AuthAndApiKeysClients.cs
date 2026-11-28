using OndoPerps.SpotApi.Internal.Http;
using OndoPerps.SpotApi.Internal.Serialization;
using OndoPerps.SpotApi.Models;

namespace OndoPerps.SpotApi.Clients;

/// <summary>
/// Sign-In with Ethereum (SIWE) challenge relay and JWT management. The package contains no wallet cryptography:
/// your back-end requests a challenge, your front-end has the user's wallet sign it with <c>personal_sign</c>,
/// and your back-end completes the challenge to obtain a JWT.
/// </summary>
public interface IAuthClient
{
    /// <summary>Starts a SIWE login (<c>POST /v1/auth/erc-4361/login/get_challenge</c>). Send <see cref="SiweChallenge.Message"/> to the wallet for signing.</summary>
    /// <param name="walletAddress">The user's EVM wallet address.</param>
    /// <param name="chainId">Chain ID for the challenge; Ondo Perps uses Ethereum mainnet (<c>1</c>).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<SiweChallenge> GetLoginChallengeAsync(string walletAddress, string chainId = "1", CancellationToken cancellationToken = default);

    /// <summary>Completes a SIWE login with the wallet signature and returns a JWT (<c>POST /v1/auth/erc-4361/login/complete_challenge</c>).</summary>
    Task<AuthToken> CompleteLoginChallengeAsync(string challengeId, string signature, string? source = null, CancellationToken cancellationToken = default);

    /// <summary>Starts adding a withdrawal address to the address book (<c>POST /v1/auth/erc-4361/address_book/get_challenge</c>).</summary>
    Task<SiweChallenge> GetAddressBookChallengeAsync(string walletAddress, string withdrawalAddress, string chainId = "1", CancellationToken cancellationToken = default);

    /// <summary>Completes adding a withdrawal address (<c>POST /v1/auth/erc-4361/address_book/complete_challenge</c>).</summary>
    Task CompleteAddressBookChallengeAsync(string challengeId, string signature, string? label = null, CancellationToken cancellationToken = default);

    /// <summary>Invalidates all JWTs of the account (<c>GET /v1/auth/invalidate_jwt</c>).</summary>
    Task InvalidateJwtAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Accepts the terms and privacy policy after the first login (<c>POST /v1/agreement</c>).
    /// Experimental: documented in the builder guide but not in the OpenAPI specification.
    /// </summary>
    Task AcceptAgreementAsync(int termsVersion = 1, int privacyVersion = 1, CancellationToken cancellationToken = default);
}

/// <summary>API key management. Requires <see cref="JwtCredentials"/>: API keys cannot create or manage other API keys.</summary>
public interface IApiKeysClient
{
    /// <summary>Lists API keys (<c>GET /v1/api_keys</c>).</summary>
    Task<IReadOnlyList<ApiKeyInfo>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Creates an API key (<c>POST /v1/api_keys</c>). The secret is returned only once.</summary>
    /// <param name="name">Key name.</param>
    /// <param name="scopes">Permissions beyond read access, for example <see cref="ApiKeyScope.Trade"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ApiKeyCreated> CreateAsync(string name, IReadOnlyList<ApiKeyScope> scopes, CancellationToken cancellationToken = default);

    /// <summary>Deletes an API key (<c>DELETE /v1/api_keys/{id}</c>).</summary>
    Task DeleteAsync(string keyId, CancellationToken cancellationToken = default);

    /// <summary>Adds an IPv4 address to a key's allowlist (<c>POST /v1/api_keys/{id}/ip_whitelist</c>). Up to 16 per key.</summary>
    Task AddAllowedIpAsync(string keyId, string ipAddress, CancellationToken cancellationToken = default);

    /// <summary>Removes an IPv4 address from a key's allowlist (<c>DELETE /v1/api_keys/{id}/ip_whitelist</c>).</summary>
    Task RemoveAllowedIpAsync(string keyId, string ipAddress, CancellationToken cancellationToken = default);
}

internal sealed class AuthClient(OndoRestTransport transport) : IAuthClient
{
    public async Task<SiweChallenge> GetLoginChallengeAsync(string walletAddress, string chainId = "1", CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(walletAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(chainId);
        var body = OndoRestTransport.Serialize(new LoginChallengeRequest { WalletAddress = walletAddress, ChainId = chainId }, OndoJsonContext.Default.LoginChallengeRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/auth/erc-4361/login/get_challenge", null, body, AuthRequirement.None, OndoJsonContext.Default.SiweChallenge, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The challenge response was empty.");
    }

    public async Task<AuthToken> CompleteLoginChallengeAsync(string challengeId, string signature, string? source = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(challengeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(signature);
        var body = OndoRestTransport.Serialize(new CompleteChallengeRequest { Id = challengeId, Signature = signature, Source = source }, OndoJsonContext.Default.CompleteChallengeRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/auth/erc-4361/login/complete_challenge", null, body, AuthRequirement.None, OndoJsonContext.Default.AuthToken, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The login response was empty.");
    }

    public async Task<SiweChallenge> GetAddressBookChallengeAsync(string walletAddress, string withdrawalAddress, string chainId = "1", CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(walletAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(withdrawalAddress);
        var body = OndoRestTransport.Serialize(
            new AddressBookChallengeRequest { WalletAddress = walletAddress, WithdrawalAddress = withdrawalAddress, ChainId = chainId },
            OndoJsonContext.Default.AddressBookChallengeRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/auth/erc-4361/address_book/get_challenge", null, body, AuthRequirement.Required, OndoJsonContext.Default.SiweChallenge, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The challenge response was empty.");
    }

    public Task CompleteAddressBookChallengeAsync(string challengeId, string signature, string? label = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(challengeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(signature);
        var body = OndoRestTransport.Serialize(new AddressBookCompleteRequest { Id = challengeId, Signature = signature, AddressLabel = label }, OndoJsonContext.Default.AddressBookCompleteRequest);
        return transport.SendAsync(HttpMethod.Post, "v1/auth/erc-4361/address_book/complete_challenge", null, body, AuthRequirement.Required, cancellationToken);
    }

    public Task InvalidateJwtAsync(CancellationToken cancellationToken = default) =>
        transport.SendAsync(HttpMethod.Get, "v1/auth/invalidate_jwt", null, null, AuthRequirement.Required, cancellationToken);

    public Task AcceptAgreementAsync(int termsVersion = 1, int privacyVersion = 1, CancellationToken cancellationToken = default)
    {
        var body = OndoRestTransport.Serialize(new AgreementRequest { TermsVersion = termsVersion, PrivacyVersion = privacyVersion }, OndoJsonContext.Default.AgreementRequest);
        return transport.SendAsync(HttpMethod.Post, "v1/agreement", null, body, AuthRequirement.Required, cancellationToken);
    }
}

internal sealed class ApiKeysClient(OndoRestTransport transport) : IApiKeysClient
{
    public async Task<IReadOnlyList<ApiKeyInfo>> ListAsync(CancellationToken cancellationToken = default) =>
        await transport.SendAsync(HttpMethod.Get, "v1/api_keys", null, null, AuthRequirement.JwtRequired, OndoJsonContext.Default.ListApiKeyInfo, cancellationToken).ConfigureAwait(false)
        ?? [];

    public async Task<ApiKeyCreated> CreateAsync(string name, IReadOnlyList<ApiKeyScope> scopes, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(scopes);
        var body = OndoRestTransport.Serialize(new CreateApiKeyRequest { Name = name, Scopes = scopes }, OndoJsonContext.Default.CreateApiKeyRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/api_keys", null, body, AuthRequirement.JwtRequired, OndoJsonContext.Default.ApiKeyCreated, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The API key response was empty.");
    }

    public Task DeleteAsync(string keyId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        return transport.SendAsync(HttpMethod.Delete, "v1/api_keys/" + Uri.EscapeDataString(keyId), null, null, AuthRequirement.JwtRequired, cancellationToken);
    }

    public Task AddAllowedIpAsync(string keyId, string ipAddress, CancellationToken cancellationToken = default) =>
        SendIpAsync(HttpMethod.Post, keyId, ipAddress, cancellationToken);

    public Task RemoveAllowedIpAsync(string keyId, string ipAddress, CancellationToken cancellationToken = default) =>
        SendIpAsync(HttpMethod.Delete, keyId, ipAddress, cancellationToken);

    private Task SendIpAsync(HttpMethod method, string keyId, string ipAddress, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(ipAddress);
        var body = OndoRestTransport.Serialize(new IpAddressRequest { Ip = ipAddress }, OndoJsonContext.Default.IpAddressRequest);
        return transport.SendAsync(method, "v1/api_keys/" + Uri.EscapeDataString(keyId) + "/ip_whitelist", null, body, AuthRequirement.JwtRequired, cancellationToken);
    }
}
