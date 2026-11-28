using OndoPerps.SpotApi.Internal.Http;
using OndoPerps.SpotApi.Internal.Serialization;
using OndoPerps.SpotApi.Models;

namespace OndoPerps.SpotApi.Clients;

/// <summary>Deposits, withdrawals, deposit addresses and the withdrawal address book.</summary>
public interface IWalletClient
{
    /// <summary>Provisions a deposit address for an asset and network (<c>POST /v1/provision_address</c>).</summary>
    /// <param name="symbol">Asset, for example <c>USDC</c>.</param>
    /// <param name="network">Network, for example <see cref="Network.Ethereum"/>.</param>
    /// <param name="destination">Wallet credited by deposits. The account ID is looked up when omitted.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<ProvisionedAddress> ProvisionDepositAddressAsync(string symbol, Network network, WalletKey destination, CancellationToken cancellationToken = default);

    /// <summary>Lists deposit addresses for coins (<c>POST /v1/wallet/deposit_address/list</c>).</summary>
    Task<IReadOnlyList<DepositAddress>> ListDepositAddressesAsync(IReadOnlyList<string> coins, Network? network = null, WalletKey? destination = null, CancellationToken cancellationToken = default);

    /// <summary>Lists deposits (<c>GET /v1/wallet/deposits</c>).</summary>
    Task<IReadOnlyList<WalletDeposit>> ListDepositsAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns a deposit by transaction ID (<c>GET /v1/wallet/deposits/{id}</c>).</summary>
    Task<WalletDeposit> GetDepositAsync(string depositId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Submits a withdrawal (<c>POST /v1/withdraw</c>). Withdrawals are on-chain and cannot be recalled; the request is never retried.
    /// The destination must already be in the address book.
    /// </summary>
    Task<WithdrawalResult> WithdrawAsync(WithdrawRequest request, CancellationToken cancellationToken = default);

    /// <summary>Returns a withdrawal's status by exchange ID or by your customer withdrawal ID (<c>POST /v1/get_withdrawal_status</c>). Supply exactly one.</summary>
    Task<WithdrawalStatusDetails> GetWithdrawalStatusAsync(string? withdrawalId = null, string? customerWithdrawalId = null, CancellationToken cancellationToken = default);

    /// <summary>Lists withdrawals (<c>GET /v1/wallet/withdrawals</c>).</summary>
    Task<IReadOnlyList<WalletWithdrawal>> ListWithdrawalsAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns a withdrawal by ID (<c>GET /v1/wallet/withdrawals/{id}</c>).</summary>
    Task<WalletWithdrawal> GetWithdrawalAsync(string withdrawalId, CancellationToken cancellationToken = default);

    /// <summary>Returns withdrawal limits (<c>GET /v1/wallet/withdrawals/limit</c>).</summary>
    Task<WithdrawalLimits> GetWithdrawalLimitsAsync(CancellationToken cancellationToken = default);

    /// <summary>Exports deposits as CSV (<c>POST /v1/wallet/deposits/csv</c>). Dispose the returned stream.</summary>
    Task<Stream> ExportDepositsCsvAsync(DateTimeOffset? startTime = null, DateTimeOffset? endTime = null, CancellationToken cancellationToken = default);

    /// <summary>Exports withdrawals as CSV (<c>POST /v1/wallet/withdrawals/csv</c>). Dispose the returned stream.</summary>
    Task<Stream> ExportWithdrawalsCsvAsync(DateTimeOffset? startTime = null, DateTimeOffset? endTime = null, CancellationToken cancellationToken = default);

    /// <summary>Returns the withdrawal address book (<c>GET /v1/wallet/address_book</c>).</summary>
    Task<IReadOnlyList<AddressBookEntry>> GetAddressBookAsync(CancellationToken cancellationToken = default);

    /// <summary>Changes an address book label (<c>PUT /v1/wallet/address_book</c>). Add addresses with the address-book SIWE challenge.</summary>
    Task EditAddressBookEntryAsync(string withdrawalAddress, string label, CancellationToken cancellationToken = default);

    /// <summary>Removes an address from the address book (<c>DELETE /v1/wallet/address_book</c>).</summary>
    Task DeleteAddressBookEntryAsync(string withdrawalAddress, CancellationToken cancellationToken = default);
}

/// <summary>Sandbox-only helpers that credit or debit demo funds. Calls fail fast against production.</summary>
public interface ISandboxClient
{
    /// <summary>Credits demo funds (<c>POST /v1/sandbox_deposit</c>).</summary>
    /// <param name="symbol">Asset, for example <c>USDC</c>.</param>
    /// <param name="amount">Amount.</param>
    /// <param name="destination">Wallet to credit; the account ID is looked up when omitted.</param>
    /// <param name="chainId">Chain identifier, for example <see cref="ChainId.EthereumSepolia"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<SandboxDepositResult> DepositAsync(string symbol, decimal amount, WalletKey destination, ChainId chainId, CancellationToken cancellationToken = default);

