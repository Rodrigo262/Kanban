using BuildingBlocks.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;
using Realtime.Hub;
using Testcontainers.RabbitMq;

namespace Realtime.IntegrationTests;

/// <summary>Realtime.Hub in memory, consuming from a real RabbitMQ.</summary>
public sealed class RealtimeHubFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-alpine").Build();

    public string RabbitMqConnectionString => _rabbitMq.GetConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:RabbitMQ"] = _rabbitMq.GetConnectionString(),
            ["Jwt:SigningKey"] = SigningKey,
        })).ConfigureTestServices(services => services.AddSingleton<IBoardAccess>(Access));

    public const string SigningKey = "integration-tests-signing-key-0123456789abcdef";

    public FakeBoardAccess Access { get; } = new();

    public string CreateToken() =>
        Services.GetRequiredService<AccessTokenIssuer>().Issue(Guid.NewGuid(), "ana@example.com", "Ana").Token;

    /// <summary>A SignalR client talking to the in-memory server (long polling: TestServer has no real sockets).</summary>
    public HubConnection CreateHubConnection(string? token = null)
    {
        token ??= CreateToken();
        return new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, BoardHub.Path.TrimStart('/')), options =>
            {
                options.HttpMessageHandlerFactory = _ => Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token.Length > 0 ? token : null);
            })
            .Build();
    }

    public async Task InitializeAsync()
    {
        await _rabbitMq.StartAsync();
        _ = Server;
        await using var connection = await new ConnectionFactory { Uri = new Uri(RabbitMqConnectionString) }.CreateConnectionAsync();
        for (var i = 0; i < 100; i++)
        {
            await using var channel = await connection.CreateChannelAsync();
            try
            {
                if ((await channel.QueueDeclarePassiveAsync("realtime")).ConsumerCount > 0)
                    return;
            }
            catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
            {
                // not declared yet
            }
            await Task.Delay(100);
        }
        throw new TimeoutException("Queue realtime has no consumer.");
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }
}

/// <summary>Stands in for Boards.Api's membership check: every board is accessible unless denied.</summary>
public sealed class FakeBoardAccess : BuildingBlocks.Auth.IBoardAccess
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, bool> _denied = new();

    public void Deny(Guid boardId) => _denied[boardId] = true;

    public Task<bool> CanAccessAsync(Guid boardId, string accessToken, CancellationToken ct) =>
        Task.FromResult(!_denied.ContainsKey(boardId) && accessToken.Length > 0);
}
