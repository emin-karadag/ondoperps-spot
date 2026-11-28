using System.Text.Json.Serialization;

using OndoPerps.SpotApi.Internal.Serialization;

namespace OndoPerps.SpotApi.Models;

/// <summary>Withdrawal status (<c>pending</c>, <c>complete</c>, <c>failure</c>, <c>cancelled</c>, <c>unknown</c>). Unknown values are preserved.</summary>
[JsonConverter(typeof(OndoStringValueConverter<WithdrawalStatus>))]
public readonly record struct WithdrawalStatus(string Value) : IOndoStringValue<WithdrawalStatus>
{
#pragma warning disable CS1591
    public static WithdrawalStatus Pending { get; } = new("pending");
    public static WithdrawalStatus Complete { get; } = new("complete");
    public static WithdrawalStatus Failure { get; } = new("failure");
    public static WithdrawalStatus Cancelled { get; } = new("cancelled");
    public static WithdrawalStatus Unknown { get; } = new("unknown");
#pragma warning restore CS1591

    static WithdrawalStatus IOndoStringValue<WithdrawalStatus>.Create(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>Deposit status (<c>pending</c>, <c>confirmed</c>). Unknown values are preserved.</summary>
[JsonConverter(typeof(OndoStringValueConverter<DepositStatus>))]
public readonly record struct DepositStatus(string Value) : IOndoStringValue<DepositStatus>
{
#pragma warning disable CS1591
    public static DepositStatus Pending { get; } = new("pending");
    public static DepositStatus Confirmed { get; } = new("confirmed");
#pragma warning restore CS1591

    static DepositStatus IOndoStringValue<DepositStatus>.Create(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>A withdrawal request.</summary>
/// <remarks>Withdrawals are on-chain and cannot be recalled. The destination must already be in the address book.</remarks>
public sealed record WithdrawRequest
{
    /// <summary>Your unique withdrawal ID (used to query status and prevent duplicates).</summary>
    [JsonPropertyName("customer_withdrawal_id")]
    public string CustomerWithdrawalId { get; init; } = string.Empty;

    /// <summary>Coin symbol, for example <c>USDC</c>.</summary>
    [JsonPropertyName("symbol")]
    public string Symbol { get; init; } = string.Empty;

    /// <summary>Network.</summary>
    [JsonPropertyName("network")]
    public Network Network { get; init; } = Network.Ethereum;

    /// <summary>Amount.</summary>
    [JsonPropertyName("amount")]
    public decimal Amount { get; init; }

    /// <summary>Destination address.</summary>
    [JsonPropertyName("address")]
    public string Address { get; init; } = string.Empty;

    /// <summary>Source wallet (optional).</summary>
    [JsonPropertyName("from")]
    public WalletKey? From { get; init; }
}

/// <summary>Result of a withdrawal submission.</summary>
public sealed record WithdrawalResult
{
    /// <summary>Status.</summary>
    [JsonPropertyName("withdrawal_status")]
    public WithdrawalStatus Status { get; init; }

    /// <summary>Exchange withdrawal ID.</summary>
    [JsonPropertyName("withdrawal_id")]
    public string WithdrawalId { get; init; } = string.Empty;

    /// <summary>Your withdrawal ID.</summary>
    [JsonPropertyName("customer_withdrawal_id")]
    public string CustomerWithdrawalId { get; init; } = string.Empty;

    /// <summary>Transaction hash, once available.</summary>
    [JsonPropertyName("hash")]
    public string? Hash { get; init; }
}

internal sealed record WithdrawalStatusRequest
{
    [JsonPropertyName("withdrawal_id")]
    public string? WithdrawalId { get; init; }

    [JsonPropertyName("customer_withdrawal_id")]
    public string? CustomerWithdrawalId { get; init; }
}

/// <summary>Detailed status of a withdrawal.</summary>
public sealed record WithdrawalStatusDetails
{
    /// <summary>The original request.</summary>
    [JsonPropertyName("original_request")]
    public WithdrawalOriginalRequest? OriginalRequest { get; init; }

    /// <summary>Exchange withdrawal ID.</summary>
    [JsonPropertyName("withdrawal_id")]
    public string WithdrawalId { get; init; } = string.Empty;

    /// <summary>Transaction ID.</summary>
    [JsonPropertyName("txid")]
    public string? TransactionId { get; init; }

    /// <summary>Confirmations so far.</summary>
    [JsonPropertyName("confirmation_number")]
    public int ConfirmationNumber { get; init; }

    /// <summary>Status.</summary>
    [JsonPropertyName("withdrawal_status")]
    public WithdrawalStatus Status { get; init; }
}

/// <summary>The request a withdrawal was created from.</summary>
public sealed record WithdrawalOriginalRequest
{
#pragma warning disable CS1591
    [JsonPropertyName("account_id")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? AccountId { get; init; }

    [JsonPropertyName("customer_withdrawal_id")]
    public string? CustomerWithdrawalId { get; init; }

    [JsonPropertyName("symbol")]
    public string? Symbol { get; init; }

    [JsonPropertyName("amount")]
    public decimal? Amount { get; init; }

    [JsonPropertyName("address")]
    public string? Address { get; init; }

    [JsonPropertyName("network")]
    public Network? Network { get; init; }

    [JsonPropertyName("from")]
    public WalletKey? From { get; init; }
#pragma warning restore CS1591
}

/// <summary>A deposit.</summary>
public sealed record WalletDeposit
{
#pragma warning disable CS1591
    [JsonPropertyName("coin")]
    public string Coin { get; init; } = string.Empty;

    [JsonPropertyName("size")]
    public decimal Size { get; init; }

    [JsonPropertyName("status")]
    public DepositStatus Status { get; init; }

    [JsonPropertyName("txid")]
    public string? TransactionId { get; init; }

    [JsonPropertyName("fromAddress")]
    public string? FromAddress { get; init; }

    [JsonPropertyName("time")]
    public DateTimeOffset Time { get; init; }

    [JsonPropertyName("currentConfirmations")]
    public int? CurrentConfirmations { get; init; }

    [JsonPropertyName("requiredConfirmations")]
    public int? RequiredConfirmations { get; init; }

    [JsonPropertyName("accountId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? AccountId { get; init; }

    [JsonPropertyName("chainId")]
    public ChainId? ChainId { get; init; }

    [JsonPropertyName("usdValue")]
    public decimal? UsdValue { get; init; }

    [JsonPropertyName("logIndex")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? LogIndex { get; init; }
#pragma warning restore CS1591
}

/// <summary>A withdrawal.</summary>
public sealed record WalletWithdrawal
{
#pragma warning disable CS1591
    [JsonPropertyName("coin")]
    public string Coin { get; init; } = string.Empty;

    [JsonPropertyName("size")]
    public decimal Size { get; init; }

    [JsonPropertyName("status")]
    public WithdrawalStatus Status { get; init; }

    [JsonPropertyName("address")]
    public string? Address { get; init; }

    [JsonPropertyName("withdrawal_id")]
    public string? WithdrawalId { get; init; }

    [JsonPropertyName("txid")]
    public string? TransactionId { get; init; }

    [JsonPropertyName("customer_withdrawal_id")]
    public string? CustomerWithdrawalId { get; init; }

    [JsonPropertyName("time")]
    public DateTimeOffset Time { get; init; }

    [JsonPropertyName("accountId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? AccountId { get; init; }

    [JsonPropertyName("usdValue")]
    public decimal? UsdValue { get; init; }

    [JsonPropertyName("usdFee")]
    public decimal? UsdFee { get; init; }

    [JsonPropertyName("chainId")]
    public ChainId? ChainId { get; init; }

    [JsonPropertyName("from")]
    public WalletKey? From { get; init; }
#pragma warning restore CS1591
}

/// <summary>Withdrawal limits in USD.</summary>
public sealed record WithdrawalLimits
{
    /// <summary>Withdrawn so far in the current window.</summary>
    [JsonPropertyName("currentWithdrawalsUsd")]
    public decimal CurrentWithdrawalsUsd { get; init; }

    /// <summary>Limit for the window.</summary>
    [JsonPropertyName("withdrawalLimitUsd")]
    public decimal WithdrawalLimitUsd { get; init; }
}

internal sealed record ProvisionAddressRequest
{
    [JsonPropertyName("network")]
    public Network Network { get; init; }

    [JsonPropertyName("symbol")]
    public string Symbol { get; init; } = string.Empty;

    [JsonPropertyName("deposit_destination")]
    public WalletKey DepositDestination { get; init; } = new();
}

/// <summary>A provisioned deposit address.</summary>
public sealed record ProvisionedAddress
{
    /// <summary>Chain.</summary>
    [JsonPropertyName("chain")]
    public string? Chain { get; init; }

    /// <summary>Account ID.</summary>
    [JsonPropertyName("accountId")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? AccountId { get; init; }

    /// <summary>Coin symbol.</summary>
    [JsonPropertyName("symbol")]
    public string? Symbol { get; init; }

    /// <summary>The deposit address.</summary>
    [JsonPropertyName("address")]
    public string Address { get; init; } = string.Empty;
}

internal sealed record DepositAddressListRequest
{
    [JsonPropertyName("coins")]
    public IReadOnlyList<string> Coins { get; init => field = value ?? []; } = [];

    [JsonPropertyName("network")]
    public Network? Network { get; init; }

    [JsonPropertyName("depositDestination")]
    public WalletKey? DepositDestination { get; init; }
}

/// <summary>A deposit address.</summary>
public sealed record DepositAddress
{
    /// <summary>Coin.</summary>
    [JsonPropertyName("coin")]
    public string Coin { get; init; } = string.Empty;

    /// <summary>Network.</summary>
    [JsonPropertyName("network")]
    public Network Network { get; init; }

    /// <summary>Address.</summary>
    [JsonPropertyName("address")]
    public string Address { get; init; } = string.Empty;

    /// <summary>The wallet credited by deposits to this address.</summary>
    [JsonPropertyName("depositDestination")]
    public WalletKey? DepositDestination { get; init; }
}

internal sealed record UnixTimeRangeRequest
{
    [JsonPropertyName("start_time")]
    public long? StartTime { get; init; }

    [JsonPropertyName("end_time")]
    public long? EndTime { get; init; }
}

/// <summary>A withdrawal address book entry.</summary>
public sealed record AddressBookEntry
{
    /// <summary>Withdrawal address.</summary>
    [JsonPropertyName("withdrawalAddress")]
    public string WithdrawalAddress { get; init; } = string.Empty;

    /// <summary>Label.</summary>
    [JsonPropertyName("label")]
    public string? Label { get; init; }

    /// <summary>Last update time.</summary>
    [JsonPropertyName("lastUpdated")]
    public DateTimeOffset? LastUpdated { get; init; }
}

internal sealed record AddressBookResponse
{
    [JsonPropertyName("addressBook")]
    public IReadOnlyList<AddressBookEntry>? AddressBook { get; init; }
}

internal sealed record EditAddressRequest
{
    [JsonPropertyName("withdrawalAddress")]
    public string WithdrawalAddress { get; init; } = string.Empty;

    [JsonPropertyName("addressLabel")]
    public string? AddressLabel { get; init; }
}

internal sealed record DeleteAddressRequest
{
    [JsonPropertyName("withdrawalAddress")]
    public string WithdrawalAddress { get; init; } = string.Empty;
}

internal sealed record SandboxDepositRequest
{
    [JsonPropertyName("amount")]
    public decimal Amount { get; init; }

    [JsonPropertyName("symbol")]
    public string Symbol { get; init; } = string.Empty;

    [JsonPropertyName("deposit_destination")]
    public WalletKey DepositDestination { get; init; } = new();

    [JsonPropertyName("chain_id")]
    public ChainId ChainId { get; init; }
}

/// <summary>Result of a sandbox deposit.</summary>
public sealed record SandboxDepositResult
{
    /// <summary>Deposit address.</summary>
    [JsonPropertyName("deposit_address")]
    public string? DepositAddress { get; init; }

    /// <summary>Transaction hash.</summary>
    [JsonPropertyName("txn_hash")]
    public string? TransactionHash { get; init; }
}

internal sealed record SandboxWithdrawalRequest
{
    [JsonPropertyName("customer_withdrawal_id")]
    public string CustomerWithdrawalId { get; init; } = string.Empty;

    [JsonPropertyName("symbol")]
    public string Symbol { get; init; } = string.Empty;

    [JsonPropertyName("amount")]
    public decimal Amount { get; init; }

    [JsonPropertyName("from")]
    public WalletKey From { get; init; } = new();
}
