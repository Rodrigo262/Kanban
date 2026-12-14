using System.Text.Json.Serialization;
using Boards.Api.Domain;

namespace Boards.Api.Application;

/// <summary>A board in the board list, with the caller's role in it.</summary>
public sealed record BoardSummaryResponse(Guid Id, string Name, [property: JsonConverter(typeof(JsonStringEnumConverter<BoardRole>))] BoardRole Role);

/// <summary>A board with its members, and its columns and cards ordered by position. <c>Role</c> is the caller's.</summary>
public sealed record BoardResponse(
    Guid Id, string Name, [property: JsonConverter(typeof(JsonStringEnumConverter<BoardRole>))] BoardRole Role, IReadOnlyList<MemberResponse> Members, IReadOnlyList<ColumnResponse> Columns);

/// <summary>A person who can see and change the board.</summary>
public sealed record MemberResponse(Guid UserId, string DisplayName, string Email, [property: JsonConverter(typeof(JsonStringEnumConverter<BoardRole>))] BoardRole Role);

/// <summary>The caller's role in a board; other services use it to check access.</summary>
public sealed record MembershipResponse(Guid BoardId, [property: JsonConverter(typeof(JsonStringEnumConverter<BoardRole>))] BoardRole Role);

/// <summary>A column with its cards, ordered by position.</summary>
public sealed record ColumnResponse(Guid Id, string Title, int Position, IReadOnlyList<CardResponse> Cards);

/// <summary>A card. <c>Version</c> must be sent back when updating, moving or assigning it.</summary>
public sealed record CardResponse(Guid Id, Guid ColumnId, string Title, string? Description, int Position, Guid? AssigneeId, int Version);

/// <summary>Payload for adding someone to a board by the email of their account.</summary>
public sealed record AddMemberRequest(string Email);

/// <summary>Payload for assigning a card to a member (<c>AssigneeId</c> null to unassign).</summary>
public sealed record AssignCardRequest
{
    public Guid? AssigneeId { get; init; }
    public required int Version { get; init; }
}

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
