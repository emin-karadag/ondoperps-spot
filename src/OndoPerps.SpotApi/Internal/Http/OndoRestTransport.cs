using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>
/// Sends REST requests, unwraps the <c>{success, result, error, error_code, pageInfo}</c> envelope and maps errors.
/// One instance per credential set; all instances can share one <see cref="HttpClient"/>.
/// </summary>
internal sealed class OndoRestTransport
{
    private const int MaxErrorBodyLength = 4096;
    private static readonly MediaTypeHeaderValue JsonMediaType = new("application/json");

    private readonly HttpClient _http;
    private readonly Uri _baseAddress;

    public OndoRestTransport(HttpClient http, OndoSpotClientOptions options, OndoCredentials? credentials)
    {
        _http = http;
        Options = options;
        Credentials = credentials;
        _baseAddress = options.ResolveRestBaseAddress();
    }

    public OndoSpotClientOptions Options { get; }

    public OndoCredentials? Credentials { get; }

    public HttpClient HttpClient => _http;

    /// <summary>Sends a request and deserializes the envelope's <c>result</c>.</summary>
    public async Task<T?> SendAsync<T>(
        HttpMethod method,
        string path,
        QueryString? query,
        byte[]? body,
        AuthRequirement auth,
        JsonTypeInfo<T> resultType,
        CancellationToken cancellationToken)
    {
        var envelope = await SendEnvelopeAsync(method, path, query, body, auth, cancellationToken).ConfigureAwait(false);
        return envelope.Deserialize(resultType);
    }

    /// <summary>Sends a request whose result is ignored (cancel, delete, edit).</summary>
    public async Task SendAsync(HttpMethod method, string path, QueryString? query, byte[]? body, AuthRequirement auth, CancellationToken cancellationToken) =>
        _ = await SendEnvelopeAsync(method, path, query, body, auth, cancellationToken).ConfigureAwait(false);

    /// <summary>Sends a paginated GET request.</summary>
    public async Task<Page<T>> GetPageAsync<T>(string path, QueryString? query, AuthRequirement auth, JsonTypeInfo<List<T>> listType, CancellationToken cancellationToken)
    {
        var envelope = await SendEnvelopeAsync(HttpMethod.Get, path, query, null, auth, cancellationToken).ConfigureAwait(false);
        var items = envelope.Deserialize(listType) ?? [];
        return new Page<T>(items, envelope.NextCursor, envelope.PreviousCursor);
    }

    /// <summary>Sends a request whose body is not enveloped (TradingView UDF endpoints).</summary>
    public async Task<T> SendRawAsync<T>(HttpMethod method, string path, QueryString? query, AuthRequirement auth, JsonTypeInfo<T> type, CancellationToken cancellationToken)
    {
        var (status, bytes, pathAndQuery, retryAfter) = await SendBytesAsync(method, path, query, null, auth, cancellationToken).ConfigureAwait(false);
        if (!IsSuccess(status))
        {
            throw CreateError(method, pathAndQuery, status, bytes, retryAfter);
        }

        try
        {
            return JsonSerializer.Deserialize(bytes, type)
                ?? throw new OndoTransportException("The response body was empty.", status, method.Method, pathAndQuery, Truncate(bytes));
        }
        catch (JsonException ex)
        {
            throw new OndoTransportException($"The response could not be parsed: {ex.Message}", ex);
        }
    }

