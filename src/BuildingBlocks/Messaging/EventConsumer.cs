using System.Text;
using BuildingBlocks.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace BuildingBlocks.Messaging;

/// <summary>
/// Consumes the service queue with manual acknowledgements:
/// <list type="bullet">
/// <item>handled → ACK;</item>
/// <item>handler threw → copied to <c>{queue}.retry.N</c>, whose TTL sends it back to the queue after a delay, then ACK;</item>
/// <item>unreadable message or retries exhausted → NACK without requeue, which RabbitMQ routes to <c>{queue}.dlq</c>.</item>
/// </list>
/// </summary>
public sealed class EventConsumer(
    RabbitMqConnection connection,
    IServiceScopeFactory scopeFactory,
    IOptions<ConsumerOptions> options,
    ILogger<EventConsumer> logger) : BackgroundService
{
    public const string RetryCountHeader = "x-retry-count";
    public const string ErrorHeader = "x-last-error";

    private readonly ConsumerOptions _options = options.Value;
    private IChannel? _channel;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The broker may still be starting: keep trying until the consumer is registered.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await StartConsumingAsync(stoppingToken);
                logger.LogInformation("Consuming queue {Queue}", _options.Queue);
                return;
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Could not start consuming {Queue}; retrying in 5 s", _options.Queue);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task StartConsumingAsync(CancellationToken ct)
    {
        var conn = await connection.GetAsync(ct);
        var channel = await conn.CreateChannelAsync(cancellationToken: ct);
        await Topology.DeclareConsumerAsync(channel, _options, ct);
        await channel.BasicQosAsync(prefetchSize: 0, _options.PrefetchCount, global: false, ct);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => OnReceivedAsync(channel, delivery);
        await channel.BasicConsumeAsync(_options.Queue, autoAck: false, consumer, ct);
        _channel = channel;
    }

    private async Task OnReceivedAsync(IChannel channel, BasicDeliverEventArgs delivery)
    {
        var properties = delivery.BasicProperties;
        var attempt = ReadRetryCount(properties.Headers);
        var @event = EventCatalog.Deserialize(properties.Type, delivery.Body.Span);

        if (@event is null || !Guid.TryParse(properties.MessageId, out var messageId))
        {
            logger.LogError("Message {MessageId} of type {Type} cannot be read; sending it to {Queue}.dlq",
                properties.MessageId, properties.Type, _options.Queue);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler>();
            await handler.HandleAsync(@event, new MessageContext(messageId, delivery.RoutingKey, attempt + 1), CancellationToken.None);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
        }
        catch (Exception ex)
        {
            if (attempt < _options.RetryDelays.Length)
            {
                logger.LogWarning(ex, "Handling {Type} {MessageId} failed (attempt {Attempt}); retrying in {Delay}",
                    properties.Type, messageId, attempt + 1, _options.RetryDelays[attempt]);
                await PublishRetryAsync(channel, delivery, attempt + 1, ex);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
            }
            else
            {
                logger.LogError(ex, "Handling {Type} {MessageId} failed {Attempts} times; sending it to {Queue}.dlq",
                    properties.Type, messageId, attempt + 1, _options.Queue);
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
            }
        }
    }

    private Task PublishRetryAsync(IChannel channel, BasicDeliverEventArgs delivery, int retry, Exception error)
    {
        var properties = new BasicProperties(delivery.BasicProperties)
        {
            Headers = new Dictionary<string, object?>(delivery.BasicProperties.Headers ?? new Dictionary<string, object?>())
            {
                [RetryCountHeader] = retry,
                [ErrorHeader] = error.Message.Length > 500 ? error.Message[..500] : error.Message,
            },
        };

        return channel.BasicPublishAsync("", Topology.RetryQueue(_options.Queue, retry), mandatory: false, properties, delivery.Body).AsTask();
    }

    private static int ReadRetryCount(IDictionary<string, object?>? headers) =>
        headers?.TryGetValue(RetryCountHeader, out var value) == true
            ? value switch
            {
                int i => i,
                long l => (int)l,
                byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), out var parsed) => parsed,
                _ => 0,
            }
            : 0;

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        if (_channel is not null)
            await _channel.DisposeAsync();
    }
}
