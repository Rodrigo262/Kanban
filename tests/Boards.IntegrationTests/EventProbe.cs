using System.Text.Json;
using BuildingBlocks.Contracts;
using RabbitMQ.Client;

namespace Boards.IntegrationTests;

/// <summary>A temporary queue bound to every board event, to check what Boards.Api publishes.</summary>
public sealed class EventProbe : IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly string _queue;

    private EventProbe(IConnection connection, IChannel channel, string queue)
    {
        _connection = connection;
        _channel = channel;
        _queue = queue;
    }

    public static async Task<EventProbe> StartAsync(string connectionString)
    {
        var connection = await new ConnectionFactory { Uri = new Uri(connectionString) }.CreateConnectionAsync();
        var channel = await connection.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(EventCatalog.BoardsExchange, ExchangeType.Topic, durable: true);
        var queue = (await channel.QueueDeclareAsync("", durable: false, exclusive: true, autoDelete: true)).QueueName;
        await channel.QueueBindAsync(queue, EventCatalog.BoardsExchange, "board.#");
        return new EventProbe(connection, channel, queue);
    }

    /// <summary>Waits for the first event of <paramref name="type"/> on <paramref name="boardId"/>; other events are skipped.</summary>
    public async Task<(BasicGetResult Message, JsonElement Body)> WaitForAsync(string type, Guid boardId, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (DateTime.UtcNow < deadline)
        {
            var message = await _channel.BasicGetAsync(_queue, autoAck: true);
            if (message is null)
            {
                await Task.Delay(50);
                continue;
            }

            var body = JsonDocument.Parse(message.Body).RootElement;
            if (message.BasicProperties.Type == type && body.GetProperty("boardId").GetGuid() == boardId)
                return (message, body);
        }

        throw new TimeoutException($"No {type} event for board {boardId} was published.");
    }

    public async ValueTask DisposeAsync()
    {
        await _channel.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
