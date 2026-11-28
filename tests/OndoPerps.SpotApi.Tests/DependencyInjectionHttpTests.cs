using System.Collections.Concurrent;
using System.Net;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using OndoPerps.SpotApi.Internal;
using OndoPerps.SpotApi.Tests.Infrastructure;

namespace OndoPerps.SpotApi.Tests;

/// <summary>Exercises the DI-registered handler chain over real HTTP against a local Kestrel server.</summary>
public sealed class DependencyInjectionHttpTests : IAsyncLifetime
{
    private readonly ConcurrentQueue<(string PathAndQuery, string? KeyId, string? Timestamp, string? Signature)> _requests = new();
    private int _balanceCalls;
    private WebApplication? _app;
    private Uri? _baseAddress;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(o => o.Listen(IPAddress.Loopback, 0));
        _app = builder.Build();
        _app.MapGet("/v1/spot/balances", (HttpContext context) =>
        {
            _requests.Enqueue((
                context.Request.Path + context.Request.QueryString,
                context.Request.Headers["ONDO-KEY-ID"].ToString(),
                context.Request.Headers["ONDO-TIMESTAMP"].ToString(),
                context.Request.Headers["ONDO-SIGN"].ToString()));
            if (Interlocked.Increment(ref _balanceCalls) == 1)
            {
                context.Response.Headers.RetryAfter = "0";
                return Results.StatusCode(503);
            }

            return Results.Text("""{"success":true,"result":[{"coin":"USDC","total":"10","reserved":"4","free":"6"}]}""", "application/json");
        });
        await _app.StartAsync();
        var address = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        _baseAddress = new Uri(address + "/");
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    [Fact]
    public async Task Di_client_signs_every_attempt_and_retries_transient_get()
    {
        var services = new ServiceCollection();
        services.AddOndoPerpsSpot(o =>
        {
            o.RestBaseAddress = _baseAddress;
            o.ApiKeyId = TestClients.KeyId;
            o.ApiSecret = TestClients.Secret;
        });
        await using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IOndoSpotClient>();

        var balances = await client.Balances.GetBalancesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(6m, Assert.Single(balances).Free);
        var requests = _requests.ToArray();
        Assert.Equal(2, requests.Length);
        Assert.All(requests, r =>
        {
            Assert.Equal(TestClients.KeyId, r.KeyId);
            Assert.Equal(OndoSigner.SignRest(TestClients.Secret, r.Timestamp!, "GET", r.PathAndQuery, []), r.Signature);
        });
        Assert.NotEqual(requests[0].Timestamp, requests[1].Timestamp);
    }
}
