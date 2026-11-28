using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace OndoPerps.SpotApi.Tests;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void Registers_client_and_factory_with_configured_api_key()
    {
        var services = new ServiceCollection();
        services.AddOndoPerpsSpot(o =>
        {
            o.ApiKeyId = "ondoKeyId_di";
            o.ApiSecret = "ondoApiSecret_di";
        });
        using var provider = services.BuildServiceProvider();

        var client = provider.GetRequiredService<IOndoSpotClient>();
        var factory = provider.GetRequiredService<IOndoSpotClientFactory>();
        var perUser = factory.CreateClient("ondoKeyId_user", "ondoApiSecret_user");

        Assert.Equal("ondoKeyId_di", Assert.IsType<ApiKeyCredentials>(client.Credentials!.Value.Value).KeyId);
        Assert.Equal("ondoKeyId_user", Assert.IsType<ApiKeyCredentials>(perUser.Credentials!.Value.Value).KeyId);
    }

    [Fact]
    public void Binds_options_from_configuration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OndoPerps:Spot:Environment"] = "Sandbox",
                ["OndoPerps:Spot:RateLimit:PermitsPerSecond"] = "5",
                ["OndoPerps:Spot:RateLimit:Burst"] = "10",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddOndoPerpsSpot(configuration.GetSection(OndoSpotClientOptions.DefaultSectionName));
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<OndoSpotClientOptions>>().Value;

        Assert.Equal(OndoEnvironment.Sandbox, options.Environment);
        Assert.Equal(5, options.RateLimit.PermitsPerSecond);
        Assert.Equal(10, options.RateLimit.Burst);
        Assert.Null(provider.GetRequiredService<IOndoSpotClient>().Credentials);
    }

    [Fact]
    public void Invalid_options_fail_validation()
    {
        var services = new ServiceCollection();
        services.AddOndoPerpsSpot(o => o.RestBaseAddress = new Uri("http://example.com/"));
        using var provider = services.BuildServiceProvider();

        Assert.ThrowsAny<Exception>(() => provider.GetRequiredService<IOndoSpotClient>());
    }
}
