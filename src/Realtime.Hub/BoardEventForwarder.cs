using BuildingBlocks.Contracts;
using BuildingBlocks.Messaging;
using Microsoft.AspNetCore.SignalR;

namespace Realtime.Hub;

/// <summary>What a browser receives: the event name plus the event itself.</summary>
public sealed record BoardEventMessage(string Type, Guid BoardId, Guid EventId, DateTimeOffset OccurredAt, object Payload);

/// <summary>Forwards every board event from RabbitMQ to the browsers that have that board open.</summary>
public sealed class BoardEventForwarder(IHubContext<BoardHub> hub) : IIntegrationEventHandler
{
    public Task HandleAsync(IntegrationEvent @event, MessageContext context, CancellationToken ct) =>
        hub.Clients.Group(BoardHub.GroupOf(@event.BoardId)).SendAsync(
            BoardHub.EventMethod,
            new BoardEventMessage(EventCatalog.NameOf(@event), @event.BoardId, @event.EventId, @event.OccurredAt, @event),
            ct);
}
