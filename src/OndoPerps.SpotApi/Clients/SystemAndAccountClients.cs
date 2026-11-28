using OndoPerps.SpotApi.Internal.Http;
using OndoPerps.SpotApi.Internal.Serialization;
using OndoPerps.SpotApi.Models;

namespace OndoPerps.SpotApi.Clients;

/// <summary>Public health and status endpoints.</summary>
public interface ISystemClient
{
    /// <summary>Returns public API and system status (<c>GET /status</c>).</summary>
    Task<ApiStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>Simple health check (<c>GET /hello</c>); returns <see langword="true"/> when the API answers.</summary>
    Task<bool> PingAsync(CancellationToken cancellationToken = default);
}

/// <summary>Account information for the authenticated user.</summary>
public interface IAccountClient
{
    /// <summary>Returns account information (<c>GET /v1/account</c>).</summary>
    Task<AccountInfo> GetAccountAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns the number of open Spot orders (<c>GET /v1/counts/orders</c>).</summary>
    Task<int> GetOpenSpotOrderCountAsync(CancellationToken cancellationToken = default);
}

internal sealed class SystemClient(OndoRestTransport transport) : ISystemClient
{
    public async Task<ApiStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        await transport.SendAsync(HttpMethod.Get, "status", null, null, AuthRequirement.None, OndoJsonContext.Default.ApiStatus, cancellationToken).ConfigureAwait(false)
        ?? new ApiStatus();

    public async Task<bool> PingAsync(CancellationToken cancellationToken = default)
    {
        var hello = await transport.SendRawAsync(HttpMethod.Get, "hello", null, AuthRequirement.None, OndoJsonContext.Default.HelloResponse, cancellationToken).ConfigureAwait(false);
        return hello.Hello is not null;
    }
}

internal sealed class AccountClient(OndoRestTransport transport) : IAccountClient
{
    public async Task<AccountInfo> GetAccountAsync(CancellationToken cancellationToken = default) =>
        await transport.SendAsync(HttpMethod.Get, "v1/account", null, null, AuthRequirement.Required, OndoJsonContext.Default.AccountInfo, cancellationToken).ConfigureAwait(false)
        ?? throw new OndoTransportException("The account response was empty.");

    public async Task<int> GetOpenSpotOrderCountAsync(CancellationToken cancellationToken = default)
    {
        var counts = await transport.SendAsync(HttpMethod.Get, "v1/counts/orders", null, null, AuthRequirement.Required, OndoJsonContext.Default.OpenOrderCounts, cancellationToken).ConfigureAwait(false);
        return counts?.Spot?.Open ?? 0;
    }
}
