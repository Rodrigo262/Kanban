namespace Boards.Api.Application;

/// <summary>A board in the board list.</summary>
public sealed record BoardSummaryResponse(Guid Id, string Name);

/// <summary>A board with its columns and cards, ordered by position.</summary>
public sealed record BoardResponse(Guid Id, string Name, IReadOnlyList<ColumnResponse> Columns);

/// <summary>A column with its cards, ordered by position.</summary>
public sealed record ColumnResponse(Guid Id, string Title, int Position, IReadOnlyList<CardResponse> Cards);

/// <summary>A card. <c>Version</c> must be sent back when updating or moving it.</summary>
public sealed record CardResponse(Guid Id, Guid ColumnId, string Title, string? Description, int Position, int Version);

/// <summary>Payload for creating a board.</summary>
public sealed record CreateBoardRequest(string Name);

/// <summary>Payload for renaming a board.</summary>
public sealed record UpdateBoardRequest(string Name);

/// <summary>Payload for creating a column at the end of the board.</summary>
public sealed record CreateColumnRequest(string Title);

/// <summary>Payload for renaming a column.</summary>
public sealed record UpdateColumnRequest(string Title);

/// <summary>Payload for moving a column to a zero-based position.</summary>
public sealed record MoveColumnRequest
{
    public required int Position { get; init; }
}

/// <summary>Payload for creating a card at the end of a column.</summary>
public sealed record CreateCardRequest(string Title, string? Description);

/// <summary>Payload for editing a card; <c>Version</c> is the version the client last saw.</summary>
public sealed record UpdateCardRequest
{
    public required string Title { get; init; }
    public string? Description { get; init; }
    public required int Version { get; init; }
}

/// <summary>Payload for moving a card to a zero-based position of a column (the same or another one).</summary>
public sealed record MoveCardRequest
{
    public required Guid ColumnId { get; init; }
    public required int Position { get; init; }
    public required int Version { get; init; }
}
