using System.Collections.Concurrent;
using Activity.Api.Messaging;
using BuildingBlocks.Contracts;
using BuildingBlocks.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Activity.IntegrationTests;

/// <summary>Activity.Api in memory, consuming from a real RabbitMQ and writing to a real PostgreSQL.</summary>
public sealed class ActivityApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-alpine").Build();

    public static readonly TimeSpan[] RetryDelays = [TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(400)];

    /// <summary>Boards whose messages the handler should fail on, and how many times (-1: always).</summary>
    public FailureInjector Failures { get; } = new();

    public string RabbitMqConnectionString => _rabbitMq.GetConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Activity"] = _postgres.GetConnectionString(),
            ["ConnectionStrings:RabbitMQ"] = _rabbitMq.GetConnectionString(),
            ["Database:MigrateOnStartup"] = "true",
            ["Messaging:RetryDelays:0"] = RetryDelays[0].ToString(),
            ["Messaging:RetryDelays:1"] = RetryDelays[1].ToString(),
        }));

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(Failures);
            services.AddScoped<ActivityEventHandler>();
            services.AddScoped<IIntegrationEventHandler, FaultyHandler>();
        });
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());
        _ = Server; // starts the host, which declares the queues and starts consuming
        await WaitForQueueAsync("activity");
    }

    private async Task WaitForQueueAsync(string queue)
    {
        await using var connection = await new ConnectionFactory { Uri = new Uri(RabbitMqConnectionString) }.CreateConnectionAsync();
        for (var i = 0; i < 100; i++)
        {
            await using var channel = await connection.CreateChannelAsync();
            try
            {
                if ((await channel.QueueDeclarePassiveAsync(queue)).ConsumerCount > 0)
                    return;
            }
            catch (RabbitMQ.Client.Exceptions.OperationInterruptedException)
            {
                // not declared yet
            }
            await Task.Delay(100);
        }
        throw new TimeoutException($"Queue {queue} has no consumer.");
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }
}

public sealed class FailureInjector
{
    private readonly ConcurrentDictionary<Guid, int> _remaining = new();

    public ConcurrentDictionary<Guid, int> Attempts { get; } = new();

    public void FailFor(Guid boardId, int times) => _remaining[boardId] = times;

    public void ThrowIfConfigured(Guid boardId)
    {
        Attempts.AddOrUpdate(boardId, 1, (_, n) => n + 1);
        if (!_remaining.TryGetValue(boardId, out var left) || left == 0)
            return;
        if (left > 0)
            _remaining[boardId] = left - 1;
        throw new InvalidOperationException($"Injected failure for board {boardId}");
    }
}

/// <summary>The real handler, preceded by failures the test asks for.</summary>
public sealed class FaultyHandler(ActivityEventHandler inner, FailureInjector failures) : IIntegrationEventHandler
{
    public Task HandleAsync(IntegrationEvent @event, MessageContext context, CancellationToken ct)
    {
        failures.ThrowIfConfigured(((BoardEvent)@event).BoardId);
        return inner.HandleAsync(@event, context, ct);
    }
}

[CollectionDefinition(Name)]
public sealed class ActivityCollection : ICollectionFixture<ActivityApiFactory>
{
    public const string Name = "Activity API";
}
