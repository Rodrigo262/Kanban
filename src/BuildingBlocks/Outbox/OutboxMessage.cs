namespace BuildingBlocks.Outbox;

/// <summary>
/// An event waiting to be published. It is saved in the same transaction as the change
/// that produced it, so an event is never lost nor published for a change that was rolled back.
/// </summary>
public sealed class OutboxMessage
{
    public const string TableName = "outbox_messages";

    public Guid Id { get; set; }
    public string Type { get; set; } = "";
    public string Exchange { get; set; } = "";
    public string RoutingKey { get; set; } = "";
    public string Payload { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
