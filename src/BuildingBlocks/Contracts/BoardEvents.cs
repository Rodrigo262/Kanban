namespace BuildingBlocks.Contracts;

public sealed record BoardCreated : BoardEvent
{
    public required string Name { get; init; }
}

public sealed record BoardRenamed : BoardEvent
{
    public required string OldName { get; init; }
    public required string Name { get; init; }
}

public sealed record BoardDeleted : BoardEvent
{
    public required string Name { get; init; }
}

public sealed record ColumnCreated : BoardEvent
{
    public required Guid ColumnId { get; init; }
    public required string Title { get; init; }
    public required int Position { get; init; }
}

public sealed record ColumnRenamed : BoardEvent
{
    public required Guid ColumnId { get; init; }
    public required string OldTitle { get; init; }
    public required string Title { get; init; }
}

public sealed record ColumnMoved : BoardEvent
{
    public required Guid ColumnId { get; init; }
    public required string Title { get; init; }
    public required int Position { get; init; }
}

public sealed record ColumnDeleted : BoardEvent
{
    public required Guid ColumnId { get; init; }
    public required string Title { get; init; }
}

public sealed record CardCreated : BoardEvent
{
    public required Guid CardId { get; init; }
    public required Guid ColumnId { get; init; }
    public required string ColumnTitle { get; init; }
    public required string Title { get; init; }
    public required int Position { get; init; }
    public required int Version { get; init; }
}

public sealed record CardUpdated : BoardEvent
{
    public required Guid CardId { get; init; }
    public required string Title { get; init; }
    public required int Version { get; init; }
}

public sealed record CardMoved : BoardEvent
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

public sealed record CardDeleted : BoardEvent
{
    public required Guid CardId { get; init; }
    public required string Title { get; init; }
    public required string ColumnTitle { get; init; }
}

public sealed record MemberAdded : BoardEvent
{
    public required Guid UserId { get; init; }
    public required string DisplayName { get; init; }
}

public sealed record MemberRemoved : BoardEvent
{
    public required Guid UserId { get; init; }
    public required string DisplayName { get; init; }
}

/// <summary>A card got a new assignee, or lost it (<see cref="AssigneeId"/> null).</summary>
public sealed record CardAssigned : BoardEvent
{
    public required Guid CardId { get; init; }
    public required string Title { get; init; }
    public required string BoardName { get; init; }
    public Guid? AssigneeId { get; init; }
    public string? AssigneeName { get; init; }
    public string? AssigneeEmail { get; init; }
    public required int Version { get; init; }
}
