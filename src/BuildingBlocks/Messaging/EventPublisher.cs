using BuildingBlocks.Contracts;
using RabbitMQ.Client;

namespace BuildingBlocks.Messaging;

/// <summary>A message ready to go to RabbitMQ (an event already serialized, e.g. read from the outbox).</summary>
public sealed record OutgoingMessage(Guid MessageId, string Type, string Exchange, string RoutingKey, DateTimeOffset OccurredAt, ReadOnlyMemory<byte> Body);

public interface IEventPublisher
{
    /// <summary>Publishes to the message's exchange and waits for the broker's confirmation.</summary>
    Task PublishAsync(OutgoingMessage message, CancellationToken ct);
}

/// <summary>
/// Publishes persistent messages on a channel with publisher confirms, so a publish only
/// completes once RabbitMQ has stored the message. Publishes are serialized on one channel.
/// </summary>
public sealed class RabbitMqEventPublisher(RabbitMqConnection connection) : IEventPublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IChannel? _channel;

    public async Task PublishAsync(OutgoingMessage message, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var channel = await GetChannelAsync(ct);
            var properties = new BasicProperties
            {
                MessageId = message.MessageId.ToString(),
                Type = message.Type,
                ContentType = "application/json",
                Persistent = true,
                Timestamp = new AmqpTimestamp(message.OccurredAt.ToUnixTimeSeconds()),
            };

            // With confirms enabled this awaits the broker's ack and throws if it nacks.
            await channel.BasicPublishAsync(message.Exchange, message.RoutingKey, mandatory: false, properties, message.Body, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true })
            return _channel;

        var conn = await connection.GetAsync(ct);
        _channel = await conn.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        foreach (var exchange in EventCatalog.Exchanges)
            await _channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: ct);
        return _channel;
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
            await _channel.DisposeAsync();
        _lock.Dispose();
    }
}
