using System.Text.Json;
using System.Text.Json.Serialization;

using OndoPerps.SpotApi.Internal.Serialization;

namespace OndoPerps.SpotApi.Models;

/// <summary>Spot market configuration and token metadata from <c>GET /v1/markets</c>.</summary>
public sealed record SpotMarkets
{
    /// <summary>Spot trading pairs.</summary>
    public IReadOnlyList<SpotTradingPair> TradingPairs { get; init => field = value ?? []; } = [];

    /// <summary>Token configuration (decimals, networks, share-ledger information).</summary>
    public IReadOnlyList<TokenConfig> Tokens { get; init => field = value ?? []; } = [];

    /// <summary>Finds a trading pair by market identifier (ordinal, case-sensitive), or returns <see langword="null"/>.</summary>
    public SpotTradingPair? Find(string market) => TradingPairs.FirstOrDefault(p => string.Equals(p.Market, market, StringComparison.Ordinal));

    /// <summary>Finds token configuration by ID (for example <c>USDC</c> or <c>SPY</c>), ignoring case.</summary>
    public TokenConfig? FindToken(string id) => Tokens.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
}

/// <summary>A Spot trading pair and its trading rules.</summary>
public sealed record SpotTradingPair
{
    /// <summary>Exact market identifier, for example <c>SPY-USDC</c>. Preserve its spelling.</summary>
    [JsonPropertyName("market")]
    public string Market { get; init; } = string.Empty;

    /// <summary>Base and quote assets.</summary>
    [JsonPropertyName("pair")]
    public SpotPairAssets Pair { get; init; } = new();

    /// <summary>Display name.</summary>
    [JsonPropertyName("longName")]
    public string? LongName { get; init; }

    /// <summary>Order sizes must be positive multiples of this value.</summary>
    [JsonPropertyName("baseIncrement")]
    public decimal BaseIncrement { get; init; }

    /// <summary>Limit prices must be positive multiples of this value.</summary>
    [JsonPropertyName("quoteIncrement")]
    public decimal QuoteIncrement { get; init; }

    /// <summary>Maker fee as a decimal fraction (<c>0.0001</c> = 1 basis point).</summary>
    [JsonPropertyName("makerFee")]
    public decimal MakerFee { get; init; }

    /// <summary>Taker fee as a decimal fraction.</summary>
    [JsonPropertyName("takerFee")]
    public decimal TakerFee { get; init; }

    /// <summary>Whether the market is disabled.</summary>
    [JsonPropertyName("disabled")]
    public bool Disabled { get; init; }

    /// <summary>Categories.</summary>
    [JsonPropertyName("tags")]
    public IReadOnlyList<string> Tags { get; init => field = value ?? []; } = [];

    /// <summary>Trading state when reported (for example <c>TRADING</c>, <c>TRADING_POST_ONLY</c>, <c>HALTED</c>).</summary>
    [JsonPropertyName("tradingState")]
    public string? TradingState { get; init; }

    /// <summary>Rounds <paramref name="size"/> down to a multiple of <see cref="BaseIncrement"/>.</summary>
    public decimal AlignSize(decimal size) => AlignDown(size, BaseIncrement);

    /// <summary>Rounds <paramref name="price"/> to a multiple of <see cref="QuoteIncrement"/> (down for buys, up for sells keeps you passive).</summary>
    public decimal AlignPrice(decimal price, MidpointRounding rounding = MidpointRounding.ToZero) =>
        QuoteIncrement <= 0 ? price : Math.Round(price / QuoteIncrement, 0, rounding) * QuoteIncrement;

    /// <summary>Whether <paramref name="size"/> is a positive multiple of <see cref="BaseIncrement"/>.</summary>
    public bool IsValidSize(decimal size) => size > 0 && IsMultiple(size, BaseIncrement);

    /// <summary>Whether <paramref name="price"/> is positive, below 10,000,000 and a multiple of <see cref="QuoteIncrement"/>.</summary>
    public bool IsValidPrice(decimal price) => price > 0 && price < 10_000_000m && IsMultiple(price, QuoteIncrement);

    private static decimal AlignDown(decimal value, decimal increment) =>
        increment <= 0 ? value : decimal.Floor(value / increment) * increment;

    private static bool IsMultiple(decimal value, decimal increment) => increment <= 0 || value % increment == 0;
}

/// <summary>Base and quote assets of a pair.</summary>
public sealed record SpotPairAssets
{
    /// <summary>Base asset (bought or sold).</summary>
    [JsonPropertyName("base")]
    public string Base { get; init; } = string.Empty;

    /// <summary>Quote asset (pricing asset, usually USDC).</summary>
    [JsonPropertyName("quote")]
    public string Quote { get; init; } = string.Empty;
}

