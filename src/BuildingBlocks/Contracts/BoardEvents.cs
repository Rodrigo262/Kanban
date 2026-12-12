namespace BuildingBlocks.Contracts;

public sealed record BoardCreated : IntegrationEvent
{
    public required string Name { get; init; }
}

public sealed record BoardRenamed : IntegrationEvent
{
    public required string OldName { get; init; }
    public required string Name { get; init; }
}

public sealed record BoardDeleted : IntegrationEvent
{
    public required string Name { get; init; }
}

public sealed record ColumnCreated : IntegrationEvent
{
    public required Guid ColumnId { get; init; }
    public required string Title { get; init; }
    public required int Position { get; init; }
}

public sealed record ColumnRenamed : IntegrationEvent
{
    public required Guid ColumnId { get; init; }
    public required string OldTitle { get; init; }
    public required string Title { get; init; }
}

public sealed record ColumnMoved : IntegrationEvent
{
    public required Guid ColumnId { get; init; }
    public required string Title { get; init; }
    public required int Position { get; init; }
}

public sealed record ColumnDeleted : IntegrationEvent
{
    public required Guid ColumnId { get; init; }
    public required string Title { get; init; }
}

public sealed record CardCreated : IntegrationEvent
{
    public required Guid CardId { get; init; }
    public required Guid ColumnId { get; init; }
    public required string ColumnTitle { get; init; }
    public required string Title { get; init; }
    public required int Position { get; init; }
    public required int Version { get; init; }
}

public sealed record CardUpdated : IntegrationEvent
{
    public required Guid CardId { get; init; }
    public required string Title { get; init; }
    public required int Version { get; init; }
}

public sealed record CardMoved : IntegrationEvent
{
    public required Guid CardId { get; init; }
    public required string Title { get; init; }
    public required Guid FromColumnId { get; init; }
    public required string FromColumnTitle { get; init; }
    public required Guid ToColumnId { get; init; }
    public required string ToColumnTitle { get; init; }
    public required int Position { get; init; }
    public required int Version { get; init; }
}

public sealed record CardDeleted : IntegrationEvent
{
    public required Guid CardId { get; init; }
    public required string Title { get; init; }
    public required string ColumnTitle { get; init; }
}
