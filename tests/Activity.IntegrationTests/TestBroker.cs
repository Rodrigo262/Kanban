using System.Text;
using BuildingBlocks.Contracts;
using RabbitMQ.Client;

namespace Activity.IntegrationTests;

/// <summary>Publishes raw messages to boards.events and reads dead letter queues, as Boards.Api and an operator would.</summary>
public sealed class TestBroker : IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly IChannel _channel;

    private TestBroker(IConnection connection, IChannel channel)
    {
        _connection = connection;
        _channel = channel;
    }

    public static async Task<TestBroker> ConnectAsync(string connectionString)
    {
        var connection = await new ConnectionFactory { Uri = new Uri(connectionString) }.CreateConnectionAsync();
        var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true));
        return new TestBroker(connection, channel);
    }

    public Task PublishAsync(IntegrationEvent @event) =>
        PublishRawAsync(@event.EventId, EventCatalog.NameOf(@event), EventCatalog.RoutingKeyOf(@event), EventCatalog.Serialize(@event));

    public async Task PublishRawAsync(Guid messageId, string type, string routingKey, byte[] body)
    {
        var properties = new BasicProperties { MessageId = messageId.ToString(), Type = type, Persistent = true, ContentType = "application/json" };
        await _channel.BasicPublishAsync(EventCatalog.BoardsExchange, routingKey, mandatory: false, properties, body);
    }

    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>Waits for a message with <paramref name="messageId"/> in <paramref name="queue"/> and removes it.</summary>
    public async Task<BasicGetResult> WaitInQueueAsync(string queue, Guid messageId, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (DateTime.UtcNow < deadline)
        {
            var message = await _channel.BasicGetAsync(queue, autoAck: false);
            if (message is null)
            {
                await Task.Delay(50);
                continue;
            }

            if (message.BasicProperties.MessageId == messageId.ToString())
            {
                await _channel.BasicAckAsync(message.DeliveryTag, multiple: false);
                return message;
            }
            await _channel.BasicNackAsync(message.DeliveryTag, multiple: false, requeue: true);
        }
        throw new TimeoutException($"Message {messageId} did not reach {queue}.");
    }

    public async ValueTask DisposeAsync()
    {
        await _channel.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
