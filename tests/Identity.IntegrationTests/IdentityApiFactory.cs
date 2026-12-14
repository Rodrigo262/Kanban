using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace Identity.IntegrationTests;

public sealed class IdentityApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SigningKey = "integration-tests-signing-key-0123456789abcdef";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-alpine").Build();

    public string RabbitMqConnectionString => _rabbitMq.GetConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Identity"] = _postgres.GetConnectionString(),
            ["ConnectionStrings:RabbitMQ"] = _rabbitMq.GetConnectionString(),
            ["Database:MigrateOnStartup"] = "true",
            ["Jwt:SigningKey"] = SigningKey,
        }));

    /// <summary>A client that does not keep cookies, so tests choose which refresh token to send.</summary>
    public HttpClient CreateCookielessClient() => CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    public Task InitializeAsync() => Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class IdentityCollection : ICollectionFixture<IdentityApiFactory>
{
    public const string Name = "Identity API";
}
