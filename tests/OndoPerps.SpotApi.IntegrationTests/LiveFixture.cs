using Microsoft.Extensions.Configuration;

namespace OndoPerps.SpotApi.IntegrationTests;

/// <summary>
/// Read-only live tests against the real API. They run only when <c>ONDO_LIVE_TESTS=1</c>.
/// Private tests also need credentials from user secrets or environment variables:
/// <c>OndoPerps:Spot:ApiKeyId</c> / <c>OndoPerps:Spot:ApiSecret</c> (or <c>ONDO_API_KEY_ID</c> / <c>ONDO_API_SECRET</c>).
/// No test places orders, transfers funds or withdraws.
/// </summary>
internal static class Live
{
    private static readonly Lazy<IConfiguration> Configuration = new(() => new ConfigurationBuilder()
        .AddUserSecrets(typeof(Live).Assembly, optional: true)
        .AddEnvironmentVariables()
        .Build());

    public static bool Enabled => Configuration.Value["ONDO_LIVE_TESTS"] == "1";

    public static OndoSpotClientOptions Options()
    {
        var config = Configuration.Value;
        var options = new OndoSpotClientOptions
        {
            Environment = string.Equals(config["ONDO_ENVIRONMENT"], "sandbox", StringComparison.OrdinalIgnoreCase)
                ? OndoEnvironment.Sandbox
                : OndoEnvironment.Production,
            ApiKeyId = config["OndoPerps:Spot:ApiKeyId"] ?? config["ONDO_API_KEY_ID"],
            ApiSecret = config["OndoPerps:Spot:ApiSecret"] ?? config["ONDO_API_SECRET"],
        };
        return options;
    }

    public static bool HasCredentials
    {
        get
        {
            var options = Options();
            return !string.IsNullOrWhiteSpace(options.ApiKeyId) && !string.IsNullOrWhiteSpace(options.ApiSecret);
        }
    }

    public static OndoSpotClient PublicClient()
    {
        Assert.SkipUnless(Enabled, "Set ONDO_LIVE_TESTS=1 to run live tests.");
        var options = Options();
        options.ApiKeyId = null;
        options.ApiSecret = null;
        return OndoSpotClient.Create(options);
    }

    public static OndoSpotClient PrivateClient()
    {
        Assert.SkipUnless(Enabled, "Set ONDO_LIVE_TESTS=1 to run live tests.");
        Assert.SkipUnless(HasCredentials, "Configure an API key (user secrets or ONDO_API_KEY_ID/ONDO_API_SECRET) to run private live tests.");
        return OndoSpotClient.Create(Options());
    }
}
