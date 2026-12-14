using System.Net.Http.Headers;
using Boards.Api.Infrastructure;
using BuildingBlocks.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Boards.IntegrationTests;

/// <summary>Boards.Api running in memory against a real PostgreSQL and RabbitMQ in containers.</summary>
public sealed class BoardsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-alpine").Build();

    public const string SigningKey = "integration-tests-signing-key-0123456789abcdef";

    public string RabbitMqConnectionString => _rabbitMq.GetConnectionString();

    /// <summary>A client acting as a new user, with a token like the ones Identity.Api issues.</summary>
    public TestUser CreateUser(string name = "Ana")
    {
        var id = Guid.CreateVersion7();
        var email = $"{name.ToLowerInvariant()}.{id:N}@example.com";
        var token = Services.GetRequiredService<AccessTokenIssuer>().Issue(id, email, name).Token;
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return new TestUser(id, email, name, token, client);
    }

    /// <summary>A user Boards.Api already knows (as if its UserRegistered had arrived), so it can be added by email.</summary>
    public async Task<TestUser> CreateKnownUserAsync(string name = "Ana")
    {
        var user = CreateUser(name);
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BoardsDbContext>().UpsertUserAsync(user.Id, user.Email, user.Name, CancellationToken.None);
        return user;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Boards"] = _postgres.GetConnectionString(),
            ["ConnectionStrings:RabbitMQ"] = _rabbitMq.GetConnectionString(),
            ["Database:MigrateOnStartup"] = "true",
            ["Jwt:SigningKey"] = SigningKey,
        }));
    }

    public Task InitializeAsync() => Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }
}

public sealed record TestUser(Guid Id, string Email, string Name, string Token, HttpClient Client);

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<BoardsApiFactory>
{
    public const string Name = "Boards API";
}
