namespace OndoPerps.SpotApi;

/// <summary>
/// Known <c>error_code</c> values returned by the Ondo Perps API for Spot and shared account endpoints.
/// The list is not exhaustive; always handle unknown codes.
/// </summary>
public static class OndoErrorCodes
{
#pragma warning disable CS1591 // Names are self-describing API codes.
    // Authentication (401)
    public const string ApiKeyNotFound = "api_key_not_found";
    public const string AuthExpired = "auth_expired";
    public const string AuthInvalid = "auth_invalid";
    public const string AuthMissing = "auth_missing";
    public const string FailedToDecodeHexSignature = "failed_to_decode_hex_signature";
    public const string FailedToParseTimestamp = "failed_to_parse_timestamp";
    public const string SignatureMismatch = "signature_mismatch";
    public const string TimestampTooFar = "timestamp_too_far";

    // Authorization (403)
    public const string AccountClosed = "account_closed";
    public const string AccountNotAllowed = "account_not_allowed";
    public const string Forbidden = "forbidden";
    public const string IpNotPermitted = "ip_not_permitted";
    public const string KeyDoesntHaveScope = "key_doesnt_have_scope";

    // Generic
    public const string BadQueryParam = "bad_query_param";
    public const string NotFound = "not_found";
    public const string TooManyRequests = "too_many_requests";
    public const string ServerIsBusy = "server_is_busy";
    public const string ServiceUnavailable = "service_unavailable";
    public const string Unknown = "unknown";

    // Markets and access
    public const string InvalidMarket = "invalid_market";
    public const string TradingDisabled = "trading_disabled";
    public const string FeatureDisabled = "feature_disabled";
    public const string MarketPostOnly = "market_post_only";
    public const string MarketHalted = "market_halted";

    // Order validation
    public const string InsufficientFunds = "insufficient_funds";
    public const string OrderInvalidPrice = "order_invalid_price";
    public const string OrderInvalidSize = "order_invalid_size";
    public const string OrderPriceOutsideSafeBounds = "order_price_outside_safe_bounds";
    public const string MarkPriceNotAvailable = "mark_price_not_available";
    public const string DeprecatedField = "deprecated_field";
    public const string InvalidMarketOrderFields = "invalid_market_order_fields";
    public const string PostOnlyHasMatch = "post_only_has_match";
    public const string ClientOrderIdCollision = "clientOrderID_collision";
    public const string ClientOrderIdCharsInvalid = "clientOrderID_chars_invalid";
    public const string ClientOrderIdLengthInvalid = "clientOrderID_length_invalid";
    public const string InsufficientLiquidity = "insufficient_liquidity";
    public const string MarketOrdersDisabled = "market_orders_disabled";
    public const string MustUseDelayedPath = "must_use_delayed_path";
    public const string Redirect = "redirect";

    // Order state
    public const string OrderNotFound = "order_not_found";
    public const string OrderAlreadyCanceled = "order_already_canceled";
    public const string OrderAlreadyFullyFilled = "order_already_fully_filled";
    public const string TooManyOpenOrders = "too_many_open_orders";
    public const string InvalidCursor = "invalid_cursor";

    // Amend
    public const string AmendVersionMismatch = "amend_version_mismatch";
    public const string AmendNoChange = "amend_no_change";
    public const string AmendInvalidSize = "amend_invalid_size";
    public const string AmendVersionRequired = "amend_version_required";
    public const string AmendFieldNotSupported = "amend_field_not_supported";
    public const string OrderNotAmendable = "order_not_amendable";

    // Wallet
    public const string BadWithdrawalAddress = "bad_withdrawal_address";
    public const string InternalWithdrawalAddress = "internal_withdrawal_address";
    public const string InvalidNetwork = "invalid_network";
    public const string InvalidSymbol = "invalid_symbol";
    public const string InvalidWithdrawalNetwork = "invalid_withdrawal_network";
    public const string TransferAmountPrecisionOverflow = "transfer_amount_precision_overflow";
    public const string WithdrawalAddressNotFound = "withdrawal_address_not_found";
    public const string WithdrawalAmountTooSmall = "withdrawal_amount_too_small";
    public const string WithdrawalDuplicateCustomerWithdrawalId = "withdrawal_duplicate_customer_withdrawal_id";
    public const string WithdrawalErrorInsufficientBalance = "withdrawal_error_insufficient_balance";
    public const string WithdrawalFailed = "withdrawal_failed";
    public const string WithdrawalInvalidAmount = "withdrawal_invalid_amount";
    public const string WithdrawalLimitExceeded = "withdrawal_limit_exceeded";
    public const string WithdrawalMissingCustomerWithdrawalId = "withdrawal_missing_customer_withdrawal_id";
    public const string WithdrawalSystemError = "withdrawal_system_error";
    public const string WithdrawalTryLater = "withdrawal_try_later";
    public const string DepositNotFound = "deposit_not_found";
    public const string WithdrawalNotFound = "withdrawal_not_found";
    public const string TooFewItems = "too_few_items";

    // Auth flow and API keys
    public const string AccountNotFound = "account_not_found";
    public const string ChallengeNotFound = "challenge_not_found";
    public const string AccountCannotBeVerified = "account_cannot_be_verified";
    public const string InviteCodeAlreadyUsed = "invite_code_already_used";
    public const string InviteCodeInvalid = "invite_code_invalid";
    public const string BadLabel = "bad_label";
    public const string EmptyLabel = "empty_label";
    public const string TooManyIps = "too_many_ips";
#pragma warning restore CS1591
}
