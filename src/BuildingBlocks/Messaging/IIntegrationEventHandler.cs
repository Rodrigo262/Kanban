using BuildingBlocks.Contracts;

namespace BuildingBlocks.Messaging;

/// <summary>Details of the delivery being handled.</summary>
public sealed record MessageContext(Guid MessageId, string RoutingKey, int Attempt);

/// <summary>
/// Handles the events a service consumes. It runs in its own DI scope per message.
/// Throwing makes the consumer retry the message later; after the last retry it goes
/// to the dead letter queue. Handlers must be idempotent: a message can arrive twice.
/// </summary>
public interface IIntegrationEventHandler
{
    Task HandleAsync(IntegrationEvent @event, MessageContext context, CancellationToken ct);
}
