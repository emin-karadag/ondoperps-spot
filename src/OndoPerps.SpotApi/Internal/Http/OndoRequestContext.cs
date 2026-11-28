using System.Runtime.CompilerServices;

namespace OndoPerps.SpotApi.Internal.Http;

/// <summary>How an endpoint authenticates.</summary>
internal enum AuthRequirement
{
    /// <summary>Public endpoint: never signed.</summary>
    None,

    /// <summary>Public endpoint whose response reflects the account when authenticated (markets, ticker).</summary>
    Optional,

    /// <summary>Requires API key or JWT credentials.</summary>
    Required,

    /// <summary>Requires JWT credentials (API keys cannot manage API keys).</summary>
    JwtRequired,
}

/// <summary>Per-request data read by the signing and rate-limiting handlers.</summary>
internal sealed class OndoRequestContext
{
    internal static readonly HttpRequestOptionsKey<OndoRequestContext> Key = new("OndoPerps.SpotApi.RequestContext");

    internal const string PublicPartition = "public";

    public OndoRequestContext(OndoCredentials? credentials, AuthRequirement requirement, bool isStreaming = false)
    {
        Requirement = requirement;
        Credentials = requirement == AuthRequirement.None ? null : credentials;
        RateLimitPartition = PartitionFor(Credentials);
        IsStreaming = isStreaming;
    }

    public OndoCredentials? Credentials { get; }

    /// <summary>Whether the caller streams the body (CSV exports); the attempt timeout then covers only the headers.</summary>
    public bool IsStreaming { get; }

    public AuthRequirement Requirement { get; }

    public string RateLimitPartition { get; }

    internal static string PartitionFor(OndoCredentials? credentials) => credentials switch
    {
        null => PublicPartition,
        { } c => c switch
        {
            ApiKeyCredentials key => "key:" + key.KeyId,
            JwtCredentials jwt => "jwt:" + RuntimeHelpers.GetHashCode(jwt.TokenProvider).ToString(System.Globalization.CultureInfo.InvariantCulture),
        },
    };
}