/// <summary>Token configuration.</summary>
public sealed record TokenConfig
{
    /// <summary>Token ID, for example <c>USDC</c> or <c>SPY</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    /// <summary>Name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>Ledger decimals; transfer amounts must fit within them.</summary>
    [JsonPropertyName("decimals")]
    public int? Decimals { get; init; }

    /// <summary>Networks keyed by network name.</summary>
    [JsonPropertyName("networks")]
    [JsonConverter(typeof(TokenNetworksConverter))]
    public IReadOnlyDictionary<string, TokenNetwork> Networks { get; init; } = new Dictionary<string, TokenNetwork>();

    /// <summary>UCID.</summary>
    [JsonPropertyName("ucid")]
    public long? Ucid { get; init; }

    /// <summary>CoinGecko ID.</summary>
    [JsonPropertyName("coinGeckoId")]
    public string? CoinGeckoId { get; init; }

    /// <summary>CoinGecko currency.</summary>
    [JsonPropertyName("coinGeckoCurrency")]
    public string? CoinGeckoCurrency { get; init; }

    /// <summary>Bridge information URL.</summary>
    [JsonPropertyName("bridgeInfoUrl")]
    public string? BridgeInfoUrl { get; init; }

    /// <summary>Description.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary>Ledger unit; <c>shares</c> means sizes and balances use share-equivalent units.</summary>
    [JsonPropertyName("ledgerUnit")]
    public string? LedgerUnit { get; init; }

    /// <summary>External wrapper token, for example <c>SPYon</c>.</summary>
    [JsonPropertyName("custodiedAs")]
    public string? CustodiedAs { get; init; }

    /// <summary>Multiplier applied only at deposit and withdrawal. Never re-scale history with it.</summary>
    [JsonPropertyName("sharesMultiplier")]
    public decimal? SharesMultiplier { get; init; }

    /// <summary>Whether the token can be Perps collateral.</summary>
    [JsonPropertyName("collateralEligible")]
    public bool? CollateralEligible { get; init; }
}

/// <summary>A token's contract on one network.</summary>
public sealed record TokenNetwork
{
    /// <summary>Network name (the dictionary key, repeated for convenience).</summary>
    [JsonPropertyName("network")]
    public string? Network { get; init; }

    /// <summary>Contract address.</summary>
    [JsonPropertyName("contractAddress")]
    public string? ContractAddress { get; init; }

    /// <summary>Contract decimals.</summary>
    [JsonPropertyName("contractDecimals")]
    public int? ContractDecimals { get; init; }
}

/// <summary>Accepts token networks either as a map keyed by network name or as an array of objects.</summary>
internal sealed class TokenNetworksConverter : JsonConverter<IReadOnlyDictionary<string, TokenNetwork>>
{
    public override IReadOnlyDictionary<string, TokenNetwork> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var result = new Dictionary<string, TokenNetwork>(StringComparer.OrdinalIgnoreCase);
        var info = OndoJsonContext.Default.TokenNetwork;
        switch (reader.TokenType)
        {
            case JsonTokenType.Null:
                return result;
            case JsonTokenType.StartObject:
                while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
                {
                    var name = reader.GetString() ?? string.Empty;
                    reader.Read();
                    if (reader.TokenType != JsonTokenType.StartObject)
                    {
                        reader.Skip();
                        continue;
                    }

                    var network = JsonSerializer.Deserialize(ref reader, info) ?? new TokenNetwork();
                    result[name] = network with { Network = network.Network ?? name };
                }

                return result;
            case JsonTokenType.StartArray:
                var index = 0;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    if (reader.TokenType != JsonTokenType.StartObject)
                    {
                        reader.Skip();
                        index++;
                        continue;
                    }

                    var network = JsonSerializer.Deserialize(ref reader, info) ?? new TokenNetwork();
                    result[network.Network ?? index.ToString(System.Globalization.CultureInfo.InvariantCulture)] = network;
                    index++;
                }

                return result;
            default:
                reader.Skip();
                return result;
        }
    }

    public override void Write(Utf8JsonWriter writer, IReadOnlyDictionary<string, TokenNetwork> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (name, network) in value)
        {
            writer.WritePropertyName(name);
            JsonSerializer.Serialize(writer, network, OndoJsonContext.Default.TokenNetwork);
        }

        writer.WriteEndObject();
    }
}

/// <summary>Wire shape of <c>GET /v1/markets</c>. The Perps section is intentionally not mapped.</summary>
internal sealed record MarketsResponse
{
    [JsonPropertyName("spot")]
    public SpotSection? Spot { get; init; }

    [JsonPropertyName("tokenConfig")]
    public IReadOnlyList<TokenConfig>? TokenConfig { get; init; }

    internal sealed record SpotSection
    {
        [JsonPropertyName("tradingPairs")]
        public IReadOnlyList<SpotTradingPair>? TradingPairs { get; init; }
    }
}