    /// <summary>Sends a request that returns a file (CSV exports). The caller owns the returned stream.</summary>
    public async Task<Stream> SendForStreamAsync(HttpMethod method, string path, QueryString? query, byte[]? body, AuthRequirement auth, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(method, path, query, body, auth, out var pathAndQuery, streaming: true);
        var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        try
        {
            if (!response.IsSuccessStatusCode)
            {
                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                throw CreateError(method, pathAndQuery, response.StatusCode, bytes, IdempotentRetryHandler.RetryAfter(response));
            }

            var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            return new ResponseOwningStream(stream, response);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Sends a placement or amend. When <see cref="OndoSpotClientOptions.AutoFollowDelayedPath"/> is enabled and the server
    /// redirects to the delayed path, the request is re-signed and sent once to <paramref name="delayedPath"/>.
    /// </summary>
    public async Task<T?> SendWithDelayedFallbackAsync<T>(
        HttpMethod method,
        string path,
        string delayedPath,
        byte[] body,
        JsonTypeInfo<T> resultType,
        CancellationToken cancellationToken)
    {
        try
        {
            return await SendAsync(method, path, null, body, AuthRequirement.Required, resultType, cancellationToken).ConfigureAwait(false);
        }
        catch (OndoApiException ex) when (Options.AutoFollowDelayedPath && IsDelayedRedirect(ex))
        {
            return await SendAsync(method, delayedPath, null, body, AuthRequirement.Required, resultType, cancellationToken).ConfigureAwait(false);
        }
    }

    internal static bool IsDelayedRedirect(OndoApiException ex) =>
        ex.ErrorCode is OndoErrorCodes.MustUseDelayedPath or OndoErrorCodes.Redirect
        || (ex.StatusCode is { } status && (int)status is >= 300 and < 400)
        || (ex.ErrorMessage?.Contains("/delayed", StringComparison.OrdinalIgnoreCase) ?? false);

    public static byte[] Serialize<T>(T value, JsonTypeInfo<T> type) => JsonSerializer.SerializeToUtf8Bytes(value, type);

    private async Task<Envelope> SendEnvelopeAsync(HttpMethod method, string path, QueryString? query, byte[]? body, AuthRequirement auth, CancellationToken cancellationToken)
    {
        var (status, bytes, pathAndQuery, retryAfter) = await SendBytesAsync(method, path, query, body, auth, cancellationToken).ConfigureAwait(false);
        if (!IsSuccess(status))
        {
            throw CreateError(method, pathAndQuery, status, bytes, retryAfter);
        }

        JsonDocument document;
        try
        {
            document = bytes.Length == 0 ? JsonDocument.Parse("{\"success\":true}") : JsonDocument.Parse(bytes);
        }
        catch (JsonException ex)
        {
            throw new OndoTransportException($"The response from {method.Method} {pathAndQuery} is not valid JSON: {ex.Message}", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new OndoTransportException("The response is not a JSON object.", status, method.Method, pathAndQuery, Truncate(bytes));
            }

            if (root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False)
            {
                throw CreateError(method, pathAndQuery, status, bytes, retryAfter);
            }

            string? next = null;
            string? previous = null;
            if (root.TryGetProperty("pageInfo", out var pageInfo) && pageInfo.ValueKind == JsonValueKind.Object)
            {
                next = GetString(pageInfo, "nextCursor");
                previous = GetString(pageInfo, "prevCursor");
            }

            var result = root.TryGetProperty("result", out var r) && r.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined
                ? r.Clone()
                : (JsonElement?)null;
            return new Envelope(result, next, previous, method.Method, pathAndQuery);
        }
    }

    private async Task<(HttpStatusCode Status, byte[] Body, string PathAndQuery, TimeSpan? RetryAfter)> SendBytesAsync(
        HttpMethod method, string path, QueryString? query, byte[]? body, AuthRequirement auth, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(method, path, query, body, auth, out var pathAndQuery);
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken).ConfigureAwait(false);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        return (response.StatusCode, bytes, pathAndQuery, IdempotentRetryHandler.RetryAfter(response));
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, QueryString? query, byte[]? body, AuthRequirement auth, out string pathAndQuery, bool streaming = false)
    {
        EnsureCredentials(auth, method, path);
        var relative = path.TrimStart('/') + (query is null || query.IsEmpty ? string.Empty : query.ToString());
        var uri = new Uri(_baseAddress, relative);
        pathAndQuery = uri.PathAndQuery;
        var request = new HttpRequestMessage(method, uri);
        if (body is not null)
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = JsonMediaType;
            request.Content = content;
        }

        if (streaming)
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/csv"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*", 0.5));
        }
        else
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        request.Options.Set(OndoRequestContext.Key, new OndoRequestContext(Credentials, auth, streaming));
        return request;
    }

    private void EnsureCredentials(AuthRequirement auth, HttpMethod method, string path)
    {
        switch (auth)
        {
            case AuthRequirement.Required when Credentials is null:
                throw new OndoCredentialModeException(
                    $"{method.Method} {path} requires credentials. Configure an API key (ApiKeyId/ApiSecret) or JWT credentials.");
            case AuthRequirement.JwtRequired when Credentials is not { } c || c.Value is not JwtCredentials:
                throw new OndoCredentialModeException(
                    $"{method.Method} {path} requires JWT credentials: API keys cannot create or manage other API keys. " +
                    "Obtain a JWT with the SIWE challenge flow (Auth.GetLoginChallengeAsync / CompleteLoginChallengeAsync).");
        }
    }

    private static bool IsSuccess(HttpStatusCode status) => (int)status is >= 200 and < 300;

    internal static OndoApiException CreateError(HttpMethod method, string pathAndQuery, HttpStatusCode status, byte[] body, TimeSpan? retryAfter)
    {
        string? errorCode = null;
        string? errorMessage = null;
        var parsed = false;
        if (body.Length > 0)
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    parsed = true;
                    errorCode = GetString(document.RootElement, "error_code") ?? GetString(document.RootElement, "errorCode");
                    errorMessage = GetString(document.RootElement, "error") ?? GetString(document.RootElement, "msg") ?? GetString(document.RootElement, "message");
                }
            }
            catch (JsonException)
            {
                parsed = false;
            }
        }

        var raw = Truncate(body);
        var description = errorCode is null && errorMessage is null
            ? $"HTTP {(int)status} ({status})"
            : $"{errorCode ?? "error"}: {errorMessage ?? "(no message)"} (HTTP {(int)status})";
        var message = $"Ondo API request {method.Method} {pathAndQuery} failed: {description}.";

        if (status == HttpStatusCode.TooManyRequests || errorCode == OndoErrorCodes.TooManyRequests)
        {
            return new OndoRateLimitException(message, status, errorCode, errorMessage, method.Method, pathAndQuery, raw, retryAfter, isClientSide: false);
        }

        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return new OndoAuthenticationException(message + AuthHint(errorCode), status, errorCode, errorMessage, method.Method, pathAndQuery, raw);
        }

        if (errorCode == OndoErrorCodes.AmendVersionMismatch)
        {
            return new OndoAmendVersionMismatchException(message, status, errorCode, errorMessage, method.Method, pathAndQuery, raw);
        }

        if (!parsed && body.Length > 0 && !IsSuccess(status))
        {
            return new OndoTransportException(message + " The response was not JSON.", status, method.Method, pathAndQuery, raw);
        }

        return new OndoApiException(message, status, errorCode, errorMessage, method.Method, pathAndQuery, raw);
    }

    private static string AuthHint(string? errorCode) => errorCode switch
    {
        OndoErrorCodes.KeyDoesntHaveScope => " The API key lacks the required permission (trade for orders, transfer for transfers).",
        OndoErrorCodes.TimestampTooFar => " Check the system clock or set OndoSpotClientOptions.ClockSkew.",
        OndoErrorCodes.SignatureMismatch => " Check the API secret (including its ondoApiSecret_ prefix).",
        OndoErrorCodes.IpNotPermitted => " The API key has an IP allowlist that does not include this machine's egress IP.",
        _ => string.Empty,
    };

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? Truncate(byte[] body)
    {
        if (body.Length == 0)
        {
            return null;
        }

        var text = Encoding.UTF8.GetString(body, 0, Math.Min(body.Length, MaxErrorBodyLength));
        return body.Length > MaxErrorBodyLength ? text + "…" : text;
    }

    private readonly record struct Envelope(JsonElement? Result, string? NextCursor, string? PreviousCursor, string Method, string PathAndQuery)
    {
        public T? Deserialize<T>(JsonTypeInfo<T> type)
        {
            if (Result is not { } result)
            {
                return default;
            }

            try
            {
                return result.Deserialize(type);
            }
            catch (JsonException ex)
            {
                throw new OndoTransportException($"The result of {Method} {PathAndQuery} could not be parsed as {typeof(T).Name}: {ex.Message}", ex);
            }
        }
    }

    /// <summary>A response stream that disposes its <see cref="HttpResponseMessage"/>.</summary>
    private sealed class ResponseOwningStream(Stream inner, HttpResponseMessage response) : Stream
    {
        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => inner.CanSeek;

        public override bool CanWrite => false;

        public override long Length => inner.Length;

        public override long Position { get => inner.Position; set => inner.Position = value; }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => inner.ReadAsync(buffer, offset, count, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
                response.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
