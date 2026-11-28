using System.Text.Json.Serialization;

using OndoPerps.SpotApi.Models;
using OndoPerps.SpotApi.WebSockets;

namespace OndoPerps.SpotApi.Internal.Serialization;

/// <summary>Source-generated (AOT and trim safe) serialization metadata for every wire type.</summary>
[JsonSourceGenerationOptions(
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Converters =
    [
        typeof(DecimalStringConverter),
        typeof(NullableDecimalStringConverter),
        typeof(FlexibleDateTimeOffsetConverter),
        typeof(NullableFlexibleDateTimeOffsetConverter),
    ])]
// System / account
[JsonSerializable(typeof(ApiStatus))]
[JsonSerializable(typeof(HelloResponse))]
[JsonSerializable(typeof(AccountInfo))]
[JsonSerializable(typeof(OpenOrderCounts))]
// Auth / API keys
[JsonSerializable(typeof(SiweChallenge))]
[JsonSerializable(typeof(AuthToken))]
[JsonSerializable(typeof(LoginChallengeRequest))]
[JsonSerializable(typeof(CompleteChallengeRequest))]
[JsonSerializable(typeof(AddressBookChallengeRequest))]
[JsonSerializable(typeof(AddressBookCompleteRequest))]
[JsonSerializable(typeof(AgreementRequest))]
[JsonSerializable(typeof(List<ApiKeyInfo>))]
[JsonSerializable(typeof(ApiKeyCreated))]
[JsonSerializable(typeof(CreateApiKeyRequest))]
[JsonSerializable(typeof(IpAddressRequest))]
// Markets
[JsonSerializable(typeof(MarketsResponse))]
[JsonSerializable(typeof(TokenNetwork))]
// Spot market data
[JsonSerializable(typeof(List<SpotTicker>))]
[JsonSerializable(typeof(SpotOrderBook))]
[JsonSerializable(typeof(List<SpotOrderBook>))]
[JsonSerializable(typeof(List<SpotTrade>))]
[JsonSerializable(typeof(List<SpotCandle>))]
[JsonSerializable(typeof(SpotPriceHistory))]
[JsonSerializable(typeof(SpotSymbolInfo))]
// Spot balances and transfers
[JsonSerializable(typeof(List<SpotBalance>))]
[JsonSerializable(typeof(SpotTransferRequest))]
[JsonSerializable(typeof(SpotTransfer))]
[JsonSerializable(typeof(List<SpotTransfer>))]
// Spot trading
[JsonSerializable(typeof(PlaceSpotOrderRequest))]
[JsonSerializable(typeof(SpotBatchPlaceRequest))]
[JsonSerializable(typeof(AmendSpotOrderRequest))]
[JsonSerializable(typeof(SpotOrder))]
[JsonSerializable(typeof(List<SpotOrder>))]
[JsonSerializable(typeof(SpotBatchPlaceResult))]
[JsonSerializable(typeof(SpotBatchCancelResult))]
[JsonSerializable(typeof(List<SpotFill>))]
[JsonSerializable(typeof(SpotOrderAmendExtras))]
// Wallet / sandbox
[JsonSerializable(typeof(WithdrawRequest))]
[JsonSerializable(typeof(WithdrawalResult))]
[JsonSerializable(typeof(WithdrawalStatusRequest))]
[JsonSerializable(typeof(WithdrawalStatusDetails))]
[JsonSerializable(typeof(List<WalletDeposit>))]
[JsonSerializable(typeof(WalletDeposit))]
[JsonSerializable(typeof(List<WalletWithdrawal>))]
[JsonSerializable(typeof(WalletWithdrawal))]
[JsonSerializable(typeof(WithdrawalLimits))]
[JsonSerializable(typeof(ProvisionAddressRequest))]
[JsonSerializable(typeof(ProvisionedAddress))]
[JsonSerializable(typeof(DepositAddressListRequest))]
[JsonSerializable(typeof(List<DepositAddress>))]
[JsonSerializable(typeof(UnixTimeRangeRequest))]
[JsonSerializable(typeof(AddressBookResponse))]
[JsonSerializable(typeof(EditAddressRequest))]
[JsonSerializable(typeof(DeleteAddressRequest))]
[JsonSerializable(typeof(SandboxDepositRequest))]
[JsonSerializable(typeof(SandboxDepositResult))]
[JsonSerializable(typeof(SandboxWithdrawalRequest))]
// WebSocket
[JsonSerializable(typeof(SocketKline))]
[JsonSerializable(typeof(SocketPingRequest))]
[JsonSerializable(typeof(SocketLoginRequest))]
[JsonSerializable(typeof(SocketSubscribeRequest))]
internal sealed partial class OndoJsonContext : JsonSerializerContext;

/// <summary>Wire shape of a batch placement.</summary>
internal sealed record SpotBatchPlaceRequest
{
    [JsonPropertyName("orders")]
    public IReadOnlyList<PlaceSpotOrderRequest> Orders { get; init; } = [];
}

/// <summary>Extra fields of an <c>orderAmendsSpot</c> update.</summary>
internal sealed record SpotOrderAmendExtras
{
    [JsonPropertyName("previousSize")]
    public decimal? PreviousSize { get; init; }

    [JsonPropertyName("previousPrice")]
    public decimal? PreviousPrice { get; init; }
}
