namespace BuildingBlocks.Contracts;

/// <summary>
/// Something that happened in a board, published to the <c>boards.events</c> exchange.
/// Events carry the names other services need (titles, column names) so consumers
/// never have to call back into Boards.Api.
/// </summary>
public abstract record IntegrationEvent
{
    /// <summary>Unique id, also sent as the AMQP message id; consumers use it for idempotency.</summary>
    public Guid EventId { get; init; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;

    public required Guid BoardId { get; init; }
}
