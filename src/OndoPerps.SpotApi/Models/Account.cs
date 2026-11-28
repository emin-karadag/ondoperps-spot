using System.Text.Json.Serialization;

namespace OndoPerps.SpotApi.Models;

/// <summary>Public API and system status.</summary>
public sealed record ApiStatus
{
    /// <summary>Market status reported by the API.</summary>
    [JsonPropertyName("marketStatus")]
    public string? MarketStatus { get; init; }
}

internal sealed record HelloResponse
{
    [JsonPropertyName("hello")]
    public string? Hello { get; init; }
}

/// <summary>Account information for the authenticated user.</summary>
public sealed record AccountInfo
{
    /// <summary>Account ID (a numeric-looking string; keep it as a string).</summary>
    [JsonPropertyName("accountID")]
    public string AccountId { get; init; } = string.Empty;

    /// <summary>Login identifier (for example the wallet address).</summary>
    [JsonPropertyName("identifier")]
    public string? Identifier { get; init; }

    /// <summary>Authentication type (<c>web3</c>, <c>web2:email_pass</c>, <c>web2:google</c>, <c>unknown</c>).</summary>
    [JsonPropertyName("authType")]
    public string? AuthType { get; init; }

    /// <summary>Account state (<c>open</c>, <c>disabled</c>, <c>offboarding</c>, <c>closed</c>).</summary>
    [JsonPropertyName("accountState")]
    public string? AccountState { get; init; }

    /// <summary>USD withdrawal fee.</summary>
    [JsonPropertyName("withdrawalFeeUSD")]
    public decimal? WithdrawalFeeUsd { get; init; }

    /// <summary>Disabled features for this account.</summary>
    [JsonPropertyName("disabledFunctionality")]
    public DisabledFunctionality? DisabledFunctionality { get; init; }

    /// <summary>Accepted terms version.</summary>
    [JsonPropertyName("termsVersion")]
    public int? TermsVersion { get; init; }

    /// <summary>When the terms were accepted (Unix seconds).</summary>
    [JsonPropertyName("termsUnixSecs")]
    public long? TermsUnixSeconds { get; init; }

    /// <summary>Accepted privacy policy version.</summary>
    [JsonPropertyName("privacyVersion")]
    public int? PrivacyVersion { get; init; }

    /// <summary>When the privacy policy was accepted (Unix seconds).</summary>
    [JsonPropertyName("privacyUnixSecs")]
    public long? PrivacyUnixSeconds { get; init; }

    /// <summary>Marketing consent value.</summary>
    [JsonPropertyName("marketingConsent")]
    public string? MarketingConsent { get; init; }

    /// <summary>Maximum number of subaccounts.</summary>
    [JsonPropertyName("subaccountsLimit")]
    public int? SubaccountsLimit { get; init; }

    /// <summary>Cooldown period in seconds.</summary>
    [JsonPropertyName("cooldownPeriodSecs")]
    public long? CooldownPeriodSeconds { get; init; }

    /// <summary>Points program state (0 disabled, 1 coming soon, 2 live).</summary>
    [JsonPropertyName("pointsState")]
    public int? PointsState { get; init; }
}

/// <summary>Features disabled for an account.</summary>
public sealed record DisabledFunctionality
{
#pragma warning disable CS1591 // Flag names mirror the API.
    [JsonPropertyName("disableTransfers")]
    public bool DisableTransfers { get; init; }

    [JsonPropertyName("disableWallet")]
    public bool DisableWallet { get; init; }

    [JsonPropertyName("disableBalance")]
    public bool DisableBalance { get; init; }

    [JsonPropertyName("disableAPIKeys")]
    public bool DisableApiKeys { get; init; }

    [JsonPropertyName("disableSubaccounts")]
    public bool DisableSubaccounts { get; init; }

    [JsonPropertyName("disableWalletLogins")]
    public bool DisableWalletLogins { get; init; }
#pragma warning restore CS1591
}

/// <summary>Open order counts.</summary>
public sealed record OpenOrderCounts
{
    /// <summary>Spot open orders.</summary>
    [JsonPropertyName("spot")]
    public OpenOrderCount? Spot { get; init; }
}

/// <summary>An open order count.</summary>
public sealed record OpenOrderCount
{
    /// <summary>Number of open orders.</summary>
    [JsonPropertyName("open")]
    public int Open { get; init; }
}
