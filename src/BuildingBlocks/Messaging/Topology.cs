using BuildingBlocks.Contracts;
using RabbitMQ.Client;

namespace BuildingBlocks.Messaging;

/// <summary>
/// Exchange and queues of a consumer. Everything is durable and declared idempotently,
/// so every service can declare what it needs on startup.
/// <code>
/// exchange (topic) ──pattern──▶ {queue} ──nack──▶ {queue}.dlq
///                                      ▲   │ handler failed
///                                      │   ▼
///                        TTL expired ── {queue}.retry.N
/// </code>
/// </summary>
public static class Topology
{
    public static string DeadLetterQueue(string queue) => $"{queue}.dlq";

    public static string RetryQueue(string queue, int retry) => $"{queue}.retry.{retry}";

    public static async Task DeclareConsumerAsync(IChannel channel, ConsumerOptions options, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.Queue))
            throw new InvalidOperationException("ConsumerOptions.Queue is required.");

        foreach (var exchange in options.Bindings.Select(b => b.Exchange).Distinct())
            await channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: ct);

        await channel.QueueDeclareAsync(DeadLetterQueue(options.Queue), durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);

        // Rejected messages (NACK without requeue) are dead-lettered to {queue}.dlq.
        await channel.QueueDeclareAsync(options.Queue, durable: true, exclusive: false, autoDelete: false,
            new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = DeadLetterQueue(options.Queue),
            },
            cancellationToken: ct);

        foreach (var binding in options.Bindings)
            await channel.QueueBindAsync(options.Queue, binding.Exchange, binding.Pattern, cancellationToken: ct);

        // Each retry queue holds messages for its delay, then dead-letters them back to the main queue.
        for (var i = 0; i < options.RetryDelays.Length; i++)
        {
            await channel.QueueDeclareAsync(RetryQueue(options.Queue, i + 1), durable: true, exclusive: false, autoDelete: false,
                new Dictionary<string, object?>
                {
                    ["x-message-ttl"] = (int)options.RetryDelays[i].TotalMilliseconds,
                    ["x-dead-letter-exchange"] = "",
                    ["x-dead-letter-routing-key"] = options.Queue,
                },
                cancellationToken: ct);
        }
    }
}
