namespace BuildingBlocks.Contracts;

/// <summary>
/// Something that happened in a service, published to RabbitMQ through the outbox. Events
/// carry what other services need (names, titles, emails) so consumers never have to call back.
/// </summary>
public abstract record IntegrationEvent
{
    /// <summary>Unique id, also sent as the AMQP message id; consumers use it for idempotency.</summary>
    public Guid EventId { get; init; } = Guid.CreateVersion7();

    public DateTimeOffset OccurredAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Who made the change, when a user did.</summary>
    public Guid? ActorId { get; init; }

    public string? ActorName { get; init; }
}

/// <summary>A change in a board, published to <c>boards.events</c>.</summary>
public abstract record BoardEvent : IntegrationEvent
{
    public required Guid BoardId { get; init; }
}
