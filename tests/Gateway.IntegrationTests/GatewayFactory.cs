using System.Collections.Concurrent;
using System.Net.Http.Headers;
using BuildingBlocks.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Gateway.IntegrationTests;

/// <summary>What a backend service received through the gateway.</summary>
public sealed record ForwardedRequest(string Path, string? Authorization);

/// <summary>
/// The gateway in memory, with every cluster pointing at one fake backend (a real Kestrel
/// server on a free port) that records what reaches it.
/// </summary>
public sealed class GatewayFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SigningKey = "integration-tests-signing-key-0123456789abcdef";
    public const int AuthPermitLimit = 3;

    private WebApplication _backend = null!;
    private string _backendUrl = "";

    public ConcurrentQueue<ForwardedRequest> Received { get; } = new();

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _backend = builder.Build();
        _backend.Map("/{**path}", (HttpContext http) =>
        {
            Received.Enqueue(new ForwardedRequest(http.Request.Path, http.Request.Headers.Authorization.FirstOrDefault()));
            return Results.Text($"backend saw {http.Request.Path}");
        });
        await _backend.StartAsync();
        _backendUrl = _backend.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"] = SigningKey,
            ["RateLimits:Auth:PermitLimit"] = AuthPermitLimit.ToString(),
            ["ReverseProxy:Clusters:identity:Destinations:identity-api:Address"] = _backendUrl,
            ["ReverseProxy:Clusters:activity:Destinations:activity-api:Address"] = _backendUrl,
            ["ReverseProxy:Clusters:boards:Destinations:boards-api:Address"] = _backendUrl,
            ["ReverseProxy:Clusters:realtime:Destinations:realtime-hub:Address"] = _backendUrl,
        }));

    public string CreateToken() =>
        Services.GetRequiredService<AccessTokenIssuer>().Issue(Guid.NewGuid(), "ana@example.com", "Ana").Token;

    public HttpClient CreateSignedInClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateToken());
        return client;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _backend.DisposeAsync();
    }
}