    /// <summary>Debits demo funds (<c>POST /v1/sandbox_withdrawal</c>).</summary>
    Task<WithdrawalResult> WithdrawAsync(string customerWithdrawalId, string symbol, decimal amount, WalletKey source, CancellationToken cancellationToken = default);
}

internal sealed class WalletClient(OndoRestTransport transport, AccountIdResolver accounts) : IWalletClient
{
    public async Task<ProvisionedAddress> ProvisionDepositAddressAsync(string symbol, Network network, WalletKey destination, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentNullException.ThrowIfNull(destination);
        var resolved = await accounts.ResolveAsync(destination, cancellationToken).ConfigureAwait(false);
        var body = OndoRestTransport.Serialize(new ProvisionAddressRequest { Symbol = symbol, Network = network, DepositDestination = resolved }, OndoJsonContext.Default.ProvisionAddressRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/provision_address", null, body, AuthRequirement.Required, OndoJsonContext.Default.ProvisionedAddress, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The provision response was empty.");
    }

    public async Task<IReadOnlyList<DepositAddress>> ListDepositAddressesAsync(IReadOnlyList<string> coins, Network? network = null, WalletKey? destination = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(coins);
        if (coins.Count == 0)
        {
            throw new ArgumentException("At least one coin is required.", nameof(coins));
        }

        var body = OndoRestTransport.Serialize(new DepositAddressListRequest { Coins = coins, Network = network, DepositDestination = destination }, OndoJsonContext.Default.DepositAddressListRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/wallet/deposit_address/list", null, body, AuthRequirement.Required, OndoJsonContext.Default.ListDepositAddress, cancellationToken).ConfigureAwait(false)
            ?? [];
    }

    public async Task<IReadOnlyList<WalletDeposit>> ListDepositsAsync(CancellationToken cancellationToken = default) =>
        await transport.SendAsync(HttpMethod.Get, "v1/wallet/deposits", null, null, AuthRequirement.Required, OndoJsonContext.Default.ListWalletDeposit, cancellationToken).ConfigureAwait(false)
        ?? [];

    public async Task<WalletDeposit> GetDepositAsync(string depositId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(depositId);
        return await transport.SendAsync(HttpMethod.Get, "v1/wallet/deposits/" + Uri.EscapeDataString(depositId), null, null, AuthRequirement.Required, OndoJsonContext.Default.WalletDeposit, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The deposit response was empty.");
    }

    public async Task<WithdrawalResult> WithdrawAsync(WithdrawRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.CustomerWithdrawalId, nameof(request));
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Symbol, nameof(request));
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Address, nameof(request));
        if (request.Amount <= 0)
        {
            throw new ArgumentException("Amount must be positive.", nameof(request));
        }

        var body = OndoRestTransport.Serialize(request, OndoJsonContext.Default.WithdrawRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/withdraw", null, body, AuthRequirement.Required, OndoJsonContext.Default.WithdrawalResult, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The withdrawal response was empty. Query the status by customer withdrawal ID before retrying.");
    }

    public async Task<WithdrawalStatusDetails> GetWithdrawalStatusAsync(string? withdrawalId = null, string? customerWithdrawalId = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(withdrawalId) == string.IsNullOrWhiteSpace(customerWithdrawalId))
        {
            throw new ArgumentException("Supply exactly one of withdrawalId or customerWithdrawalId.");
        }

