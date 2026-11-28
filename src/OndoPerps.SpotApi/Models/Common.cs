using System.Text.Json.Serialization;

using OndoPerps.SpotApi.Internal.Serialization;

namespace OndoPerps.SpotApi.Models;

/// <summary>Order side.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OrderSide>))]
public enum OrderSide
{
    /// <summary>Buy the base asset with the quote asset.</summary>
    [JsonStringEnumMemberName("buy")]
    Buy,

    /// <summary>Sell the base asset for the quote asset.</summary>
    [JsonStringEnumMemberName("sell")]
    Sell,
}

/// <summary>Spot order type.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OrderType>))]
public enum OrderType
{
    /// <summary>Limit order.</summary>
    [JsonStringEnumMemberName("limit")]
    Limit,

    /// <summary>Market order (base size only).</summary>
    [JsonStringEnumMemberName("market")]
    Market,
}

/// <summary>Time in force for limit orders.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TimeInForce>))]
public enum TimeInForce
{
    /// <summary>Good till canceled (default).</summary>
    [JsonStringEnumMemberName("GTC")]
    GoodTillCanceled,

    /// <summary>Immediate or cancel.</summary>
    [JsonStringEnumMemberName("IOC")]
    ImmediateOrCancel,
}

/// <summary>A wallet identifier: <c>spot</c>, <c>main</c> or <c>margin</c>. Unknown values are preserved.</summary>
/// <remarks><c>margin</c> is only a wallet identifier for transfers and withdrawals; this package does not offer margin trading.</remarks>
[JsonConverter(typeof(OndoStringValueConverter<WalletType>))]
public readonly record struct WalletType(string Value) : IOndoStringValue<WalletType>
{
    /// <summary>The Spot wallet that funds Spot orders.</summary>
    public static WalletType Spot { get; } = new("spot");

    /// <summary>The main wallet.</summary>
    public static WalletType Main { get; } = new("main");

    /// <summary>The margin (Perps collateral) wallet.</summary>
    public static WalletType Margin { get; } = new("margin");

    static WalletType IOndoStringValue<WalletType>.Create(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>A blockchain network name used for deposits and withdrawals (for example <c>ethereum</c>). Unknown values are preserved.</summary>
[JsonConverter(typeof(OndoStringValueConverter<Network>))]
public readonly record struct Network(string Value) : IOndoStringValue<Network>
{
    /// <summary>Ethereum mainnet.</summary>
    public static Network Ethereum { get; } = new("ethereum");

    /// <summary>Arbitrum.</summary>
    public static Network Arbitrum { get; } = new("arbitrum");

    /// <summary>Avalanche.</summary>
    public static Network Avalanche { get; } = new("avalanche");

    /// <summary>Solana.</summary>
    public static Network Solana { get; } = new("solana");

    static Network IOndoStringValue<Network>.Create(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>A chain identifier as reported on deposits and withdrawals (for example <c>eth-mainnet</c> or <c>1</c>). Unknown values are preserved.</summary>
[JsonConverter(typeof(OndoStringValueConverter<ChainId>))]
public readonly record struct ChainId(string Value) : IOndoStringValue<ChainId>
{
    /// <summary>Ethereum mainnet.</summary>
    public static ChainId EthereumMainnet { get; } = new("eth-mainnet");

    /// <summary>Ethereum Sepolia testnet.</summary>
    public static ChainId EthereumSepolia { get; } = new("eth-sepolia");

    static ChainId IOndoStringValue<ChainId>.Create(string value) => new(value);

    /// <inheritdoc />
    public override string ToString() => Value ?? string.Empty;
}

/// <summary>Identifies a wallet of an account. When <see cref="AccountId"/> is omitted the authenticated account is used.</summary>
public sealed record WalletKey
{
    /// <summary>Creates a wallet key for the authenticated account.</summary>
    public WalletKey()
    {
    }

    /// <summary>Creates a wallet key.</summary>
    public WalletKey(WalletType wallet, string? accountId = null)
    {
        Wallet = wallet;
        AccountId = accountId;
    }

    /// <summary>The account ID. Optional for requests (defaults to the authenticated account).</summary>
    [JsonPropertyName("id")]
    public string? AccountId { get; init; }

    /// <summary>The wallet.</summary>
    [JsonPropertyName("wallet")]
    public WalletType Wallet { get; init; }
}

/// <summary>A single order-book level.</summary>
/// <param name="Price">Price in quote units.</param>
/// <param name="Size">Absolute size in base units (snapshots are not deltas).</param>
[JsonConverter(typeof(BookLevelConverter))]
public readonly record struct BookLevel(decimal Price, decimal Size);
