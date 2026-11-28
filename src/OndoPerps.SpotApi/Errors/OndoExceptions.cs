using System.Net;

namespace OndoPerps.SpotApi;

/// <summary>Base type for all exceptions thrown by OndoPerps.SpotApi.</summary>
public class OndoException : Exception
{
    /// <summary>Creates an exception.</summary>
    public OndoException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public OndoException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    public OndoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Thrown before a request is sent when the configured credentials cannot be used for the endpoint:
/// no credentials for a private endpoint, or API key credentials for an endpoint that requires a JWT
/// (API keys cannot create or manage other API keys).
/// </summary>
public class OndoCredentialModeException : OndoException
{
    /// <summary>Creates an exception.</summary>
    public OndoCredentialModeException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public OndoCredentialModeException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    public OndoCredentialModeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// The Ondo Perps API rejected a request (<c>success: false</c> or a non-success HTTP status).
/// Inspect <see cref="ErrorCode"/> (for example <c>insufficient_funds</c>); see <see cref="OndoErrorCodes"/>.
/// </summary>
public class OndoApiException : OndoException
{
    /// <summary>Creates an exception.</summary>
    public OndoApiException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public OndoApiException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    public OndoApiException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates an exception describing an API error response.</summary>
    public OndoApiException(string message, HttpStatusCode? statusCode, string? errorCode, string? errorMessage, string? requestMethod, string? requestPath, string? responseBody)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        RequestMethod = requestMethod;
        RequestPath = requestPath;
        ResponseBody = responseBody;
    }

    /// <summary>The HTTP status code, when the error came from an HTTP response.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>The machine-readable <c>error_code</c> (for example <c>signature_mismatch</c>), if the server sent one.</summary>
    public string? ErrorCode { get; }

    /// <summary>The human-readable <c>error</c> text sent by the server, if any.</summary>
    public string? ErrorMessage { get; }

    /// <summary>The HTTP method of the failed request.</summary>
    public string? RequestMethod { get; }

    /// <summary>The path and query of the failed request (never contains credentials).</summary>
    public string? RequestPath { get; }

    /// <summary>The (possibly truncated) raw response body.</summary>
    public string? ResponseBody { get; }
}

/// <summary>
/// Authentication or authorization failed (HTTP 401/403), for example <c>signature_mismatch</c>,
/// <c>timestamp_too_far</c>, <c>key_doesnt_have_scope</c> or <c>ip_not_permitted</c>.
/// </summary>
public class OndoAuthenticationException : OndoApiException
{
    /// <summary>Creates an exception.</summary>
    public OndoAuthenticationException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public OndoAuthenticationException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    public OndoAuthenticationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates an exception describing an API error response.</summary>
    public OndoAuthenticationException(string message, HttpStatusCode? statusCode, string? errorCode, string? errorMessage, string? requestMethod, string? requestPath, string? responseBody)
        : base(message, statusCode, errorCode, errorMessage, requestMethod, requestPath, responseBody)
    {
    }
}

/// <summary>
/// The request was rate limited, either by the server (HTTP 429, <c>too_many_requests</c>)
/// or by the client-side limiter when its queue is full.
/// </summary>
public class OndoRateLimitException : OndoApiException
{
    /// <summary>Creates an exception.</summary>
    public OndoRateLimitException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public OndoRateLimitException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    public OndoRateLimitException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates an exception describing a rate-limited response.</summary>
    public OndoRateLimitException(string message, HttpStatusCode? statusCode, string? errorCode, string? errorMessage, string? requestMethod, string? requestPath, string? responseBody, TimeSpan? retryAfter, bool isClientSide)
        : base(message, statusCode, errorCode, errorMessage, requestMethod, requestPath, responseBody)
    {
        RetryAfter = retryAfter;
        IsClientSide = isClientSide;
    }

    /// <summary>The server's <c>Retry-After</c> hint, if any.</summary>
    public TimeSpan? RetryAfter { get; }

    /// <summary><see langword="true"/> when the client-side limiter rejected the request before it was sent.</summary>
    public bool IsClientSide { get; }
}

/// <summary>
/// An amend was rejected because the supplied <c>version</c> is stale (HTTP 409, <c>amend_version_mismatch</c>).
/// Nothing changed; re-read the order and amend again with its current version.
/// </summary>
public class OndoAmendVersionMismatchException : OndoApiException
{
    /// <summary>Creates an exception.</summary>
    public OndoAmendVersionMismatchException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public OndoAmendVersionMismatchException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    public OndoAmendVersionMismatchException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates an exception describing an API error response.</summary>
    public OndoAmendVersionMismatchException(string message, HttpStatusCode? statusCode, string? errorCode, string? errorMessage, string? requestMethod, string? requestPath, string? responseBody)
        : base(message, statusCode, errorCode, errorMessage, requestMethod, requestPath, responseBody)
    {
    }
}

/// <summary>
/// The response could not be interpreted, for example a non-JSON gateway error page or an unexpected payload.
/// For writes, the outcome is unknown: reconcile (look the order up by client order ID) before retrying.
/// </summary>
public class OndoTransportException : OndoApiException
{
    /// <summary>Creates an exception.</summary>
    public OndoTransportException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public OndoTransportException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    public OndoTransportException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates an exception describing an unreadable response.</summary>
    public OndoTransportException(string message, HttpStatusCode? statusCode, string? requestMethod, string? requestPath, string? responseBody)
        : base(message, statusCode, null, null, requestMethod, requestPath, responseBody)
    {
    }
}

/// <summary>
/// A single attempt exceeded <see cref="OndoSpotClientOptions.RequestTimeout"/>. Idempotent <c>GET</c> requests are retried first.
/// For writes the outcome is unknown: reconcile (for example, look the order up by client order ID) before retrying.
/// </summary>
public class OndoRequestTimeoutException : OndoTransportException
{
    /// <summary>Creates an exception.</summary>
    public OndoRequestTimeoutException()
    {
    }

    /// <summary>Creates an exception with a message.</summary>
    public OndoRequestTimeoutException(string message)
        : base(message)
    {
    }

    /// <summary>Creates an exception with a message and an inner exception.</summary>
    public OndoRequestTimeoutException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates an exception for a timed-out attempt.</summary>
    public OndoRequestTimeoutException(string message, TimeSpan timeout, string? requestMethod, string? requestPath, Exception innerException)
        : base(message, innerException)
    {
        Timeout = timeout;
        TimedOutMethod = requestMethod;
        TimedOutPath = requestPath;
    }

    /// <summary>The per-attempt timeout that elapsed.</summary>
    public TimeSpan Timeout { get; }

    /// <summary>The HTTP method of the timed-out request.</summary>
    public string? TimedOutMethod { get; }

    /// <summary>The path and query of the timed-out request.</summary>
    public string? TimedOutPath { get; }
}