        var body = OndoRestTransport.Serialize(new WithdrawalStatusRequest { WithdrawalId = withdrawalId, CustomerWithdrawalId = customerWithdrawalId }, OndoJsonContext.Default.WithdrawalStatusRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/get_withdrawal_status", null, body, AuthRequirement.Required, OndoJsonContext.Default.WithdrawalStatusDetails, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The withdrawal status response was empty.");
    }

    public async Task<IReadOnlyList<WalletWithdrawal>> ListWithdrawalsAsync(CancellationToken cancellationToken = default) =>
        await transport.SendAsync(HttpMethod.Get, "v1/wallet/withdrawals", null, null, AuthRequirement.Required, OndoJsonContext.Default.ListWalletWithdrawal, cancellationToken).ConfigureAwait(false)
        ?? [];

    public async Task<WalletWithdrawal> GetWithdrawalAsync(string withdrawalId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(withdrawalId);
        return await transport.SendAsync(HttpMethod.Get, "v1/wallet/withdrawals/" + Uri.EscapeDataString(withdrawalId), null, null, AuthRequirement.Required, OndoJsonContext.Default.WalletWithdrawal, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The withdrawal response was empty.");
    }

    public async Task<WithdrawalLimits> GetWithdrawalLimitsAsync(CancellationToken cancellationToken = default) =>
        await transport.SendAsync(HttpMethod.Get, "v1/wallet/withdrawals/limit", null, null, AuthRequirement.Required, OndoJsonContext.Default.WithdrawalLimits, cancellationToken).ConfigureAwait(false)
        ?? new WithdrawalLimits();

    public Task<Stream> ExportDepositsCsvAsync(DateTimeOffset? startTime = null, DateTimeOffset? endTime = null, CancellationToken cancellationToken = default) =>
        transport.SendForStreamAsync(HttpMethod.Post, "v1/wallet/deposits/csv", null, TimeRange(startTime, endTime), AuthRequirement.Required, cancellationToken);

    public Task<Stream> ExportWithdrawalsCsvAsync(DateTimeOffset? startTime = null, DateTimeOffset? endTime = null, CancellationToken cancellationToken = default) =>
        transport.SendForStreamAsync(HttpMethod.Post, "v1/wallet/withdrawals/csv", null, TimeRange(startTime, endTime), AuthRequirement.Required, cancellationToken);

    public async Task<IReadOnlyList<AddressBookEntry>> GetAddressBookAsync(CancellationToken cancellationToken = default)
    {
        var response = await transport.SendAsync(HttpMethod.Get, "v1/wallet/address_book", null, null, AuthRequirement.Required, OndoJsonContext.Default.AddressBookResponse, cancellationToken).ConfigureAwait(false);
        return response?.AddressBook ?? [];
    }

    public Task EditAddressBookEntryAsync(string withdrawalAddress, string label, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(withdrawalAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        var body = OndoRestTransport.Serialize(new EditAddressRequest { WithdrawalAddress = withdrawalAddress, AddressLabel = label }, OndoJsonContext.Default.EditAddressRequest);
        return transport.SendAsync(HttpMethod.Put, "v1/wallet/address_book", null, body, AuthRequirement.Required, cancellationToken);
    }

    public Task DeleteAddressBookEntryAsync(string withdrawalAddress, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(withdrawalAddress);
        var body = OndoRestTransport.Serialize(new DeleteAddressRequest { WithdrawalAddress = withdrawalAddress }, OndoJsonContext.Default.DeleteAddressRequest);
        return transport.SendAsync(HttpMethod.Delete, "v1/wallet/address_book", null, body, AuthRequirement.Required, cancellationToken);
    }

    private static byte[] TimeRange(DateTimeOffset? startTime, DateTimeOffset? endTime) =>
        OndoRestTransport.Serialize(new UnixTimeRangeRequest { StartTime = startTime?.ToUnixTimeSeconds(), EndTime = endTime?.ToUnixTimeSeconds() }, OndoJsonContext.Default.UnixTimeRangeRequest);
}

internal sealed class SandboxClient(OndoRestTransport transport, AccountIdResolver accounts) : ISandboxClient
{
    public async Task<SandboxDepositResult> DepositAsync(string symbol, decimal amount, WalletKey destination, ChainId chainId, CancellationToken cancellationToken = default)
    {
        EnsureSandbox();
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentNullException.ThrowIfNull(destination);
        var resolved = await accounts.ResolveAsync(destination, cancellationToken).ConfigureAwait(false);
        var body = OndoRestTransport.Serialize(new SandboxDepositRequest { Symbol = symbol, Amount = amount, DepositDestination = resolved, ChainId = chainId }, OndoJsonContext.Default.SandboxDepositRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/sandbox_deposit", null, body, AuthRequirement.Required, OndoJsonContext.Default.SandboxDepositResult, cancellationToken).ConfigureAwait(false)
            ?? new SandboxDepositResult();
    }

    public async Task<WithdrawalResult> WithdrawAsync(string customerWithdrawalId, string symbol, decimal amount, WalletKey source, CancellationToken cancellationToken = default)
    {
        EnsureSandbox();
        ArgumentException.ThrowIfNullOrWhiteSpace(customerWithdrawalId);
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        ArgumentNullException.ThrowIfNull(source);
        var resolved = await accounts.ResolveAsync(source, cancellationToken).ConfigureAwait(false);
        var body = OndoRestTransport.Serialize(
            new SandboxWithdrawalRequest { CustomerWithdrawalId = customerWithdrawalId, Symbol = symbol, Amount = amount, From = resolved },
            OndoJsonContext.Default.SandboxWithdrawalRequest);
        return await transport.SendAsync(HttpMethod.Post, "v1/sandbox_withdrawal", null, body, AuthRequirement.Required, OndoJsonContext.Default.WithdrawalResult, cancellationToken).ConfigureAwait(false)
            ?? throw new OndoTransportException("The sandbox withdrawal response was empty.");
    }

    private void EnsureSandbox()
    {
        var baseAddress = transport.Options.ResolveRestBaseAddress();
        if (Uri.Compare(baseAddress, OndoEndpoints.ProductionRest, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0)
        {
            throw new InvalidOperationException("Sandbox endpoints are only available in the sandbox environment (OndoEnvironment.Sandbox).");
        }
    }
}

/// <summary>Fills in the authenticated account ID for wallet keys that omit it (cached per client).</summary>
internal sealed class AccountIdResolver(IAccountClient accounts)
{
    private string? _accountId;

    public async Task<WalletKey> ResolveAsync(WalletKey key, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(key.AccountId))
        {
            return key;
        }

        _accountId ??= (await accounts.GetAccountAsync(cancellationToken).ConfigureAwait(false)).AccountId;
        return key with { AccountId = _accountId };
    }
}
